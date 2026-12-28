using System.Globalization;
using System.Xml.Linq;

namespace MyWealthV2.Application.Reports.Charts;

/// <summary>
/// The one builder of the charts of a report (performance-report R29, R31, R36; adviser-portal-chart-look "Charts in a
/// report PDF"). Each chart is an SVG document whose user unit is one point. It reads no clock, no store and no font file:
/// the text is drawn by the SVG in Lato, and the width of a label is reckoned at 0.6 of the text size a character.
/// </summary>
public static partial class ReportChart
{
    // The measures of R31, in points.
    public const double TextSize = 7.5;
    public const double CharWidth = TextSize * 0.6;
    public const string FontFamily = "Lato";
    public const double ValueAxisPadding = 4;
    public const double TimeAxisHeight = 15.5;
    public const double TickMark = 2.5;
    public const double RoomAbove = 5;
    public const double RoomRight = 6;
    public const double RoomAfterEndLabel = 2;
    public const double LeastLabelGap = 5;
    public const double LineWidth = 1.25;
    public const string Dash = "3 2";
    public const double ReferenceWidth = 1;
    public const double HairWidth = 0.5;
    public const double MarkerRadius = 2.5;
    public const double MarkerRing = 1.25;
    public const double LegendGap = 4;
    public const double BarMaxWidth = 16;
    public const double BarShare = 0.6;
    public const double BarRadius = 2.5;
    public const double BarValueGap = 2.5;
    public const double BoxPadWidth = 3;
    public const double BoxPadHeight = 1.5;
    public const double BoxInset = 1;

    // The light values of chart look "Colours", and the ground.
    public const string SeriesColour = "#0B5F7A";
    public const string ReferenceColour = "#7B8594";
    public const string GridColour = "#E3E6EA";
    public const string AxisColour = "#A9B1BC";
    public const string MutedColour = "#5B6472";
    public const string TextColour = "#111827";
    public const string GroundColour = "#FFFFFF";

    /// <summary>The height of a capital, which centres a line of text on a place.</summary>
    private const double CapHeight = TextSize * 0.72;

    /// <summary>The distance between two lines of text.</summary>
    private const double LineHeight = TextSize * 1.2;

    /// <summary>The room under the time axis for the legend: the gap and one line of text.</summary>
    private const double LegendHeight = LegendGap + TextSize + 0.5;

