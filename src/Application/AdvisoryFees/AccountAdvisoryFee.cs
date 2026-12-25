using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Application.Valuations;
using MyWealthV2.Domain.AdvisoryFees;
using MyWealthV2.Domain.Custody;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.AdvisoryFees;

/// <summary>
/// Advisory-fee-accrual R13–R17, R19 and advisory-fee-collection R23: one account through a date, under the Account
/// lock, in one database transaction. First every day from <c>first</c> (the latest of the day after the
/// accrued-through date, the day after the latest completed closure, the account's first day and the first day of the
/// Tenant's earliest schedule in the currency) to <c>last</c> (the earlier of the through date and the valued-through
/// date) is accrued on the total of its stored valuation, at the schedule that applies to it, and the accrued-through
/// date moves to <c>last</c>. Then the complete months are billed (advisory-fee-collection R3–R6) and the unpaid
/// charges are collected from the cash that is not reserved (R8–R11). A day is accrued once, a row billed once and
/// cash taken once, whoever asks. A failure rolls the account back and is returned, not thrown (R20).
/// Advisory-fee-at-closure R2–R5: the request of an account closure runs the same three steps for one Account inside its
/// own transaction and lock, billing every row not billed yet and collecting from the whole cash; a failure is thrown.
/// </summary>
public class AccountAdvisoryFee(IApplicationDbContext db, ICurrencyCatalog currencies, TimeProvider time) : IAccountAdvisoryFee
{
    public async Task<AccruedDays> AccrueThroughAsync(
        Account account, DateOnly throughDate, AdvisoryFeeRun run, CancellationToken cancellationToken)
    {
        var result = AccruedDays.None;
        DateOnly? day = null;
        try
        {
            await db.ExecuteInTransactionAsync(async token =>
            {
                result = AccruedDays.None;
                day = null;
                await db.LockAccountAsync(account.Id, token);
                var locked = await db.Accounts.IgnoreQueryFilters()
                    .SingleAsync(row => row.Id == account.Id && row.TenantId == account.TenantId, token);
                if (!locked.IsCustodialOfCustomer())
                {
                    return;
                }

                var accrued = await AccrueAsync(locked, throughDate, run, current => day = current, token);
                day = null;
                var billingDate = locked.AdvisoryFeeAccruedThrough is { } accruedThrough
                    ? BillingPeriod.LastEndOnOrBefore(accruedThrough)
                    : (DateOnly?)null;
                var charges = billingDate is null ? 0 : await BillAsync(locked, run, billingDate, token);
                var collections = await CollectAsync(locked, run, null, token);
                result = new AccruedDays(
                    accrued.HadDays, accrued.Accrued, accrued.Incomplete, ChargesCreated: charges,
                    CollectionsPosted: collections.Posted);
            }, cancellationToken);
            return result;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            db.ClearTrackedChanges();
            return new AccruedDays(true, 0, 0, day, exception);
        }
    }

    public async Task<ClosureFee> ChargeAtClosureAsync(
        Account locked, DateOnly throughDate, AdvisoryFeeRun run, CancellationToken cancellationToken)
    {
        // R3: through the last final day, so through valuedThrough, from stored valuations only.
        var accrued = await AccrueAsync(locked, throughDate, run, _ => { }, cancellationToken);
        // R4: every row not billed yet, whatever its month; the billing date of advisory-fee-collection R3 is not applied.
        var charges = await BillAsync(locked, run, null, cancellationToken);
        // R5: nothing is reserved, because account-closure R5 refuses a closure with an open withdrawal or a live order.
        var collections = await CollectAsync(locked, run, 0m, cancellationToken);
        return new ClosureFee(
            accrued.Accrued, accrued.Incomplete, charges, collections.Posted, collections.Collected, collections.Unpaid);
    }

    /// <summary>Advisory-fee-accrual R17: the days of the account through <paramref name="throughDate"/>.</summary>
    private async Task<AccruedDays> AccrueAsync(
        Account locked, DateOnly throughDate, AdvisoryFeeRun run, Action<DateOnly> atDay, CancellationToken token)
    {
        if (locked.ValuedThrough is not { } valuedThrough)
        {
            return AccruedDays.None;
        }

        var last = throughDate < valuedThrough ? throughDate : valuedThrough;
        var schedules = await db.AdvisoryFeeSchedules.IgnoreQueryFilters()
            .Include(schedule => schedule.BandRows)
            .Where(schedule => schedule.TenantId == locked.TenantId
                               && schedule.Currency == locked.Currency
                               && schedule.EffectiveFrom <= last)
            .OrderBy(schedule => schedule.EffectiveFrom)
            .ToListAsync(token);
        if (schedules.Count == 0)
        {
            return AccruedDays.None;
        }

        var first = await FirstDayAsync(locked, schedules[0].EffectiveFrom, token);
        if (first > last)
        {
            return AccruedDays.None;
        }

        var valuations = await db.StoredValuations.IgnoreQueryFilters().AsNoTracking()
            .Where(valuation => valuation.TenantId == locked.TenantId
                                && valuation.AccountId == locked.Id
                                && valuation.Date >= first
                                && valuation.Date <= last)
            .ToDictionaryAsync(valuation => valuation.Date, token);
        var accrued = 0;
        var incomplete = 0;
        var now = time.GetUtcNow();
        for (var current = first; current <= last; current = current.AddDays(1))
        {
            atDay(current);
            if (!valuations.TryGetValue(current, out var valuation))
            {
                throw new InvalidOperationException(
                    $"The account {locked.PublicId} has no stored valuation of {current:yyyy-MM-dd}.");
            }

            var schedule = schedules.Last(row => row.EffectiveFrom <= current);
            if (AdvisoryFeeAccrual.From(locked, valuation, schedule, run.Id, now) is not { } row)
            {
                continue;
            }

            db.AdvisoryFeeAccruals.Add(row);
            accrued++;
            if (!row.Complete)
            {
                incomplete++;
            }
        }

        locked.MarkAdvisoryFeeAccrued(last);
        await db.SaveChangesAsync(token);
        return new AccruedDays(true, accrued, incomplete);
    }

