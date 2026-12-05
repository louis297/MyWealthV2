namespace MyWealthV2.Application.Reports.Charts;

/// <summary>A value of a chart, and whether its day is incomplete.</summary>
public sealed record AxisPoint(decimal Value, bool Incomplete = false);

/// <summary>The ticks of the value axis and the step between them. A step of 0 is the one tick of a chart of zeros.</summary>
public sealed record ValueAxis(decimal Step, IReadOnlyList<decimal> Ticks);

/// <summary>Where the label of a tick of the time axis sits against the tick.</summary>
public enum TickAnchor
{
    Start,
    Middle,
    End
}

/// <summary>A tick of the time axis: its day, its place, its label and where the label sits against the tick.</summary>
public sealed record TimeTick(DateOnly Date, double X, string Label, TickAnchor Anchor);

/// <summary>
/// The rules of adviser-portal-chart-look "Ticks" for a chart of a report (performance-report R30): the value axis, the
/// labels of money and of a return, and the time axis. The C# form of <c>src/AdviserPortal/src/shared/chart/ticks.ts</c>.
/// The width of a character and the least gap between two labels are arguments, because the chart look writes its rules
/// in pixels for the portal; called with 7 and 8 they give its worked cases.
/// </summary>
public static class ReportChartTicks
{
    /// <summary>"The value axis", rules 1 to 4.</summary>
    public static ValueAxis ValueAxis(IReadOnlyList<AxisPoint> points, bool includesZero) => new(0m, []);

    /// <summary>The labels of a chart of money.</summary>
    public static IReadOnlyList<string> MoneyLabels(ValueAxis axis) => [];

    /// <summary>The labels of a return: the decimals the step needs, "%", and "+" above 0.</summary>
    public static IReadOnlyList<string> PercentLabels(ValueAxis axis) => [];

    /// <summary>"The time axis": the ticks of the span, then the rules of the edges, of the room and of never fewer than two.</summary>
    public static IReadOnlyList<TimeTick> TimeTicks(
        DateOnly first, DateOnly last, Func<DateOnly, double> x, double svgWidth, double charWidth, double leastGap) => [];
}
