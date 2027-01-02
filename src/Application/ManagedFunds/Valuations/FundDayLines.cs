using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.PeriodClose;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.ManagedFunds.Valuations;

/// <summary>
/// The lines of the fund valuation of one fund and one day, folded into the base currency of the fund with the rate rows as they
/// are now (fund-valuation R7 to R12, fund-dealing R32). The valuation run stores them, and a price check works them out again
/// (fund-pricing-errors R6): there is one fold. Reads ignore the tenant filter and name the Tenant themselves.
/// </summary>
internal sealed class FundDayLines(
    IApplicationDbContext db, IFxRate fxRates, ICurrencyCatalog currencies, ManagedFund fund, DateOnly day, DateTimeOffset? storedBefore)
{
    private readonly FundDayRates _rates = new(fxRates, fund.BaseCurrency, day, storedBefore);

    /// <summary>The decimal places of the base currency.</summary>
    public int DecimalPlaces { get; } = PlacesOf(currencies, Code(fund.BaseCurrency));

    /// <summary>For <paramref name="day"/>; a rate row that was stored after the day was closed is left out (closed-day-market-data
    /// R5).</summary>
    public static async Task<FundDayLines> OfAsync(
        IApplicationDbContext db, IFxRate fxRates, ICurrencyCatalog currencies, ManagedFund fund, DateOnly day, CancellationToken cancellationToken) =>
        new(db, fxRates, currencies, fund, day, (await ClosedDayCut.ReadAsync(db, fund.TenantId, cancellationToken)).StoredBefore(day));

    /// <summary>R7: the accounts of <paramref name="fund"/> that are expected on <paramref name="day"/>, by their id.</summary>
    public static async Task<List<Account>> ExpectedAccountsAsync(
        IApplicationDbContext db, ManagedFund fund, DateOnly day, CancellationToken cancellationToken) =>
        (await db.Accounts.IgnoreQueryFilters().AsNoTracking()
            .Where(account => account.TenantId == fund.TenantId && account.ManagedFundId == fund.Id)
            .OrderBy(account => account.Id)
            .ToListAsync(cancellationToken))
        .Where(account => ValuationRules.FirstDay(account.CustodyMode, account.Created, null) <= day)
        .ToList();

    /// <summary>R8: a line for each of the <paramref name="valuations"/> of the day.</summary>
    public async Task<List<FundValuationLine>> OfAccountsAsync(IEnumerable<StoredValuation> valuations, CancellationToken cancellationToken)
    {
        var lines = new List<FundValuationLine>();
        foreach (var valuation in valuations)
        {
            lines.Add(FundValuationLine.ForAccount(valuation, await FoldAsync(valuation.Total, valuation.Currency, cancellationToken)));
        }

        return lines;
    }

    /// <summary>R10, R11: a line for each entitlement of the fund's accounts to a dividend that has gone ex and is not booked by the
    /// end of the day; one with nothing to come is left out.</summary>
    public async Task<List<FundValuationLine>> OfDividendsAsync(CancellationToken cancellationToken)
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
        var lines = new List<FundValuationLine>();
        foreach (var row in rows)
        {
            if (FundValuationRules.CountsOn(row.entitlement, FundValuationRules.ExDay(row.action), row.BookedAt, day)
                && FundValuationRules.DividendAmount(row.entitlement) is not 0m and var amount)
            {
                lines.Add(FundValuationLine.ForDividend(
                    row.entitlement, row.QuoteCurrency, await FoldAsync(amount, row.QuoteCurrency, cancellationToken)));
            }
        }

        return lines;
    }

    /// <summary>Fund-dealing R32: a line for each dealing settlement of an earlier pricing day whose money is not in the cash of the
    /// fund at the end of the day, on the fund's account in their currency, which is the base currency. A payment that came
    /// back by then is not in it either. Whatever their status is: the money is owed until it is booked.</summary>
    public async Task<List<FundValuationLine>> OfSettlementsAsync(CancellationToken cancellationToken)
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
        var lines = new List<FundValuationLine>();
        foreach (var row in rows)
        {
            lines.Add(FundValuationLine.ForSettlement(
                row.settlement, row.AccountId, await FoldAsync(row.settlement.Amount, row.settlement.Currency, cancellationToken)));
        }

        return lines;
    }

    /// <summary>Fund-pricing-errors R34: a line for each pricing error that was applied on an earlier day and whose firm compensation
    /// payment is not in the cash of the fund at the end of the day, on the fund's account in its base currency. It is in that
    /// currency, so it needs no rate.</summary>
    public async Task<List<FundValuationLine>> OfPricingErrorsAsync(CancellationToken cancellationToken)
    {
        var end = LedgerDay.End(day);
        var rows = await (
                from error in db.PricingErrors.IgnoreQueryFilters().AsNoTracking()
                join account in db.Accounts.IgnoreQueryFilters()
                    on new { error.TenantId, FundId = (int?)error.ManagedFundId, error.Currency }
                    equals new { account.TenantId, FundId = account.ManagedFundId, account.Currency }
                where error.TenantId == fund.TenantId && error.ManagedFundId == fund.Id && error.AppliedDay < day && error.FirmPaymentAmount > 0m
                      && !db.Transactions.IgnoreQueryFilters().Any(posting => posting.Id == error.FirmPaymentTransactionId && posting.BookedAt < end)
                orderby error.Id
                select new { error, AccountId = account.Id })
            .ToListAsync(cancellationToken);
        return rows.Select(row => FundValuationLine.ForFirmPayment(row.error, row.AccountId)).ToList();
    }

    /// <summary>Fund-tax R27: a line for each tax quarter that was applied on an earlier day, of what the payments in the cash of the fund at
    /// the end of the day have not settled, on the fund's account in its base currency. It is in that currency, so it needs no rate.</summary>
    public async Task<List<FundValuationLine>> OfTaxAsync(CancellationToken cancellationToken)
    {
        var end = LedgerDay.End(day);
        var rows = await (
                from quarter in db.FundTaxQuarters.IgnoreQueryFilters().AsNoTracking()
                join account in db.Accounts.IgnoreQueryFilters()
                    on new { quarter.TenantId, FundId = (int?)quarter.ManagedFundId } equals new { account.TenantId, FundId = account.ManagedFundId }
                where quarter.TenantId == fund.TenantId && quarter.ManagedFundId == fund.Id && account.Currency == fund.BaseCurrency
                      && quarter.AppliedDay < day && quarter.TaxPayable != 0m
                orderby quarter.To
                select new
                {
                    quarter,
                    AccountId = account.Id,
                    Settled = (from part in db.FundTaxPaymentParts.IgnoreQueryFilters()
                        join payment in db.FundTaxPayments.IgnoreQueryFilters() on part.FundTaxPaymentId equals payment.Id
                        join posting in db.Transactions.IgnoreQueryFilters() on payment.TransactionId equals posting.Id
                        where part.FundTaxQuarterId == quarter.Id && posting.BookedAt < end
                        select (decimal?)part.Amount).Sum() ?? 0m
                })
            .ToListAsync(cancellationToken);
        return rows.Select(row => FundValuationLine.ForTax(row.quarter, Math.Abs(row.Settled), row.AccountId, fund.BaseCurrency))
            .OfType<FundValuationLine>().ToList();
    }

    /// <summary>R12: the rate is read only for an amount in another currency that is not 0.</summary>
    private async Task<FundLineFold> FoldAsync(decimal amount, string currency, CancellationToken cancellationToken)
    {
        var rate = amount == 0m ? null : await _rates.ReadAsync(currency, cancellationToken);
        return FundValuationRules.Fold(amount, Code(currency), Code(fund.BaseCurrency), DecimalPlaces, rate, day);
    }

    private static int PlacesOf(ICurrencyCatalog currencies, string currency) =>
        currencies.TryGet(currency)?.DecimalPlaces ?? throw new InvalidOperationException($"Currency {currency} is not in the catalog.");

    private static string Code(string currency) => currency.Trim().ToUpperInvariant();
}
