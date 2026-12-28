using System.Xml.Linq;

namespace MyWealthV2.Application.Reports.Charts;

/// <summary>The two drawings of the Fund Update that are no chart of days or months (fund-update R39): the pie and the risk scale.</summary>
public static partial class ReportChart
{
    /// <summary>The light value of <c>chart-3</c>: the last slice of an odd number.</summary>
    public const string ThirdColour = "#C2691B";

    public const int RiskCategories = 7;
    public const double RiskScaleHeight = 48;

    private const double SliceGap = 1;
    private const double LabelReach = 7;
    private const double LabelLine = 6;
    private const double LabelGap = 2.5;
    private const double RiskBoxHeight = 20;
    private const double RiskBoxGap = 3;
    private const double ArrowLength = 12;
    private const double ArrowHead = 2.5;

    /// <summary>
    /// The slices clockwise from the top, drawn from their values, with a gap in the ground colour between two of them. Two fills take
    /// turns, and the last of an odd number has a third, so that no two neighbours share one: a slice is told from another by its label,
    /// which stands beside it on a short line. Labels that would overlap are moved apart.
    /// </summary>
    public static string Pie(PieChart chart)
    {
        ArgumentNullException.ThrowIfNull(chart);
        if (chart.Slices.Count == 0 || chart.Slices.Any(slice => slice.Value <= 0m))
        {
            throw new ArgumentException("A pie has at least one slice, and each is above 0.", nameof(chart));
        }

        var root = Root(chart.Width, chart.Height);
        var (x, y) = (chart.Width / 2, chart.Height / 2);
        var radius = y - LabelReach - LineHeight;
        var total = chart.Slices.Sum(slice => slice.Value);
        var labels = new List<PieLabel>();
        var before = 0m;
        for (var i = 0; i < chart.Slices.Count; i++)
        {
            var slice = chart.Slices[i];
            var (from, to) = (Turn(before / total), Turn((before + slice.Value) / total));
            before += slice.Value;
            root.Add(chart.Slices.Count == 1
                ? new XElement(Svg + "circle",
                    new XAttribute("class", "slice"),
                    new XAttribute("cx", Number(x)),
                    new XAttribute("cy", Number(y)),
                    new XAttribute("r", Number(radius)),
                    new XAttribute("fill", SeriesColour))
                : new XElement(Svg + "path",
                    new XAttribute("class", "slice"),
                    new XAttribute("d", Slice(x, y, radius, from, to)),
                    new XAttribute("fill", FillOf(i, chart.Slices.Count)),
                    new XAttribute("stroke", GroundColour),
                    new XAttribute("stroke-width", Number(SliceGap)),
                    new XAttribute("stroke-linejoin", "round")));
            var middle = (from + to) / 2;
            labels.Add(new PieLabel(slice.Label, middle, Math.Sin(middle) >= 0));
        }

        foreach (var side in labels.GroupBy(label => label.Right))
        {
            DrawPieLabels(root, x, y, radius, chart.Height, [.. side.OrderBy(label => -Math.Cos(label.Angle))]);
        }

        return Write(root);
    }

    /// <summary>
    /// Seven boxes from left to right, numbered 1 to 7. The box of <paramref name="category"/> is filled with the colour of the text and its
    /// number is in the ground colour; without a category none is. No colour tells one category from another.
    /// </summary>
    public static string RiskScale(double width, int? category)
    {
        if (category is < 1 or > RiskCategories)
        {
            throw new ArgumentOutOfRangeException(nameof(category), category, "A risk category is from 1 to 7.");
        }

        var root = Root(width, RiskScaleHeight);
        var boxWidth = (width - 1 - ((RiskCategories - 1) * RiskBoxGap)) / RiskCategories;
        var top = (RiskScaleHeight - RiskBoxHeight) / 2;
        for (var number = 1; number <= RiskCategories; number++)
        {
            var left = 0.5 + ((number - 1) * (boxWidth + RiskBoxGap));
            var filled = number == category;
            var box = Rect(left, top, boxWidth, RiskBoxHeight);
            box.Add(
                new XAttribute("class", filled ? "risk-box-filled" : "risk-box"),
                new XAttribute("fill", filled ? TextColour : "none"),
                new XAttribute("stroke", filled ? TextColour : AxisColour),
                new XAttribute("stroke-width", Number(ReferenceWidth)));
            var text = Text(
                "risk-number", left + (boxWidth / 2), (RiskScaleHeight + CapHeight) / 2, Number(number), "middle", filled ? GroundColour : TextColour);
            text.Add(new XAttribute("font-weight", "700"));
            root.Add(box, text);
        }

        var (above, below) = (top - LabelGap - 1.5, top + RiskBoxHeight + LabelGap + 1.5 + CapHeight);
        AddEnds(root, width, above, "Potentially lower returns", "Potentially higher returns");
        AddEnds(root, width, below, "Lower risk", "Higher risk");
        return Write(root);
    }

