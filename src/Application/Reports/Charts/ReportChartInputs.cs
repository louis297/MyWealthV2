namespace MyWealthV2.Application.Reports.Charts;

/// <summary>What the value axis of a line chart is of: money, with the decimal places of its currency, or a return in
/// percent.</summary>
public enum ChartValueKind
{
    Money,
    Return
}

/// <summary>A day of a line chart: its value and whether the day is incomplete.</summary>
public sealed record ChartDay(DateOnly Date, decimal Value, bool Incomplete = false);

/// <summary>
/// What a line chart draws (performance-report R29, R32, R33): its size in points, the series, an optional reference line
/// with its name, what the axis is of, the name of the series for its end label when the chart has a reference line, and
/// the words of the legend for an incomplete day and for a stretch across days that are not in the series.
/// </summary>
public sealed record LineChart(
    double Width,
    double Height,
    IReadOnlyList<ChartDay> Series,
    ChartValueKind Kind,
    int MoneyDecimals = 2,
    string? SeriesName = null,
    IReadOnlyList<ChartDay>? Reference = null,
    string? ReferenceName = null,
    string? IncompleteLegend = null,
    string? GapLegend = null);

/// <summary>A slot of a bar chart: its label and its value, none for a slot with no bar.</summary>
public sealed record BarSlot(string Label, decimal? Value);

/// <summary>What a bar chart of returns draws (performance-report R34): its size in points, its slots, and an optional
/// line of legend.</summary>
public sealed record BarChart(double Width, double Height, IReadOnlyList<BarSlot> Slots, string? Legend = null);

/// <summary>A slice of a pie: its label, with the figure in it, and its size.</summary>
public sealed record PieSlice(string Label, decimal Value);

/// <summary>What a pie draws (fund-update R39): its size in points and its slices, each above 0, in their order.</summary>
public sealed record PieChart(double Width, double Height, IReadOnlyList<PieSlice> Slices);
