using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Reports.CustomerTradeConfirmation;

namespace MyWealthV2.Application.ManagedFunds.PricingErrors;

public sealed record CreatedPricingErrorDto(Guid Id);

/// <summary>Fund-pricing-errors R41: a pricing error as a list item has it.</summary>
public sealed record PricingErrorSummaryDto(
    Guid Id,
    string Status,
    bool Settled,
    DateOnly FirstDay,
    DateOnly LastDay,
    int DayCount,
    decimal LargestErrorPercent,
    bool ReachesThreshold,
    string Currency,
    int DealCount,
    decimal FirmPaymentAmount,
    DateOnly FoundOn,
    DateTimeOffset EnteredAt);

/// <summary>Fund-pricing-errors R42: a pricing error read by itself.</summary>
public sealed record PricingErrorDto(
    Guid Id,
    Guid ManagedFundId,
    string Status,
    bool Settled,
    string Cause,
    string? NoticeText,
    DateOnly FoundOn,
    DateOnly FirstDay,
    DateOnly LastDay,
    int DayCount,
    decimal LargestErrorPercent,
    bool ReachesThreshold,
    string Currency,
    int DealCount,
    IReadOnlyList<PricingErrorDayDto> Days,
    PricingErrorTotalsDto Totals,
    PricingErrorFirmPaymentDto FirmPayment,
    PricingErrorProposalDto? Proposal,
    PersonRefDto? ApprovedBy,
    DateTimeOffset? ApprovedAt,
    PersonRefDto EnteredBy,
    DateTimeOffset EnteredAt,
    DateOnly? AppliedDay,
    DateTimeOffset? AppliedAt,
    DateOnly? CorrectedOn,
    string? PreventionSteps,
    IReadOnlyList<string> Allowed,
    string RowVersion);

public sealed record PricingErrorDayDto(
    DateOnly Date,
    decimal PublishedPrice,
    string Basis,
    decimal PricedNetAssetValue,
    decimal UnitsOnIssue,
    int PriceDecimals,
    decimal CorrectNetAssetValue,
    decimal CorrectPrice,
    decimal ErrorPercent,
    decimal ThresholdPercent,
    bool ReachesThreshold,
    decimal Overstatement,
    decimal ManagementFeeExcess,
    int DealCount);

/// <summary>Fund-pricing-errors R42. <c>UnitsIssued</c>, <c>AmountPaid</c> and <c>AmountOutsidePlatform</c> are <c>null</c> until the
/// error is applied.</summary>
public sealed record PricingErrorTotalsDto(
    int DisadvantagedCount,
    int AdvantagedCount,
    int UnaffectedCount,
    int BelowMinimumCount,
    decimal Compensation,
    decimal BelowMinimumAmount,
    decimal? UnitsIssued,
    decimal? AmountPaid,
    decimal? AmountOutsidePlatform,
    decimal FundLoss,
    decimal ManagementFeeExcess,
    decimal MinimumCompensationAmount);

public sealed record PricingErrorFirmPaymentDto(
    decimal Amount, string Reference, string Status, DateTimeOffset? ReceivedAt, Guid? TransactionId);

public sealed record PricingErrorProposalDto(string Outcome, string Reason, PersonRefDto ProposedBy, DateTimeOffset ProposedAt);

/// <summary>Fund-pricing-errors R43: a deal at a price of the error, as dealt and at the correct price. <c>Kind</c> is that of the
/// instruction, or <c>TaxCancellation</c> or <c>TaxIssue</c>, which name a tax line in the place of an instruction (fund-tax
/// R42).</summary>
public sealed record PricingErrorDealDto(
    Guid? DealingInstructionId,
    DateOnly PricingDay,
    string Kind,
    string? Form,
    Guid AccountId,
    string AccountName,
    Guid CustomerId,
    string CustomerName,
    decimal PublishedPrice,
    decimal CorrectPrice,
    decimal Units,
    decimal Amount,
    decimal CorrectUnits,
    decimal CorrectAmount,
    decimal UnitsShort,
    decimal CashShort,
    decimal Loss,
    Guid CompensationLineId,
    Guid? FundTaxLineId);

/// <summary>Fund-pricing-errors R43: what one account is owed, or gained. <c>ExpectedRemedy</c> is what the line would get now;
/// <c>Settled</c> is set on a line that was paid by a settlement.</summary>
public sealed record PricingErrorCompensationLineDto(
    Guid Id,
    Guid AccountId,
    string AccountName,
    Guid CustomerId,
    string CustomerName,
    string Position,
    decimal Loss,
    decimal? Units,
    decimal? Amount,
    bool BelowMinimum,
    string? Remedy,
    string? ExpectedRemedy,
    Guid? TransactionId,
    Guid? DealingSettlementId,
    bool? Settled,
    DateTimeOffset? AppliedAt,
    CompensationPaidOutsideDto? PaidOutside,
    CompensationDocumentsDto Documents,
    string RowVersion);

public sealed record CompensationPaidOutsideDto(DateOnly PaidOn, string Note, PersonRefDto By, DateTimeOffset At);

/// <summary>Fund-pricing-errors R43: the notice of a line; <c>null</c> when there is none.</summary>
public sealed record CompensationDocumentsDto(TradeDocumentDto? Notice);
