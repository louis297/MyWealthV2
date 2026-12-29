using MyWealthV2.Application.Reports.CustomerPerformance;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.Reports.LimitBreach;

/// <summary>The content of a Limit Breach Report (docs/features/fund-limits.md R29): its header and its three sections, in the blocks of the
/// Performance Report.</summary>
public sealed record LimitBreachReportContent(
    string Title, IReadOnlyList<string> FirmBlock, IReadOnlyList<string> Header, IReadOnlyList<PerformanceSection> Sections, string FirmName,
    string FooterTitle);

/// <summary>R28: what the generator read for one report. <c>Breaches</c> are those of the quarter with their assessments, by the first day and
/// then by the id; <c>DaysNotChecked</c> counts the days of the quarter on which a range could not be checked for a valuation that left
/// something out. No Customer, no Account and no unit holder is in it.</summary>
public sealed record LimitBreachReportSources(
    IReadOnlyList<string> FirmBlock,
    string FundName,
    string Symbol,
    string? SchemeName,
    string Currency,
    DateOnly QuarterEnd,
    IReadOnlyList<FundLimitBreach> Breaches,
    int DaysNotChecked,
    bool HasRanges,
    bool HasTaxSettings);
