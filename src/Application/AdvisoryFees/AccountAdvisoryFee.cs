using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.AdvisoryFees;

/// <summary>
/// Advisory-fee-accrual R13–R17, R19: one account through a date. Under the Account lock, in one database transaction,
/// every day from <c>first</c> (the latest of the day after the accrued-through date, the day after the latest
/// completed closure, the account's first day and the first day of the Tenant's earliest schedule in the currency) to
/// <c>last</c> (the earlier of the through date and the valued-through date) is accrued on the total of its stored
/// valuation, at the schedule that applies to it, and the accrued-through date moves to <c>last</c>. A day is accrued
/// once, whoever asks. A failure rolls the account back and is returned, not thrown (R20).
/// </summary>
public class AccountAdvisoryFee(IApplicationDbContext db, TimeProvider time) : IAccountAdvisoryFee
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
                if (locked.CustodyMode != CustodyMode.Custodial || locked.ValuedThrough is not { } valuedThrough)
                {
                    return;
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
                    return;
                }

                var first = await FirstDayAsync(locked, schedules[0].EffectiveFrom, token);
                if (first > last)
                {
                    return;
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
                    day = current;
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
                result = new AccruedDays(true, accrued, incomplete);
            }, cancellationToken);
            return result;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            db.ClearTrackedChanges();
            return new AccruedDays(true, 0, 0, day, exception);
        }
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
