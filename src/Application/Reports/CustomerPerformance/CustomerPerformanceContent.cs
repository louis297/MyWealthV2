using System.Globalization;
using MyWealthV2.Application.Reports.Charts;

namespace MyWealthV2.Application.Reports.CustomerPerformance;

/// <summary>The status of a performance report (docs/features/performance-report.md R16).</summary>
public enum PerformanceReportStatus
{
    Complete,
    Approximate,
    Incomplete
}

/// <summary>
/// The content of a Performance Report (performance-report §4.5): its header, its nine numbered sections and what the
/// footer of every page says. Plain records: <see cref="CustomerPerformanceReport.Build"/> chooses every word, figure and
/// what each chart draws, and <see cref="CustomerPerformancePdf.Render"/> only lays them out.
/// </summary>
public sealed record CustomerPerformanceContent(
    string Title,
    IReadOnlyList<string> Header,
    IReadOnlyList<PerformanceSection> Sections,
    PerformanceReportStatus Status,
    string CustomerName,
    DateOnly From,
    DateOnly To)
{
    /// <summary>§4.5: the title in the footer of every page.</summary>
    public string FooterTitle =>
        string.Create(CultureInfo.InvariantCulture, $"Performance Report, {From:yyyy-MM-dd} to {To:yyyy-MM-dd}");

    /// <summary>R16: "Approximate" or "Incomplete" in the footer of every page; nothing for a complete report.</summary>
    public string? FooterStatus => Status switch
    {
        PerformanceReportStatus.Approximate => "Approximate",
        PerformanceReportStatus.Incomplete => "Incomplete",
        _ => null
    };
}

/// <summary>One numbered section: its title, such as "1. Summary", and its blocks in order.</summary>
public sealed record PerformanceSection(string Title, IReadOnlyList<PerformanceBlock> Blocks);

/// <summary>A block of a section: a line of text, a table, or a row of charts.</summary>
public abstract record PerformanceBlock;

/// <summary>A line of text. A heading starts a part of a section.</summary>
public sealed record PerformanceText(string Text, bool Heading = false) : PerformanceBlock;

/// <summary>A table: its column titles and its rows, each row a cell per column. <paramref name="Widths"/>, when given,
/// are the relative widths of the columns; otherwise each column is as wide as its longest cell.</summary>
public sealed record PerformanceTable(
    IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<string>> Rows, IReadOnlyList<float>? Widths = null) : PerformanceBlock;

/// <summary>A row of charts side by side, each with its title (R29, R32–R34).</summary>
public sealed record PerformanceCharts(IReadOnlyList<PerformanceChart> Charts) : PerformanceBlock;

/// <summary>A chart and its title, and what <see cref="ReportChart"/> is given to draw it.</summary>
public abstract record PerformanceChart(string Title, double Width, double Height);

public sealed record PerformanceLineChart(string Title, LineChart Chart) : PerformanceChart(Title, Chart.Width, Chart.Height);

public sealed record PerformanceBarChart(string Title, BarChart Chart) : PerformanceChart(Title, Chart.Width, Chart.Height);

/// <summary>What the report needs besides the performance read (R13): the names it prints, the External accounts it
/// names as left out, the symbol of each Instrument of a security flow, and the decimal places of each currency.</summary>
public sealed record CustomerPerformanceNames(
    string TenantName,
    string CustomerName,
    IReadOnlyDictionary<Guid, string> AccountNames,
    IReadOnlyList<string> ExternalAccounts,
    IReadOnlyDictionary<Guid, string> InstrumentSymbols,
    IReadOnlyDictionary<string, int> DecimalPlaces);
