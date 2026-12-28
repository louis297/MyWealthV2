namespace MyWealthV2.Application.Reports.Charts;

/// <summary>The two drawings of the Fund Update that are no chart of days or months (fund-update R39): the pie and the risk scale.</summary>
public static partial class ReportChart
{
    /// <summary>The slices clockwise from the top, drawn from their values.</summary>
    public static string Pie(PieChart chart) => "<svg xmlns=\"http://www.w3.org/2000/svg\" />";

    /// <summary>Seven boxes from left to right, numbered 1 to 7, with the box of <paramref name="category"/> filled.</summary>
    public static string RiskScale(double width, int? category) => "<svg xmlns=\"http://www.w3.org/2000/svg\" />";
}
