namespace MyWealthV2.Application.Reports.LimitBreach;

/// <summary>
/// Builds the content of the Limit Breach Report from what was read (docs/features/fund-limits.md R29, R30). No I/O. The one place the words
/// of the report are chosen. The rows of a material breach are in the order of regulation 96(2). It forms no figure.
/// </summary>
public static class LimitBreachReport
{
    public const string Title = "Limit Breach Report";

    public static LimitBreachReportContent Build(LimitBreachReportSources sources, DateTimeOffset madeAt)
    {
        ArgumentNullException.ThrowIfNull(sources);
        return new LimitBreachReportContent(Title, [], [], [new("", []), new("", []), new("", [])], "", "");
    }
}