    private const double LegendSwatch = 12;

    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    /// <summary>A line chart (R32, R33): the series, an optional reference line in steps, the end labels, the legend.</summary>
    public static string Line(LineChart chart)
    {
        ArgumentNullException.ThrowIfNull(chart);
        if (chart.Series.Count == 0)
        {
            throw new ArgumentException("A line chart has at least one day.", nameof(chart));
        }

        var series = chart.Series.OrderBy(day => day.Date).ToList();
        var reference = chart.Reference is { Count: > 0 } given ? given.OrderBy(day => day.Date).ToList() : null;
        var values = series.Select(day => day.Value).Concat(reference?.Select(day => day.Value) ?? []).ToList();
        var includesZero = chart.Kind == ChartValueKind.Return || (values.Min() < 0m && values.Max() > 0m);

        // The value axis: the series with its incomplete days, and the reference line as complete days (R32).
        var axis = ReportChartTicks.ValueAxis(
            series.Select(day => new AxisPoint(day.Value, day.Incomplete)).Concat(reference?.Select(day => new AxisPoint(day.Value)) ?? []).ToList(),
            includesZero);
        var labels = chart.Kind == ChartValueKind.Money ? ReportChartTicks.MoneyLabels(axis) : ReportChartTicks.PercentLabels(axis);

        // The end labels: the value and, when the chart has a reference line, the name under it (R36).
        var ends = new List<EndLabel>
        {
            new(series[^1].Value, ValueText(chart, series[^1].Value), reference is null ? null : chart.SeriesName)
        };
        if (reference is not null)
        {
            ends.Add(new EndLabel(reference[^1].Value, ValueText(chart, reference[^1].Value), chart.ReferenceName));
        }

        var gaps = series.Zip(series.Skip(1), (a, b) => b.Date.DayNumber - a.Date.DayNumber > 1).Any(gap => gap);
        var legend = new List<LegendItem>();
        if (chart.IncompleteLegend is { } incompleteLegend && series.Any(day => day.Incomplete))
        {
            legend.Add(new LegendItem(incompleteLegend, true));
        }

        if (chart.GapLegend is { } gapLegend && gaps)
        {
            legend.Add(new LegendItem(gapLegend, false));
        }

        var left = labels.Max(label => label.Length) * CharWidth + ValueAxisPadding;
        var right = chart.Width - (RoomRight + ends.Max(end => Math.Max(end.Value.Length, end.Name?.Length ?? 0)) * CharWidth + RoomAfterEndLabel);
        var plot = new Plot(left, right, RoomAbove, chart.Height - TimeAxisHeight - (legend.Count > 0 ? LegendHeight : 0), axis);
        var (first, last) = (series[0].Date, series[^1].Date);
        double X(DateOnly date) =>
            first == last ? (plot.Left + plot.Right) / 2 : plot.Left + (double)(date.DayNumber - first.DayNumber) / (last.DayNumber - first.DayNumber) * plot.Width;

        var root = Root(chart.Width, chart.Height);
        DrawGrid(root, plot, axis, labels, includesZero);
        DrawTimeAxis(root, plot, first, last, X, chart.Width);

        var clip = new XElement(Svg + "clipPath", new XAttribute("id", "plot"),
            Rect(0, plot.Top, chart.Width, plot.Bottom - plot.Top));
        root.Add(new XElement(Svg + "defs", clip));
        var lines = new XElement(Svg + "g", new XAttribute("clip-path", "url(#plot)"));
        root.Add(lines);

        if (reference is not null)
        {
            lines.Add(new XElement(Svg + "path",
                new XAttribute("class", "reference"),
                new XAttribute("d", Steps(reference, X, plot)),
                new XAttribute("fill", "none"),
                new XAttribute("stroke", ReferenceColour),
                new XAttribute("stroke-width", Number(ReferenceWidth))));
        }

        for (var i = 1; i < series.Count; i++)
        {
            var (a, b) = (series[i - 1], series[i]);
            var dashed = a.Incomplete || b.Incomplete || b.Date.DayNumber - a.Date.DayNumber > 1;
            lines.Add(Stretch(X(a.Date), plot.Y(a.Value), X(b.Date), plot.Y(b.Value), dashed));
        }

        // An incomplete day has a hollow marker; in a run of three or more, the first and the last only. The last day
        // has a filled marker unless it is incomplete. A marker outside the axis is on its edge.
        for (var i = 0; i < series.Count; i++)
        {
            var day = series[i];
            var (x, y) = (X(day.Date), plot.Clamp(plot.Y(day.Value)));
            if (day.Incomplete)
            {
                var before = i > 0 && series[i - 1].Incomplete;
                var after = i < series.Count - 1 && series[i + 1].Incomplete;
                if (!(before && after))
                {
                    root.Add(Marker("marker-hollow", x, y, hollow: true));
                }
            }
            else if (i == series.Count - 1)
            {
                root.Add(Marker("marker-last", x, y, hollow: false));
            }
        }

        DrawEndLabels(root, plot, ends, plot.Right + RoomRight);
        DrawLegend(root, plot.Left, plot.Bottom + TimeAxisHeight + LegendGap, legend);
        return Write(root);
    }

