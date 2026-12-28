using MyWealthV2.Application.Reports.CustomerPerformance;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;

namespace MyWealthV2.Application.Reports.FundTaxReturn;

/// <summary>Fund-tax-statements R41: what the generator read for one report: the tax year of the fund, each applied quarter of it with its
/// return figures, oldest first, and the records of the files made, oldest first.</summary>
public sealed record FundTaxReturnSources(
    IReadOnlyList<string> FirmBlock,
    string FundName,
    string Symbol,
    string Currency,
    IrdNumber? FundIrdNumber,
    DateOnly MultiRatePieFrom,
    FundTaxYear Year,
    IReadOnlyList<FundTaxReturnQuarter> Quarters,
    int HoldersWithoutIrdNumber,
    IReadOnlyList<InlandRevenueFile> Files);

public sealed record FundTaxReturnQuarter(FundTaxQuarter Quarter, QuarterReturnFigures Figures);

/// <summary>The content of a Fund Tax Return Report: its header and its four sections, in the blocks of the Performance Report.</summary>
public sealed record FundTaxReturnContent(
    IReadOnlyList<string> FirmBlock, IReadOnlyList<string> Header, IReadOnlyList<PerformanceSection> Sections, string FooterTitle);

/// <summary>Builds the content of the Fund Tax Return Report from what was read (docs/features/fund-tax-statements.md R41).</summary>
public static class FundTaxReturnReport
{
    public static FundTaxReturnContent Build(FundTaxReturnSources sources, DateTimeOffset generatedAt) => new(
        [], ["", "", "", "", ""],
        [.. Enumerable.Range(0, 4).Select(_ => new PerformanceSection("", [new PerformanceTable([], [], []), new PerformanceText(""), new PerformanceText("")]))], "");
}
