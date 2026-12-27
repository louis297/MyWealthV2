using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Application.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.ManagedFunds.PricingErrors;

/// <summary>Works a stored fund valuation out again as the books stand now (docs/features/fund-pricing-errors.md R6).</summary>
public interface ICheckFundDay
{
    /// <summary>What <paramref name="stored"/>, a fund valuation of <paramref name="fund"/> with its lines, would be now. Nothing is
    /// stored.</summary>
    Task<FundValuation> CheckAsync(ManagedFund fund, FundValuation stored, CancellationToken cancellationToken);
}

/// <summary>
/// Fund pricing errors R6: the accounts of the fund valued now for the day, the dividends to come as they are now, and every other
/// line as it was stored: the money of the dealing, the charges payable and what a pricing error left. The lines are built by the
/// builder of the valuation run. Takes no lock and writes nothing. Reads ignore the tenant filter and name the Tenant themselves.
/// </summary>
public sealed class CheckFundDay(
    IApplicationDbContext db, IValueAccount valueAccount, IFxRate fxRates, ICurrencyCatalog currencies, TimeProvider time) : ICheckFundDay
{
    public async Task<FundValuation> CheckAsync(ManagedFund fund, FundValuation stored, CancellationToken cancellationToken)
    {
        var (day, now) = (stored.Date, time.GetUtcNow());
        var valuations = new List<StoredValuation>();
        foreach (var account in await FundDayLines.ExpectedAccountsAsync(db, fund, day, cancellationToken))
        {
            var read = await valueAccount.ForDayAsync(account, day, cancellationToken);
            valuations.Add(StoredValuation.From(fund.TenantId, account.Id, read.Valuation, stored.ValuationRunId, now));
        }

        var builder = await FundDayLines.OfAsync(db, fxRates, currencies, fund, day, cancellationToken);
        FundValuationLine[] lines =
        [
            .. await builder.OfAccountsAsync(valuations, cancellationToken),
            .. await builder.OfDividendsAsync(cancellationToken),
            .. stored.Lines.Where(line => line.Kind is not (FundValuationLineKind.Account or FundValuationLineKind.DividendReceivable))
        ];
        return FundValuation.From(fund, day, lines, stored.ValuationRunId, now);
    }
}
