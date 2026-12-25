using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Valuations.Runs;

/// <summary>
/// Valuation-run R3, R5, R6, R8–R12 and closed-day-valuations R3–R8: one Account through a date. Each day after the
/// valued-through date (or from the first day) up to the earlier of the through date and the account's last day is
/// valued by <see cref="IValueAccount"/> and stored in its own database transaction under the Account lock, which also
/// reads the valued-through date again, so a day is never stored twice. An External account is stored only for a
/// closed day: after the Account lock the day's transaction reads the close date under the shared lock on the Tenant
/// row (period-close R15), and stops the account when the day is after it, so a store and a reopening never pass each
/// other. An Account waits at a day on which it holds a unit of a managed fund whose price of that day is not settled
/// (fund-units R36). A failure rolls that day back and stops the account there.
/// </summary>
public class StoreAccountValuations(IApplicationDbContext db, IValueAccount valueAccount, TimeProvider time) : IStoreAccountValuations
{
    public async Task<StoredDays> ValueThroughAsync(
        Account account, DateOnly throughDate, ValuationRun run, CancellationToken cancellationToken)
    {
        var accountId = account.Id;
        var external = account.CustodyMode == CustodyMode.External;
        var (firstDay, lastDay) = external
            ? await ExternalDaysAsync(account, throughDate, cancellationToken)
            : await CustodialDaysAsync(account, throughDate, cancellationToken);
        var next = account.ValuedThrough?.AddDays(1) ?? firstDay;
        if (lastDay is not { } last || next > last)
        {
            return StoredDays.None;
        }

        var valued = 0;
        var incomplete = 0;
        for (var day = next; day <= last; day = day.AddDays(1))
        {
            var stored = false;
            var stop = false;
            var waits = false;
            var complete = true;
            try
            {
                await db.ExecuteInTransactionAsync(async token =>
                {
                    // A retried transaction starts from the database, not from what the failed one left tracked.
                    db.ClearTrackedChanges();
                    stored = false;
                    stop = false;
                    waits = false;
                    await db.LockAccountAsync(accountId, token);
                    var locked = await db.Accounts.IgnoreQueryFilters()
                        .SingleAsync(row => row.Id == accountId && row.TenantId == account.TenantId, token);

                    // R6: only the day after the valued-through date; a day already stored is left as it is.
                    if ((locked.ValuedThrough?.AddDays(1) ?? firstDay) != day)
                    {
                        return;
                    }

                    // Closed-day valuations R7: the close date as it stands, held until this transaction ends.
                    DateOnly? closedThrough = null;
                    if (external)
                    {
                        closedThrough = await ClosedPeriodGuard.ReadAsync(db, locked.TenantId, token);
                        if (closedThrough is not { } closed || day > closed)
                        {
                            stop = true;
                            return;
                        }
                    }

                    var read = await valueAccount.ForDayAsync(locked, day, token);
                    if (await HoldsAnUnpricedUnitAsync(locked.TenantId, read, day, token))
                    {
                        waits = true;
                        return;
                    }

                    var row = StoredValuation.From(locked.TenantId, locked.Id, read.Valuation, run.Id, time.GetUtcNow());
                    db.StoredValuations.Add(row);
                    locked.MarkValued(day, closedThrough);
                    await db.SaveChangesAsync(token);
                    stored = true;
                    complete = row.Complete;
                }, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                db.ClearTrackedChanges();
                return new StoredDays(true, valued, incomplete, day, exception);
            }

            if (stop)
            {
                break;
            }

            if (waits)
            {
                db.ClearTrackedChanges();
                return new StoredDays(true, valued, incomplete, WaitsAt: day);
            }

            if (stored)
            {
                valued++;
                if (!complete)
                {
                    incomplete++;
                }
            }
        }

        db.ClearTrackedChanges();
        return new StoredDays(true, valued, incomplete);
    }

    /// <summary>Fund-units R36: the valuation of the day has a line for the unit of a fund that is not priced through
    /// it.</summary>
    private async Task<bool> HoldsAnUnpricedUnitAsync(int tenantId, AccountValuationRead read, DateOnly day, CancellationToken cancellationToken)
    {
        var fundIds = read.Instruments.Values.Where(row => row.ManagedFundId is not null).Select(row => row.ManagedFundId!.Value).ToList();
        return fundIds.Count > 0 && await db.ManagedFunds.IgnoreQueryFilters()
            .AnyAsync(
                fund => fund.TenantId == tenantId && fundIds.Contains(fund.Id) && (fund.PricedThrough == null || fund.PricedThrough < day),
                cancellationToken);
    }

    /// <summary>Valuation-run R3: from the day the account was opened, through the through date, or for a Closed account
    /// the earlier of it and the UTC day its latest completed closure completed.</summary>
    private async Task<(DateOnly First, DateOnly? Last)> CustodialDaysAsync(
        Account account, DateOnly throughDate, CancellationToken cancellationToken)
    {
        var firstDay = ValuationRules.FirstDay(CustodyMode.Custodial, account.Created, null);
        DateTimeOffset? completedAt = null;
        if (account.Status == AccountStatus.Closed)
        {
            var closures = await ValuationDays.LastClosuresAsync(db, account.TenantId, [account.Id], cancellationToken);
            completedAt = closures.GetValueOrDefault(account.Id);
        }

        return (firstDay, ValuationRules.LastDay(
            CustodyMode.Custodial, account.Status, throughDate, null, completedAt, firstDay, null));
    }

    /// <summary>Closed-day valuations R4, R5: from the earlier of the day it was created and its earliest Transaction,
    /// through the earlier of the through date and the close date, and for a Closed account not after the day of its
    /// latest Transaction. With no close date there is no day. The close date read here only bounds the days to try;
    /// each day reads it again under the lock.</summary>
    private async Task<(DateOnly First, DateOnly? Last)> ExternalDaysAsync(
        Account account, DateOnly throughDate, CancellationToken cancellationToken)
    {
        var closedThrough = await db.Tenants.IgnoreQueryFilters().AsNoTracking()
            .Where(tenant => tenant.Id == account.TenantId)
            .Select(tenant => tenant.ClosedThrough)
            .SingleAsync(cancellationToken);
        if (closedThrough is null)
        {
            return (ValuationRules.FirstDay(CustodyMode.External, account.Created, null), null);
        }

        // Every Transaction with a leg on the Account, a reversed one and a Reversal too.
        var accountId = account.Id;
        var bookedAt = db.Transactions.IgnoreQueryFilters().AsNoTracking()
            .Where(transaction => transaction.TenantId == account.TenantId
                                  && (db.TransactionCashLegs.IgnoreQueryFilters()
                                          .Any(leg => leg.TransactionId == transaction.Id && leg.AccountId == accountId)
                                      || db.TransactionSecurityLegs.IgnoreQueryFilters()
                                          .Any(leg => leg.TransactionId == transaction.Id && leg.AccountId == accountId)))
            .Select(transaction => (DateTimeOffset?)transaction.BookedAt);
        var earliest = await bookedAt.MinAsync(cancellationToken);
        var latest = await bookedAt.MaxAsync(cancellationToken);

        var firstDay = ValuationRules.FirstDay(CustodyMode.External, account.Created, earliest);
        return (firstDay, ValuationRules.LastDay(
            CustodyMode.External, account.Status, throughDate, closedThrough, null, firstDay, latest));
    }
}
