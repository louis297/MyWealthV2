using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.PeriodClose;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.ManagedFunds.Valuations;

/// <summary>
/// Fund valuation R5 to R21: one managed fund through a date. Each day after the valued-through date, or from the start
/// day, is worked out from the stored valuations of the fund's accounts of that day and stored in its own database
/// transaction under the lock on the fund row, which also reads the valued-through date again, so a day is never stored
/// twice. When an account that is expected on the day has no stored valuation of it, the fund waits there. A failure rolls
/// that day back and stops the fund. Reads ignore the tenant filter and name the Tenant themselves.
/// </summary>
public class StoreFundValuations(IApplicationDbContext db, IFxRate fxRates, ICurrencyCatalog currencies, TimeProvider time)
    : IStoreFundValuations
{
    public async Task<StoredFundDays> ValueThroughAsync(
        ManagedFund fund, DateOnly throughDate, ValuationRun run, CancellationToken cancellationToken)
    {
        var (fundId, tenantId) = (fund.Id, fund.TenantId);
        var first = NextDay(fund);
        if (first > throughDate)
        {
            return StoredFundDays.None;
        }

        var valued = 0;
        var incomplete = 0;
        for (var day = first; day <= throughDate; day = day.AddDays(1))
        {
            FundValuation? stored = null;
            var waits = false;
            try
            {
                await db.ExecuteInTransactionAsync(async token =>
                {
                    // A retried transaction starts from the database, not from what the failed one left tracked.
                    db.ClearTrackedChanges();
                    stored = null;
                    waits = false;
                    await db.LockManagedFundAsync(fundId, token);
                    var locked = await db.ManagedFunds.IgnoreQueryFilters()
                        .SingleAsync(row => row.Id == fundId && row.TenantId == tenantId, token);

                    // R17: only the day after the valued-through date; a day already stored is left as it is.
                    if (NextDay(locked) != day)
                    {
                        return;
                    }

                    if (await StoredValuationsAsync(locked, day, token) is not { } valuations)
                    {
                        waits = true;
                        return;
                    }

                    var rates = new Rates(fxRates, day, (await ClosedDayCut.ReadAsync(db, tenantId, token)).StoredBefore(day));
                    var lines = new List<FundValuationLine>();
                    foreach (var valuation in valuations)
                    {
                        lines.Add(FundValuationLine.ForAccount(
                            valuation, await FoldAsync(locked, valuation.Total, valuation.Currency, rates, day, token)));
                    }

                    foreach (var (entitlement, currency) in await DividendsAsync(locked, day, token))
                    {
                        lines.Add(FundValuationLine.ForDividend(entitlement, currency, await FoldAsync(
                            locked, FundValuationRules.DividendAmount(entitlement), currency, rates, day, token)));
                    }

                    var row = FundValuation.From(locked, day, lines, run.Id, time.GetUtcNow());
                    db.FundValuations.Add(row);
                    locked.MarkValued(day);
                    await db.SaveChangesAsync(token);
                    stored = row;
                }, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                db.ClearTrackedChanges();
                return new StoredFundDays(true, valued, incomplete, FailedDay: day, Failure: exception);
            }

            if (waits)
            {
                db.ClearTrackedChanges();
                return new StoredFundDays(true, valued, incomplete, WaitsAt: day);
            }

            if (stored is not null)
            {
                valued++;
                incomplete += stored.Complete ? 0 : 1;
            }
        }

        db.ClearTrackedChanges();
        return new StoredFundDays(true, valued, incomplete);
    }

    /// <summary>R5, R6: the day after the valued-through date, or the start day.</summary>
    private static DateOnly NextDay(ManagedFund fund) => fund.ValuedThrough?.AddDays(1) ?? fund.StartDate;

    /// <summary>R7, R8, R16: the stored valuation of <paramref name="day"/> of each account that is expected on it, by
    /// account; none when one of them has no stored valuation yet.</summary>
    private async Task<List<StoredValuation>?> StoredValuationsAsync(ManagedFund fund, DateOnly day, CancellationToken cancellationToken)
    {
        var accounts = await db.Accounts.IgnoreQueryFilters().AsNoTracking()
            .Where(account => account.TenantId == fund.TenantId && account.ManagedFundId == fund.Id)
            .ToListAsync(cancellationToken);
        var expected = accounts
            .Where(account => ValuationRules.FirstDay(account.CustodyMode, account.Created, null) <= day)
            .Select(account => account.Id)
            .ToList();
        var valuations = await db.StoredValuations.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && expected.Contains(row.AccountId) && row.Date == day)
            .OrderBy(row => row.AccountId)
            .ToListAsync(cancellationToken);
        return valuations.Count == expected.Count ? valuations : null;
    }

    /// <summary>R10, R11: the entitlements of the fund's accounts to a dividend that has gone ex and is not booked by the end
    /// of <paramref name="day"/>, with the currency of the dividend; one with nothing to come is left out.</summary>
    private async Task<List<(CorporateActionEntitlement Entitlement, string Currency)>> DividendsAsync(
        ManagedFund fund, DateOnly day, CancellationToken cancellationToken)
    {
        var end = LedgerDay.End(day);
        var rows = await (
                from entitlement in db.CorporateActionEntitlements.IgnoreQueryFilters().AsNoTracking()
                join account in db.Accounts.IgnoreQueryFilters() on entitlement.AccountId equals account.Id
                join action in db.CorporateActions.IgnoreQueryFilters().AsNoTracking() on entitlement.CorporateActionId equals action.Id
                join instrument in db.Instruments.IgnoreQueryFilters() on action.InstrumentId equals instrument.Id
                join posting in db.Transactions.IgnoreQueryFilters() on entitlement.TransactionId equals posting.Id into postings
                from posting in postings.DefaultIfEmpty()
                where entitlement.TenantId == fund.TenantId && account.TenantId == fund.TenantId && account.ManagedFundId == fund.Id
                      && action.Kind == CorporateActionKind.Dividend
                      && (entitlement.Status == EntitlementStatus.Pending
                          || (entitlement.Status == EntitlementStatus.Posted && posting.BookedAt >= end))
                orderby entitlement.Id
                select new { entitlement, action, instrument.QuoteCurrency, BookedAt = (DateTimeOffset?)posting.BookedAt })
            .ToListAsync(cancellationToken);
        return rows
            .Where(row => FundValuationRules.CountsOn(row.entitlement, FundValuationRules.ExDay(row.action), row.BookedAt, day)
                          && FundValuationRules.DividendAmount(row.entitlement) != 0m)
            .Select(row => (row.entitlement, row.QuoteCurrency))
            .ToList();
    }

    /// <summary>R12: the rate is read only for an amount in another currency that is not 0.</summary>
    private async Task<FundLineFold> FoldAsync(
        ManagedFund fund, decimal amount, string currency, Rates rates, DateOnly day, CancellationToken cancellationToken)
    {
        var (from, to) = (Code(currency), Code(fund.BaseCurrency));
        var rate = amount == 0m || from == to ? null : await rates.ReadAsync(from, to, cancellationToken);
        var decimalPlaces = currencies.TryGet(to)?.DecimalPlaces
                            ?? throw new InvalidOperationException($"Currency {to} is not in the catalog.");
        return FundValuationRules.Fold(amount, from, to, decimalPlaces, rate, day);
    }

    private static string Code(string currency) => currency.Trim().ToUpperInvariant();

    /// <summary>R12: the rate rows of one fund valuation; one row serves every line in its currency.</summary>
    private sealed class Rates(IFxRate fxRates, DateOnly day, DateTimeOffset? storedBefore)
    {
        private readonly Dictionary<string, StoredRate?> _rows = [];

        public async Task<StoredRate?> ReadAsync(string from, string to, CancellationToken cancellationToken)
        {
            if (_rows.TryGetValue(from, out var known))
            {
                return known;
            }

            try
            {
                var asOf = new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
                var reading = await fxRates.GetRateDetailAsync(from, to, asOf, cancellationToken, storedBefore);
                return _rows[from] = new StoredRate(reading.Rate, reading.AsOfDate, reading.Source.Trim());
            }
            catch (FxRateNotFoundException)
            {
                return _rows[from] = null;
            }
        }
    }
}