    /// <summary>
    /// A bar chart of returns (R34): one slot per item, a bar from 0 to its value, its label under it, and its value at
    /// its end on a box of the ground colour when every value fits its slot. The value axis includes 0 and takes one more
    /// step on a side where a value would cross the top of the plot or the labels of the slots.
    /// </summary>
    public static string Bars(BarChart chart)
    {
        ArgumentNullException.ThrowIfNull(chart);
        if (chart.Slots.Count == 0)
        {
            throw new ArgumentException("A bar chart has at least one slot.", nameof(chart));
        }

        var values = chart.Slots.Where(slot => slot.Value is not null).Select(slot => slot.Value!.Value).ToList();
        var axis = ReportChartTicks.ValueAxis(values.Select(value => new AxisPoint(value)).ToList(), includesZero: true);
        var bottom = chart.Height - TimeAxisHeight - (chart.Legend is null ? 0 : LegendHeight);
        var texts = chart.Slots.Select(slot => slot.Value is { } value ? ReturnText(value) : null).ToList();

        // The value axis takes one more step while a value written at the end of a bar would leave the plot. The
        // width of the axis follows its labels, and the slots its width.
        Plot plot;
        bool writeValues;
        double slotWidth;
        while (true)
        {
            var labels = ReportChartTicks.PercentLabels(axis);
            var left = labels.Max(label => label.Length) * CharWidth + ValueAxisPadding;
            plot = new Plot(left, chart.Width - RoomRight, RoomAbove, bottom, axis);
            slotWidth = plot.Width / chart.Slots.Count;
            var widest = texts.Where(text => text is not null).Select(text => text!.Length * CharWidth).DefaultIfEmpty(0).Max();
            writeValues = values.Count > 0 && widest + 2 <= slotWidth;
            if (!writeValues || axis.Step == 0m)
            {
                break;
            }

            var reach = BarValueGap + CapHeight;
            var (up, down) = (false, false);
            foreach (var value in values)
            {
                var end = plot.Y(value);
                up |= value > 0m && end - reach < plot.Top;
                down |= value < 0m && end + reach > plot.Bottom;
            }

            if (!up && !down)
            {
                break;
            }

            axis = ReportChartTicks.Spanning(
                axis.Ticks[0] - (down ? axis.Step : 0m), axis.Ticks[^1] + (up ? axis.Step : 0m), axis.Step);
        }

        var root = Root(chart.Width, chart.Height);
        var tickLabels = ReportChartTicks.PercentLabels(axis);
        var axisLines = new List<XElement>();
        for (var i = 0; i < axis.Ticks.Count; i++)
        {
            var tick = axis.Ticks[i];
            var y = plot.Y(tick);
            var isAxis = i == 0 || tick == 0m;
            var line = HorizontalLine(isAxis ? "axis" : "grid", plot.Left, plot.Right, y, isAxis ? AxisColour : GridColour);
            if (isAxis)
            {
                axisLines.Add(line);
            }
            else
            {
                root.Add(line);
            }

            root.Add(Text("value-label", plot.Left - ValueAxisPadding, y + CapHeight / 2, tickLabels[i], "end"));
        }

        var zero = plot.Y(0m);
        var barWidth = Math.Min(BarMaxWidth, slotWidth * BarShare);
        var boxes = new List<XElement>();
        var bars = new List<XElement>();
        var written = new List<XElement>();
        for (var i = 0; i < chart.Slots.Count; i++)
        {
            if (chart.Slots[i].Value is not { } value)
            {
                continue;
            }

            var centre = plot.Left + slotWidth * (i + 0.5);
            var end = plot.Y(value);
            bars.Add(new XElement(Svg + "path",
                new XAttribute("class", "bar"),
                new XAttribute("d", BarPath(centre - barWidth / 2, barWidth, zero, end)),
                new XAttribute("fill", SeriesColour)));
            if (!writeValues)
            {
                continue;
            }

            var text = texts[i]!;
            var rising = value >= 0m;
            var baseline = rising ? end - BarValueGap : end + BarValueGap + CapHeight;
            var boxWidth = text.Length * CharWidth + BoxPadWidth;
            var boxHeight = TextSize + BoxPadHeight;
            var boxY = rising ? end - BoxInset - boxHeight : end + BoxInset;
            boxes.Add(new XElement(Svg + "rect",
                new XAttribute("class", "value-box"),
                new XAttribute("x", Number(centre - boxWidth / 2)),
                new XAttribute("y", Number(boxY)),
                new XAttribute("width", Number(boxWidth)),
                new XAttribute("height", Number(boxHeight)),
                new XAttribute("fill", GroundColour)));
            written.Add(Text("bar-value", centre, baseline, text, "middle", TextColour));
        }

        // The boxes cut the grid lines; the bars and the axis line are drawn over them, and the text over all.
        root.Add(boxes, bars, axisLines);

        var labelY = plot.Bottom + TickMark + 1.5 + CapHeight;
        double? drawnRight = null;
        for (var i = 0; i < chart.Slots.Count; i++)
        {
            var label = chart.Slots[i].Label;
            var centre = plot.Left + slotWidth * (i + 0.5);
            var half = label.Length * CharWidth / 2;
            if ((drawnRight is { } right && centre - half - right < LeastLabelGap) || centre + half > chart.Width)
            {
                continue;
            }

            root.Add(Text("slot-label", centre, labelY, label, "middle"));
            drawnRight = centre + half;
        }

        root.Add(written);
        if (chart.Legend is { } legend)
        {
            var top = plot.Bottom + TimeAxisHeight + LegendGap;
            root.Add(new XElement(Svg + "g",
                new XAttribute("class", "legend"),
                Text("legend-text", plot.Left, top + TextSize / 2 + CapHeight / 2, legend, "start")));
        }

        return Write(root);
    }