    /// <summary>
    /// Advisory-fee-collection R3–R6: every row of the account with no charge, a day on or before the billing date and
    /// after the latest completed closure, in one charge; none when there is no row or the sum rounds to 0, and then
    /// the rows stay. Without a billing date every such row, whatever its month (advisory-fee-at-closure R4, R13).
    /// Returns the number of charges written.
    /// </summary>
    private async Task<int> BillAsync(Account locked, AdvisoryFeeRun run, DateOnly? billingDate, CancellationToken token)
    {
        var closures = await ValuationDays.LastClosuresAsync(db, locked.TenantId, [locked.Id], token);
        var closedOn = closures.GetValueOrDefault(locked.Id) is { } completedAt ? LedgerDay.Of(completedAt) : (DateOnly?)null;
        var rows = (await db.AdvisoryFeeAccruals.IgnoreQueryFilters()
                .Where(row => row.TenantId == locked.TenantId
                              && row.AccountId == locked.Id
                              && row.AdvisoryFeeChargeId == null
                              && (billingDate == null || row.Date <= billingDate))
                .OrderBy(row => row.Date)
                .ToListAsync(token))
            .Where(row => closedOn is null || row.Date > closedOn)
            .ToList();
        var places = currencies.TryGet(locked.Currency)?.DecimalPlaces ?? 2;
        if (AdvisoryFeeCharge.Bill(locked, rows, run.Id, places, time.GetUtcNow()) is not { } charge)
        {
            return 0;
        }

        charge.CreatedBy = SystemActor.Name;
        db.AdvisoryFeeCharges.Add(charge);
        await db.SaveChangesAsync(token);
        foreach (var row in rows)
        {
            row.MarkBilled(charge);
        }

        await db.SaveChangesAsync(token);
        return 1;
    }

    /// <summary>
    /// Advisory-fee-collection R8–R11: the collectable cash, read once, pays the charges with an unpaid part, the oldest
    /// first, each with its own <c>Fee</c> Transaction booked at the platform time, until none is left. Returns the
    /// number of Transactions posted, the amount they collected and the unpaid advisory fee left after them. The reserved
    /// cash is read when <paramref name="reserved"/> is null.
    /// </summary>
    private async Task<(int Posted, decimal Collected, decimal Unpaid)> CollectAsync(
        Account locked, AdvisoryFeeRun run, decimal? reserved, CancellationToken token)
    {
        var charges = await db.AdvisoryFeeCharges.IgnoreQueryFilters()
            .Where(charge => charge.TenantId == locked.TenantId
                             && charge.AccountId == locked.Id
                             && charge.CollectedAmount + charge.WaivedAmount < charge.Amount)
            .OrderBy(charge => charge.PeriodTo)
            .ThenBy(charge => charge.Id)
            .ToListAsync(token);
        if (charges.Count == 0)
        {
            return (0, 0m, 0m);
        }

        var places = currencies.TryGet(locked.Currency)?.DecimalPlaces ?? 2;
        var left = AvailableCash.Collectable(
            await TransactionCash.SumAsync(db, locked.Id, token),
            reserved ?? await AccountCash.ReservedAsync(db, locked.Id, token),
            places);
        var posted = 0;
        var collected = 0m;
        foreach (var charge in charges)
        {
            var amount = Math.Min(charge.Unpaid, left);
            if (amount <= 0m)
            {
                break;
            }

            var fee = Transaction.PostAdvisoryFee(
                locked.TenantId, locked.Id, locked.Currency, places, charge, amount, time.GetUtcNow(),
                TransactionSource.AdvisoryFeeRun(run.PublicId));
            // R10: the worker's system name for the daily job; the auditing interceptor keeps the person of a manual run.
            fee.CreatedBy = SystemActor.Name;
            foreach (var leg in fee.CashLegs)
            {
                leg.CreatedBy = SystemActor.Name;
            }

            db.Transactions.Add(fee);
            charge.Collect(amount);
            left -= amount;
            collected += amount;
            posted++;
        }

        await db.SaveChangesAsync(token);
        return (posted, collected, charges.Sum(charge => charge.Unpaid));
    }

    /// <summary>R17, R19: the first day the account may be accrued for.</summary>
    private async Task<DateOnly> FirstDayAsync(Account account, DateOnly firstSchedule, CancellationToken cancellationToken)
    {
        var first = ValuationRules.FirstDay(CustodyMode.Custodial, account.Created, null);
        if (firstSchedule > first)
        {
            first = firstSchedule;
        }

        if (account.AdvisoryFeeAccruedThrough is { } accrued && accrued.AddDays(1) > first)
        {
            first = accrued.AddDays(1);
        }

        var closures = await ValuationDays.LastClosuresAsync(db, account.TenantId, [account.Id], cancellationToken);
        if (closures.GetValueOrDefault(account.Id) is { } completedAt && LedgerDay.Of(completedAt).AddDays(1) > first)
        {
            first = LedgerDay.Of(completedAt).AddDays(1);
        }

        return first;
    }
}
