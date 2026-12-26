using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Charges;
using MyWealthV2.Application.ManagedFunds.Dealing;
using MyWealthV2.Application.ManagedFunds.Units;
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
/// twice. When an account that is expected on the day has no stored valuation of it, the fund waits there. The charges of the
/// day are accrued in the same transaction, on the assets of the day and before its totals (fund-charges R12). For a fund with a
/// unit it also settles the price of the day (fund-units R34), and the fund also waits while the price of the day
/// before is held (fund-units R35). The instructions of the day are dealt right after that transaction, before the next day is
/// taken (fund-dealing R13). A failure rolls that day back and stops the fund. Reads ignore the tenant filter and name
/// the Tenant themselves.
/// </summary>
public class StoreFundValuations(
    IApplicationDbContext db, IFxRate fxRates, ICurrencyCatalog currencies, IPriceFundDay pricing, IDealFundDay dealing, TimeProvider time)
    : IStoreFundValuations
{
    public async Task<StoredFundDays> ValueThroughAsync(
        ManagedFund fund, DateOnly throughDate, ValuationRun run, CancellationToken cancellationToken)
    {
        var (fundId, tenantId) = (fund.Id, fund.TenantId);
        var first = NextDay(fund);
        if (first > throughDate && !fund.WaitsForDealing)
        {
            return StoredFundDays.None;
        }

        // What the days stored so far add up to.
        var done = new StoredFundDays(true, 0, 0);
        var day = first;
        while (true)
        {
            // Fund-dealing R13: what was dealt at the price of a day counts in the next one, so it is dealt first.
            var dealt = await dealing.DealAsync(tenantId, fundId, cancellationToken);
            done = done with
            {
                InstructionsDealt = done.InstructionsDealt + dealt.Dealt,
                InstructionsRejected = done.InstructionsRejected + dealt.Rejected
            };
            if (dealt.Failure is not null)
            {
                return done with { FailedDay = dealt.FailedDay, Failure = dealt.Failure };
            }

            if (day > throughDate)
            {
                break;
            }

            FundValuation? stored = null;
            UnitPrice? price = null;
            var waits = false;
            var priceIsHeld = false;
            var again = false;
            try
            {
                // Fund-units R18: the register check has a SNAPSHOT transaction of its own, so it is read just before the day.
                var registerDiffers = await pricing.RegisterDiffersAsync(tenantId, fundId, day, cancellationToken);
                await db.ExecuteInTransactionAsync(async token =>
                {
                    // A retried transaction starts from the database, not from what the failed one left tracked.
                    db.ClearTrackedChanges();
                    stored = null;
                    price = null;
                    waits = false;
                    priceIsHeld = false;
                    again = false;
                    await db.LockManagedFundAsync(fundId, token);
                    var locked = await db.ManagedFunds.IgnoreQueryFilters()
                        .SingleAsync(row => row.Id == fundId && row.TenantId == tenantId, token);

                    // R17: only the day after the valued-through date; a day already stored is left as it is.
                    if (NextDay(locked) != day)
                    {
                        return;
                    }

                    // Another run settled the price of the day before in the meantime: it is dealt first.
                    if (locked.WaitsForDealing)
                    {
                        again = true;
                        return;
                    }

                    // Fund-units R35: the value of a day counts what was dealt at the price of the day before.
                    if (locked.WaitsForPrice)
                    {
                        waits = true;
                        priceIsHeld = true;
                        return;
                    }

                    if (await StoredValuationsAsync(locked, day, token) is not { } valuations)
                    {
                        waits = true;
                        return;
                    }

                    // The units were set up after the check was read: the day is taken again, with the check.
                    if (registerDiffers is null && await pricing.IsPricingDayAsync(locked, day, token))
                    {
                        again = true;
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

                    foreach (var (settlement, accountId) in await SettlementsAsync(locked, day, token))
                    {
                        lines.Add(FundValuationLine.ForSettlement(
                            settlement, accountId, await FoldAsync(locked, settlement.Amount, settlement.Currency, rates, day, token)));
                    }

                    var charges = await AccrueFundCharges.ReadAsync(
                        db, locked, day, FundValuation.AssetsOf(lines), DecimalPlaces(Code(locked.BaseCurrency)), token);
                    lines.AddRange(charges.Lines);

                    var at = time.GetUtcNow();
                    var row = FundValuation.From(locked, day, lines, run.Id, at);
                    db.FundValuations.Add(row);
                    locked.MarkValued(day);
                    await db.SaveChangesAsync(token);

                    // Each row names the fund valuation, which has its id now.
                    db.FundChargeAccruals.AddRange(charges.Rows(row, at));
                    await db.SaveChangesAsync(token);
                    if (locked.HasUnit)
                    {
                        price = await pricing.PriceAsync(locked, row, registerDiffers ?? false, at, token);
                    }

                    stored = row;
                }, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                db.ClearTrackedChanges();
                return done with { FailedDay = day, Failure = exception };
            }

            if (waits)
            {
                db.ClearTrackedChanges();
                return done with { WaitsAt = day, PriceIsHeld = priceIsHeld };
            }

            if (again)
            {
                continue;
            }

            if (stored is not null)
            {
                done = done with
                {
                    Valued = done.Valued + 1,
                    Incomplete = done.Incomplete + (stored.Complete ? 0 : 1),
                    PricesPublished = done.PricesPublished + (price?.Status == UnitPriceStatus.Published ? 1 : 0),
                    PricesHeld = done.PricesHeld + (price?.Status == UnitPriceStatus.Held ? 1 : 0)
                };
            }

            day = day.AddDays(1);
        }

        db.ClearTrackedChanges();
        return done;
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

    /// <summary>Fund-dealing R32: the dealing settlements of an earlier pricing day whose money is not in the cash of the fund at the
    /// end of <paramref name="day"/>, with the fund's account in their currency, which is the base currency. A payment that came
    /// back by then is not in it either. Whatever their status is: the money is owed until it is booked.</summary>
    private async Task<List<(DealingSettlement Settlement, int AccountId)>> SettlementsAsync(
        ManagedFund fund, DateOnly day, CancellationToken cancellationToken)
    {
        var end = LedgerDay.End(day);
        var rows = await (
                from settlement in db.DealingSettlements.IgnoreQueryFilters().AsNoTracking()
                join account in db.Accounts.IgnoreQueryFilters()
                    on new { settlement.TenantId, FundId = (int?)settlement.ManagedFundId, settlement.Currency }
                    equals new { account.TenantId, FundId = account.ManagedFundId, account.Currency }
                where settlement.TenantId == fund.TenantId && settlement.ManagedFundId == fund.Id && settlement.PricingDay < day
                      && ((from leg in db.TransactionCashLegs.IgnoreQueryFilters()
                              join posting in db.Transactions.IgnoreQueryFilters() on leg.TransactionId equals posting.Id
                              where leg.AccountId == account.Id && posting.BookedAt < end
                                    && posting.SourceKind == TransactionSourceKind.DealingSettlement
                                    && posting.SourcePublicId == settlement.PublicId
                              select (decimal?)leg.Amount).Sum() ?? 0m) == 0m
                orderby settlement.PricingDay, settlement.Direction
                select new { settlement, AccountId = account.Id })
            .ToListAsync(cancellationToken);
        return rows.Select(row => (row.settlement, row.AccountId)).ToList();
    }

    /// <summary>R12: the rate is read only for an amount in another currency that is not 0.</summary>
    private async Task<FundLineFold> FoldAsync(
        ManagedFund fund, decimal amount, string currency, Rates rates, DateOnly day, CancellationToken cancellationToken)
    {
        var (from, to) = (Code(currency), Code(fund.BaseCurrency));
        var rate = amount == 0m || from == to ? null : await rates.ReadAsync(from, to, cancellationToken);
        return FundValuationRules.Fold(amount, from, to, DecimalPlaces(to), rate, day);
    }

    private int DecimalPlaces(string currency) =>
        currencies.TryGet(currency)?.DecimalPlaces ?? throw new InvalidOperationException($"Currency {currency} is not in the catalog.");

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