    /// <summary>A bar from 0 to its end, with a radius at the end away from 0 and square at 0.</summary>
    private static string BarPath(double left, double width, double zero, double end)
    {
        var radius = Math.Min(BarRadius, Math.Min(width / 2, Math.Abs(zero - end)));
        var rising = end <= zero;
        var inner = rising ? end + radius : end - radius;
        var sweep = rising ? 1 : 0;
        var right = left + width;
        return $"M {Number(left)} {Number(zero)} V {Number(inner)} A {Number(radius)} {Number(radius)} 0 0 {sweep} {Number(left + radius)} {Number(end)} " +
               $"H {Number(right - radius)} A {Number(radius)} {Number(radius)} 0 0 {sweep} {Number(right)} {Number(inner)} V {Number(zero)} Z";
    }

    /// <summary>An amount written in full, as the tables of a report write it: grouped by thousands, with the decimals of its currency.</summary>
    public static string AmountText(decimal value, int decimals) =>
        value.ToString("N" + decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    /// <summary>A return as a chart writes it: a sign and two decimals, "+2.47%".</summary>
    public static string ReturnText(decimal percent)
    {
        var rounded = decimal.Round(percent, 2, MidpointRounding.AwayFromZero);
        return (rounded > 0m ? "+" : "") + rounded.ToString("F2", CultureInfo.InvariantCulture) + "%";
    }

    private static string ValueText(LineChart chart, decimal value) =>
        chart.Kind == ChartValueKind.Money ? AmountText(value, chart.MoneyDecimals) : ReturnText(value);

    private sealed record EndLabel(decimal Of, string Value, string? Name);

    private sealed record LegendItem(string Text, bool Marker);

    /// <summary>The area of the marks: from the value axis to the room of the end labels, from the room above the
    /// highest grid line to the time axis.</summary>
    private sealed record Plot(double Left, double Right, double Top, double Bottom, ValueAxis Axis)
    {
        public double Width => Right - Left;

        public double Y(decimal value)
        {
            var (low, high) = (Axis.Ticks[0], Axis.Ticks[^1]);
            return high == low
                ? (Top + Bottom) / 2
                : Bottom - (double)((value - low) / (high - low)) * (Bottom - Top);
        }

        public double Clamp(double y) => Math.Clamp(y, Top, Bottom);
    }

    private static XElement Root(double width, double height) =>
        new(Svg + "svg",
            new XAttribute("width", Number(width)),
            new XAttribute("height", Number(height)),
            new XAttribute("viewBox", $"0 0 {Number(width)} {Number(height)}"),
            new XElement(Svg + "rect",
                new XAttribute("class", "ground"),
                new XAttribute("x", "0"),
                new XAttribute("y", "0"),
                new XAttribute("width", Number(width)),
                new XAttribute("height", Number(height)),
                new XAttribute("fill", GroundColour)));

    /// <summary>A grid line for each tick, the axis line on the lowest and on 0, and the labels at the left.</summary>
    private static void DrawGrid(XElement root, Plot plot, ValueAxis axis, IReadOnlyList<string> labels, bool includesZero)
    {
        var axisLines = new List<XElement>();
        for (var i = 0; i < axis.Ticks.Count; i++)
        {
            var tick = axis.Ticks[i];
            var y = plot.Y(tick);
            var isAxis = i == 0 || (includesZero && tick == 0m);
            var line = HorizontalLine(isAxis ? "axis" : "grid", plot.Left, plot.Right, y, isAxis ? AxisColour : GridColour);
            if (isAxis)
            {
                axisLines.Add(line);
            }
            else
            {
                root.Add(line);
            }

            root.Add(Text("value-label", plot.Left - ValueAxisPadding, y + CapHeight / 2, labels[i], "end"));
        }

        root.Add(axisLines);
    }

    private static void DrawTimeAxis(XElement root, Plot plot, DateOnly first, DateOnly last, Func<DateOnly, double> x, double width)
    {
        foreach (var tick in ReportChartTicks.TimeTicks(first, last, x, width, CharWidth, LeastLabelGap))
        {
            root.Add(new XElement(Svg + "line",
                new XAttribute("class", "tick"),
                new XAttribute("x1", Number(tick.X)),
                new XAttribute("y1", Number(plot.Bottom)),
                new XAttribute("x2", Number(tick.X)),
                new XAttribute("y2", Number(plot.Bottom + TickMark)),
                new XAttribute("stroke", AxisColour),
                new XAttribute("stroke-width", Number(HairWidth))));
            var anchor = tick.Anchor switch { TickAnchor.Start => "start", TickAnchor.End => "end", _ => "middle" };
            root.Add(Text("time-label", tick.X, plot.Bottom + TickMark + 1.5 + CapHeight, tick.Label, anchor));
        }
    }

    /// <summary>The reference line as steps: it keeps its value up to the next day and moves there.</summary>
    private static string Steps(IReadOnlyList<ChartDay> reference, Func<DateOnly, double> x, Plot plot)
    {
        var path = new List<string> { $"M {Number(x(reference[0].Date))} {Number(plot.Y(reference[0].Value))}" };
        for (var i = 1; i < reference.Count; i++)
        {
            path.Add($"H {Number(x(reference[i].Date))}");
            if (reference[i].Value != reference[i - 1].Value)
            {
                path.Add($"V {Number(plot.Y(reference[i].Value))}");
            }
        }

        return string.Join(' ', path);
    }

    private static XElement Stretch(double x1, double y1, double x2, double y2, bool dashed)
    {
        var line = new XElement(Svg + "line",
            new XAttribute("class", "stretch"),
            new XAttribute("x1", Number(x1)),
            new XAttribute("y1", Number(y1)),
            new XAttribute("x2", Number(x2)),
            new XAttribute("y2", Number(y2)),
            new XAttribute("stroke", SeriesColour),
            new XAttribute("stroke-width", Number(LineWidth)));
        if (dashed)
        {
            line.Add(new XAttribute("stroke-dasharray", Dash), new XAttribute("stroke-linecap", "butt"));
        }
        else
        {
            line.Add(new XAttribute("stroke-linecap", "round"), new XAttribute("stroke-linejoin", "round"));
        }

        return line;
    }

    private static XElement Marker(string cls, double x, double y, bool hollow) =>
        new(Svg + "circle",
            new XAttribute("class", cls),
            new XAttribute("cx", Number(x)),
            new XAttribute("cy", Number(y)),
            new XAttribute("r", Number(MarkerRadius)),
            new XAttribute("fill", hollow ? GroundColour : SeriesColour),
            new XAttribute("stroke", hollow ? SeriesColour : GroundColour),
            new XAttribute("stroke-width", Number(MarkerRing)));

    /// <summary>
    /// R36: each end label beside its last value, the value and under it its name. Two that would overlap are moved
    /// apart, each by half of what is needed, the higher value above.
    /// </summary>
    private static void DrawEndLabels(XElement root, Plot plot, IReadOnlyList<EndLabel> ends, double x)
    {
        var placed = ends
            .Select(end => (End: end, Y: plot.Clamp(plot.Y(end.Of))))
            .OrderBy(end => end.Y)
            .ToList();
        if (placed.Count == 2)
        {
            var (upper, lower) = (placed[0], placed[1]);
            var needed = upper.Y + Below(upper.End) + 1 - (lower.Y - CapHeight / 2);
            if (needed > 0)
            {
                placed[0] = upper with { Y = upper.Y - needed / 2 };
                placed[1] = lower with { Y = lower.Y + needed / 2 };
            }
        }

        foreach (var (end, y) in placed.OrderBy(place => ends.ToList().IndexOf(place.End)))
        {
            var baseline = y + CapHeight / 2;
            var value = Text("end-value", x, baseline, end.Value, "start", TextColour);
            value.Add(new XAttribute("font-weight", "700"));
            root.Add(value);
            if (end.Name is { } name)
            {
                root.Add(Text("end-name", x, baseline + LineHeight, name, "start"));
            }
        }
    }

    /// <summary>How far an end label reaches below the place of its value.</summary>
    private static double Below(EndLabel end) => CapHeight / 2 + (end.Name is null ? 0 : LineHeight) + 2;

    private static void DrawLegend(XElement root, double x, double top, IReadOnlyList<LegendItem> items)
    {
        if (items.Count == 0)
        {
            return;
        }

        var legend = new XElement(Svg + "g", new XAttribute("class", "legend"));
        var middle = top + TextSize / 2;
        foreach (var item in items)
        {
            legend.Add(new XElement(Svg + "line",
                new XAttribute("x1", Number(x)),
                new XAttribute("y1", Number(middle)),
                new XAttribute("x2", Number(x + LegendSwatch)),
                new XAttribute("y2", Number(middle)),
                new XAttribute("stroke", SeriesColour),
                new XAttribute("stroke-width", Number(LineWidth)),
                new XAttribute("stroke-dasharray", Dash),
                new XAttribute("stroke-linecap", "butt")));
            if (item.Marker)
            {
                legend.Add(Marker("legend-marker", x + LegendSwatch / 2, middle, hollow: true));
            }

            var text = Text("legend-text", x + LegendSwatch + 4, middle + CapHeight / 2, item.Text, "start");
            legend.Add(text);
            x += LegendSwatch + 4 + item.Text.Length * CharWidth + 12;
        }

        root.Add(legend);
    }

    private static XElement HorizontalLine(string cls, double x1, double x2, double y, string colour) =>
        new(Svg + "line",
            new XAttribute("class", cls),
            new XAttribute("x1", Number(x1)),
            new XAttribute("y1", Number(y)),
            new XAttribute("x2", Number(x2)),
            new XAttribute("y2", Number(y)),
            new XAttribute("stroke", colour),
            new XAttribute("stroke-width", Number(HairWidth)));

    private static XElement Rect(double x, double y, double width, double height) =>
        new(Svg + "rect",
            new XAttribute("x", Number(x)),
            new XAttribute("y", Number(y)),
            new XAttribute("width", Number(width)),
            new XAttribute("height", Number(height)));

    private static XElement Text(string cls, double x, double y, string text, string anchor, string colour = MutedColour) =>
        new(Svg + "text",
            new XAttribute("class", cls),
            new XAttribute("x", Number(x)),
            new XAttribute("y", Number(y)),
            new XAttribute("font-family", FontFamily),
            new XAttribute("font-size", Number(TextSize)),
            new XAttribute("fill", colour),
            new XAttribute("text-anchor", anchor),
            text);

    private static string Write(XElement root) => root.ToString(SaveOptions.DisableFormatting);

    private static string Number(double value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero).ToString("0.##", CultureInfo.InvariantCulture);
}
