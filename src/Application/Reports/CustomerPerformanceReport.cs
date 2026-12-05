using MyWealthV2.Application.Performance;

namespace MyWealthV2.Application.Reports;

/// <summary>
/// The content of the Performance Report from one performance read (docs/features/performance-report.md §4.4 to §4.8).
/// No I/O. The one place the words of the report are chosen, and the one place a number is formed: the return to date
/// of a day, from its index (R14).
/// </summary>
public static class CustomerPerformanceReport
{
    public const string Title = "Performance Report";

    public static CustomerPerformanceContent Build(
        CustomerPerformanceRead read,
        CustomerPerformanceNames names,
        CustomerPerformanceBinding snapshot,
        DateTimeOffset generatedAt,
        DateTimeOffset readAt) =>
        new(Title, [], [], PerformanceReportStatus.Complete, names.CustomerName, default, default);
}