    /// <summary>Two texts at the ends of the scale, each with an arrow that points away from the middle.</summary>
    private static void AddEnds(XElement root, double width, double baseline, string left, string right)
    {
        var middle = baseline - (CapHeight / 2);
        root.Add(
            Arrow(ArrowLength, 0.5, middle),
            Text("risk-text", ArrowLength + LabelGap, baseline, left, "start"),
            Arrow(width - ArrowLength, width - 0.5, middle),
            Text("risk-text", width - ArrowLength - LabelGap, baseline, right, "end"));
    }

    private static XElement Arrow(double from, double to, double y)
    {
        var back = to < from ? ArrowHead : -ArrowHead;
        return new XElement(Svg + "path",
            new XAttribute("class", "risk-arrow"),
            new XAttribute("d", $"M {Number(from)} {Number(y)} H {Number(to)} M {Number(to + back)} {Number(y - ArrowHead)} L {Number(to)} {Number(y)} L {Number(to + back)} {Number(y + ArrowHead)}"),
            new XAttribute("fill", "none"),
            new XAttribute("stroke", MutedColour),
            new XAttribute("stroke-width", "0.75"));
    }

    /// <summary>The fill of slice <paramref name="index"/>. Two slices, or one, need no third colour.</summary>
    private static string FillOf(int index, int count) =>
        count > 2 && count % 2 == 1 && index == count - 1 ? ThirdColour : index % 2 == 0 ? SeriesColour : ReferenceColour;

    /// <summary>A share of the whole as an angle, clockwise from the top.</summary>
    private static double Turn(decimal share) => (double)share * 2 * Math.PI;

    private static string Slice(double x, double y, double radius, double from, double to) =>
        $"M {Number(x)} {Number(y)} L {Number(x + (radius * Math.Sin(from)))} {Number(y - (radius * Math.Cos(from)))} " +
        $"A {Number(radius)} {Number(radius)} 0 {(to - from > Math.PI ? 1 : 0)} 1 {Number(x + (radius * Math.Sin(to)))} {Number(y - (radius * Math.Cos(to)))} Z";

    /// <summary>The labels of one side from top to bottom, each at the height of the middle of its slice, moved down and then up as far as they
    /// need to stand clear of each other inside the drawing.</summary>
    private static void DrawPieLabels(XElement root, double x, double y, double radius, double height, IReadOnlyList<PieLabel> labels)
    {
        var places = labels.Select(label => y - ((radius + LabelReach) * Math.Cos(label.Angle))).ToArray();
        var (top, bottom) = (LineHeight / 2, height - (LineHeight / 2));
        for (var i = 0; i < places.Length; i++)
        {
            places[i] = Math.Max(places[i], i == 0 ? top : places[i - 1] + LineHeight);
        }

        for (var i = places.Length - 1; i >= 0; i--)
        {
            places[i] = Math.Min(places[i], i == places.Length - 1 ? bottom : places[i + 1] - LineHeight);
        }

        for (var i = 0; i < places.Length; i++)
        {
            var (label, side) = (labels[i], labels[i].Right ? 1 : -1);
            var (sin, cos) = (Math.Sin(label.Angle), Math.Cos(label.Angle));
            var end = x + (side * (radius + LabelReach + LabelLine));
            // The line turns outside the circle at the height of its label, so that it crosses no slice.
            var fromMiddle = Math.Min(Math.Abs(y - places[i]), radius);
            var elbow = Math.Max(radius / 2, Math.Sqrt((radius * radius) - (fromMiddle * fromMiddle)) + (LabelReach / 2));
            root.Add(
                new XElement(Svg + "path",
                    new XAttribute("class", "slice-line"),
                    new XAttribute("d", $"M {Number(x + (radius * sin))} {Number(y - (radius * cos))} L {Number(x + (side * elbow))} {Number(places[i])} H {Number(end)}"),
                    new XAttribute("fill", "none"),
                    new XAttribute("stroke", AxisColour),
                    new XAttribute("stroke-width", Number(HairWidth))),
                Text("slice-label", end + (side * LabelGap), places[i] + (CapHeight / 2), label.Text, label.Right ? "start" : "end", TextColour));
        }
    }

    /// <summary>A label of a pie, with the angle of the middle of its slice.</summary>
    private sealed record PieLabel(string Text, double Angle, bool Right);
}
