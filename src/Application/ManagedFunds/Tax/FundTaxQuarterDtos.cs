using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.Reports.CustomerTradeConfirmation;

namespace MyWealthV2.Application.ManagedFunds.Tax;

/// <summary>Fund-tax R40: a fund tax quarter in the list. <c>Outstanding</c> is the size of what is left of the tax, and <c>null</c> until
/// the quarter is applied.</summary>
public sealed record FundTaxQuarterSummaryDto(
    Guid Id,
    int TaxYear,
    int Quarter,
    DateOnly From,
    DateOnly To,
    string Status,
    bool Complete,
    int LineCount,
    decimal AttributedAmount,
    decimal? TaxPayable,
    DateOnly? AppliedDay,
    string PaymentStatus,
    decimal? Outstanding,
    DateOnly PaymentDueOn,
    DateOnly AdjustmentDueOn,
    string RowVersion);

/// <summary>Fund-tax R40, §8.1: one fund tax quarter.</summary>
public sealed record FundTaxQuarterDto(
    Guid Id,
    Guid ManagedFundId,
    int TaxYear,
    int Quarter,
    DateOnly From,
    DateOnly To,
    string Status,
    bool Complete,
    IReadOnlyList<DateOnly> IncompleteDays,
    FundTaxReleaseDto? Release,
    string Currency,
    int LineCount,
    decimal AttributedAmount,
    FundTaxTotalsDto Totals,
    decimal? TaxPayable,
    DateOnly? AppliedDay,
    decimal? Price,
    DateTimeOffset? AppliedAt,
    string PaymentStatus,
    DateOnly PaymentDueOn,
    DateOnly AdjustmentDueOn,
    FundTaxPaymentDto Payment,
    DateTimeOffset WorkedOutAt,
    IReadOnlyList<string> Allowed,
    string RowVersion);

/// <summary>Fund-tax R18: who had a held quarter applied as it was worked out, and why.</summary>
public sealed record FundTaxReleaseDto(string Reason, UnitPricePersonDto By, DateTimeOffset At);

/// <summary>Fund-tax R24, R40: the counts and the units are <c>null</c> until the quarter is applied. The three amounts are the sums
/// over the lines as worked out.</summary>
public sealed record FundTaxTotalsDto(
    int? ZeroRated,
    int? Exited,
    int? UnitsCancelledLines,
    int? UnitsIssuedLines,
    int? NothingToAdjust,
    decimal? UnitsCancelled,
    decimal? UnitsIssued,
    decimal Tax,
    decimal ForeignTaxCreditsUsed,
    decimal ImputationCreditsUsed);

/// <summary>Fund-tax R29, R40: what the fund pays Inland Revenue for the quarter, or is paid, and the payments that settled some of it, the
/// oldest first. The amounts and the direction are <c>null</c> when there is nothing to pay. <c>RecordedAt</c> is when nothing was
/// outstanding any more.</summary>
public sealed record FundTaxPaymentDto(
    string Status,
    decimal? Amount,
    string? Direction,
    decimal? Outstanding,
    DateTimeOffset? RecordedAt,
    IReadOnlyList<FundTaxPaymentRecordDto> Records);

/// <summary>Fund-tax R29, R46: a line of the bank that settled some of the quarter. <c>Amount</c> is what it settled of this quarter and
/// <c>LineAmount</c> what it moved, both sizes. <c>Difference</c> is above 0 when the fund paid more, or received less, than the
/// <c>QuarterCount</c> quarters that the payment settled had.</summary>
public sealed record FundTaxPaymentRecordDto(
    Guid Id,
    decimal Amount,
    Guid StatementLineId,
    Guid TransactionId,
    decimal LineAmount,
    decimal Difference,
    string? DifferenceReason,
    int QuarterCount,
    UnitPricePersonDto RecordedBy,
    DateTimeOffset RecordedAt);

/// <summary>Fund-tax R40, §8.1: the tax of one Account for a quarter. The fields from <c>Outcome</c> on are <c>null</c> until the
/// quarter is applied.</summary>
public record FundTaxLineDto(
    Guid Id,
    Guid AccountId,
    string AccountName,
    Guid CustomerId,
    string CustomerName,
    decimal AttributedAmount,
    decimal RatePercent,
    string RateBasis,
    Guid? InvestorRateNoticeId,
    decimal Tax,
    decimal ForeignTaxCredits,
    decimal ForeignTaxCreditsBroughtForward,
    decimal ForeignTaxCreditsUsed,
    decimal ForeignTaxCreditsCarriedForward,
    decimal ForeignTaxCreditsForfeited,
    decimal ImputationCredits,
    decimal ImputationCreditsUsed,
    decimal NetTax,
    string? Outcome,
    decimal? AppliedRatePercent,
    decimal? Price,
    decimal? HeldBefore,
    decimal? Units,
    decimal? Amount,
    Guid? TransactionId,
    DateTimeOffset? AppliedAt,
    FundTaxLineDocumentsDto Documents);

/// <summary>Fund-tax-statements R25: the notice of a unit holder who left; <c>null</c> when there is none, and for every other
/// outcome.</summary>
public sealed record FundTaxLineDocumentsDto(TradeDocumentDto? ExitNotice);
