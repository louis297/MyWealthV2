using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Limits;

/// <summary>Fund-limits R31: a fund limit check in the list.</summary>
public sealed record FundLimitCheckSummaryDto(
    DateOnly Date,
    bool Complete,
    int LineCount,
    int OutsideCount,
    int NotCheckedCount,
    decimal UnitsOnIssue,
    int InvestorCount,
    decimal? LargestInvestorPercent,
    decimal? UnknownPercent);

/// <summary>Fund-limits R31, §8.1: the fund limit check of one day.</summary>
public sealed record FundLimitCheckDto(
    Guid ManagedFundId,
    DateOnly Date,
    bool Complete,
    decimal UnitsOnIssue,
    int InvestorCount,
    decimal? LargestInvestorPercent,
    int InvestorsAtFivePercent,
    decimal? MixTotal,
    decimal? UnknownPercent,
    FundLimitTargetMixDto? TargetMix,
    IReadOnlyList<FundLimitCheckLineDto> Lines,
    IReadOnlyList<FundLargeInvestorDto> LargeInvestors);

/// <summary>The target investment mix that a check read.</summary>
public sealed record FundLimitTargetMixDto(Guid Id, DateOnly? EffectiveFrom);

/// <summary>Fund-limits R10, R11: one limit of a check.</summary>
public sealed record FundLimitCheckLineDto(
    string Kind, string Group, string? Category, decimal? Measured, int? Min, int? Max, string Status, string? Reason, Guid? BreachId);

/// <summary>Fund-limits R31: a Customer who held 5% of the units or more at the end of the day. The name is that of now, and
/// <c>Kind</c> is the kind of holder of their due diligence record, <c>null</c> without one.</summary>
public sealed record FundLargeInvestorDto(Guid CustomerId, string CustomerName, string? Kind, decimal Units, decimal Percent);

/// <summary>Fund-limits R32: a limit breach in the list. <c>Outcome</c> and <c>AwareOn</c> are those of the current assessment.</summary>
public record FundLimitBreachSummaryDto
{
    public required Guid Id { get; init; }

    public required string Source { get; init; }

    public required string Group { get; init; }

    public required string? Kind { get; init; }

    public required string? Category { get; init; }

    public required string? Title { get; init; }

    public required string Status { get; init; }

    public required string? EndReason { get; init; }

    public required DateOnly FirstDay { get; init; }

    public required DateOnly? LastDay { get; init; }

    /// <summary>Calendar days; an open recorded breach runs to today (UTC).</summary>
    public required int? Days { get; init; }

    public required decimal? FirstMeasured { get; init; }

    public required decimal? LastMeasured { get; init; }

    public required decimal? PeakMeasured { get; init; }

    public required int? Min { get; init; }

    public required int? Max { get; init; }

    public required DateTimeOffset FoundAt { get; init; }

    public required bool Assessed { get; init; }

    public required string? Outcome { get; init; }

    public required DateOnly? AwareOn { get; init; }
}

/// <summary>Fund-limits R32, §8.1: one limit breach with every assessment, the newest first.</summary>
public sealed record FundLimitBreachDto : FundLimitBreachSummaryDto
{
    public required string? Description { get; init; }

    public required decimal? NetAssetValueOnFirstDay { get; init; }

    public required string Currency { get; init; }

    public required UnitPricePersonDto? RecordedBy { get; init; }

    public required FundLimitBreachWithdrawalDto? Withdrawn { get; init; }

    public required IReadOnlyList<FundLimitBreachAssessmentDto> Assessments { get; init; }

    public required string RowVersion { get; init; }
}

/// <summary>Fund-limits R17: why, by whom and when a recorded breach was withdrawn.</summary>
public sealed record FundLimitBreachWithdrawalDto(string Reason, UnitPricePersonDto By, DateTimeOffset At);

/// <summary>Fund-limits R18: what the firm said of a breach. A name is the one of then.</summary>
public sealed record FundLimitBreachAssessmentDto(
    Guid Id,
    string Outcome,
    DateOnly AwareOn,
    string Cause,
    string Reason,
    string? CorrectionSteps,
    string? PreventionSteps,
    string? Timeframe,
    DateOnly? ReportedOn,
    UnitPricePersonDto By,
    DateTimeOffset At,
    bool Current);

public sealed record CreatedFundLimitBreachDto(Guid Id);

public sealed record CreatedFundLimitBreachAssessmentDto(Guid Id);

/// <summary>How a measure of a limit reads.</summary>
internal static class FundLimitMeasures
{
    /// <summary>A share of the assets with 2 decimals, a number of investors with none, and a share of the units with 4.</summary>
    public static decimal? Of(FundLimitKind? kind, decimal? measured) => measured is not { } value ? null : decimal.Round(value, kind switch
    {
        FundLimitKind.MixRange => 2,
        FundLimitKind.MinimumInvestors => 0,
        _ => 4
    });
}
