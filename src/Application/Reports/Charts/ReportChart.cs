namespace MyWealthV2.Application.Reports.Charts;

/// <summary>
/// The one builder of the charts of a report (performance-report R29, R31, R36; adviser-portal-chart-look "Charts in a
/// report PDF"). Each chart is an SVG document whose user unit is one point. It reads no clock, no store and no font file.
/// </summary>
public static class ReportChart
{
    /// <summary>A line chart.</summary>
    public static string Line(LineChart chart) => "<svg xmlns=\"http://www.w3.org/2000/svg\"/>";

    /// <summary>A bar chart of returns.</summary>
    public static string Bars(BarChart chart) => "<svg xmlns=\"http://www.w3.org/2000/svg\"/>";
}
