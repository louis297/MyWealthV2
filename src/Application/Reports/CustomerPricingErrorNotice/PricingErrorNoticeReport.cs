using System.Globalization;
using MyWealthV2.Application.Reports.Charts;
using MyWealthV2.Application.Reports.CustomerTradeConfirmation;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.Reports.CustomerPricingErrorNotice;

/// <summary>Fund-pricing-errors R38: what the generator read for one notice: the compensation line with its deals, the words of the
/// error, the time its Transaction was booked at, and the names.</summary>
public sealed record PricingErrorNoticeSources(
    string TenantName,
    FirmDetails FirmDetails,
    string CustomerName,
    string AccountName,
    string Currency,
    int CurrencyDecimalPlaces,
    string FundName,
    string Symbol,
    int UnitDecimals,
    string NoticeText,
    decimal MinimumCompensationAmount,
    IReadOnlyList<PricingErrorNoticeDeal> Deals,
    decimal Loss,
    decimal Units,
    decimal Amount,
    bool BelowMinimum,
    CompensationRemedy? Remedy,
    DateTimeOffset? BookedAt);

/// <summary>A deal of the line, as it was dealt and at the correct price.</summary>
public sealed record PricingErrorNoticeDeal(
    DateOnly PricingDay,
    int PriceDecimals,
    decimal PublishedPrice,
    decimal CorrectPrice,
    DealingInstructionKind Kind,
    RedemptionForm? Form,
    decimal? RequestedUnits,
    decimal? RequestedAmount,
    decimal Units,
    decimal Amount,
    decimal CorrectUnits,
    decimal CorrectAmount,
    decimal Loss);

/// <summary>Builds the content of a Pricing Error Notice from what was read (docs/features/fund-pricing-errors.md R38). It forms no
/// figure: it prints those of the line and of its deals.</summary>
public static class PricingErrorNoticeReport
{
    public const string Title = "Notice of a pricing error";

    public static TradeConfirmationContent Build(PricingErrorNoticeSources sources, DateTimeOffset generatedAt) =>
        new([], Title, [], [], "", "", CheckFailure: null);
}
