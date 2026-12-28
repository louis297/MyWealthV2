using MyWealthV2.Application.Reports.CustomerPerformance;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.Reports.FundPricingError;

/// <summary>The content of a Pricing Error Report (docs/features/fund-pricing-errors.md R40): its header, its eight sections, in the
/// blocks of the Performance Report, and the failure of the check of its figures when they do not add up.</summary>
public sealed record PricingErrorReportContent(
    string Title, IReadOnlyList<string> FirmBlock, IReadOnlyList<string> Header, IReadOnlyList<PerformanceSection> Sections, string FirmName,
    string FooterTitle, string? CheckFailure);

/// <summary>R40: what the generator read for one report. No Customer and no Account is named in it.</summary>
public sealed record PricingErrorReportSources(
    IReadOnlyList<string> FirmBlock,
    string FundName,
    string Symbol,
    string? SupervisorName,
    string Currency,
    int CurrencyDecimalPlaces,
    int UnitDecimals,
    PricingErrorStatus Status,
    bool Settled,
    string Cause,
    DateOnly FoundOn,
    IReadOnlyList<PricingErrorReportDay> Days,
    int InstructionCount,
    IReadOnlyList<PricingErrorReportLine> Lines,
    decimal MinimumCompensationAmount,
    decimal FundLoss,
    decimal ManagementFeeExcess,
    decimal FirmPaymentAmount,
    string FirmPaymentReference,
    FirmPaymentStatus FirmPaymentStatus,
    DateTimeOffset? FirmPaymentReceivedAt,
    PricingErrorOutcome Outcome,
    string OutcomeReason,
    PricingErrorReportDecision Proposed,
    PricingErrorReportDecision? Approved,
    DateTimeOffset? AppliedAt,
    DateOnly? CorrectedOn,
    string? PreventionSteps,
    int TaxEntryCount = 0);

public sealed record PricingErrorReportDay(
    DateOnly Date, int PriceDecimals, decimal PublishedPrice, decimal CorrectPrice, decimal ErrorPercent, decimal PricedNetAssetValue,
    decimal CorrectNetAssetValue, decimal ThresholdPercent, bool ReachesThreshold, decimal ManagementFeeExcess);

/// <summary>A compensation line, with its Customer as a number that tells two lines of one Customer apart, and whether the Account holds
/// units of the fund when the report is made.</summary>
public sealed record PricingErrorReportLine(
    int CustomerId, bool HoldsUnits, CompensationPosition Position, decimal Loss, decimal? Units, decimal? Amount, bool BelowMinimum,
    CompensationRemedy? Remedy);

public sealed record PricingErrorReportDecision(string Person, DateTimeOffset At);
