using MyWealthV2.Application.Reports.CustomerTradeConfirmation;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.Reports.FundExitNotice;

/// <summary>Fund-tax-statements R24: what the generator read for one notice: the tax line with its quarter, and the names.</summary>
public sealed record FundExitNoticeSources(
    string TenantName,
    FirmDetails FirmDetails,
    string CustomerName,
    IrdNumber? IrdNumber,
    bool IrdNumberHeld,
    string AccountName,
    string FundName,
    string Symbol,
    IrdNumber? FundIrdNumber,
    string Reference,
    string Currency,
    FundTaxLine Line);

/// <summary>Builds the content of a Fund Exit Notice from what was read (docs/features/fund-tax-statements.md R24).</summary>
public static class FundExitNoticeReport
{
    public static TradeConfirmationContent Build(FundExitNoticeSources sources, DateTimeOffset generatedAt) =>
        new([], "", ["", "", "", "", ""], [new TradeConfirmationText(""), new TradeConfirmationText(""), new TradeConfirmationText("")], "", "", null);
}
