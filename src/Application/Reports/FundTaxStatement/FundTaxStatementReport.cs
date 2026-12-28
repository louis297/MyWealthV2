using MyWealthV2.Application.Reports.CustomerTradeConfirmation;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.Reports.FundTaxStatement;

/// <summary>Fund-tax-statements R17: what the generator read for one statement. <c>Rate</c> is the rate a quarter would use now;
/// <c>HoldsUnits</c>: the Customer has units of a fund of the Tenant now.</summary>
public sealed record FundTaxStatementSources(
    string TenantName,
    FirmDetails FirmDetails,
    string CustomerName,
    IrdNumber? IrdNumber,
    bool IrdNumberHeld,
    int TaxYear,
    InvestorRate Rate,
    bool HoldsUnits,
    IReadOnlyList<FundTaxStatementFund> Funds);

/// <summary>A tax summary with the names of its fund and of its Account.</summary>
public sealed record FundTaxStatementFund(
    string FundName, string Symbol, IrdNumber? FundIrdNumber, DateOnly MultiRatePieFrom, string AccountName, string Reference, UnitHolderTaxSummary Summary);

/// <summary>Builds the content of a Fund Tax Statement from what was read (docs/features/fund-tax-statements.md R17, R19 to R22, §4.3).</summary>
public static class FundTaxStatementReport
{
    public static TradeConfirmationContent Build(FundTaxStatementSources sources, DateTimeOffset generatedAt) => new([], "", ["", ""], [], "", "", null);
}
