using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using MyWealthV2.Application.Reports.Charts;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.Reports.Charts;

/// <summary>Fund-update R39 (docs/features/fund-update.md): the pie of the investment mix, read as XML.</summary>
public partial class ReportChartPieTests
{
    private const string First = "#0B5F7A";
    private const string Second = "#7B8594";
    private const string Third = "#C2691B";

    /// <summary>The mix of §1.1.</summary>
    private static readonly PieSlice[] Example =
    [
        new("Cash and cash equivalents 13.86%", 116_440.00m), new("International fixed interest 3.16%", 26_560.00m),
        new("Australasian equities 47.14%", 396_000.00m), new("International equities 23.71%", 199_200.00m), new("Listed property 10.00%", 84_000.00m),
        new("Other 0.16%", 1_302.36m), new("Unknown 1.98%", 16_600.00m)
    ];

    private static XElement Svg(params PieSlice[] slices) => ChartSvg.Parse(ReportChart.Pie(new PieChart(480, 150, slices)));

    private static PieSlice[] Equal(int count) => [.. Enumerable.Range(1, count).Select(i => new PieSlice($"Slice {i}", 1m))];

    /// <summary>The angle of the two edges of a slice, clockwise from the top, as a share of the whole.</summary>
    private static (double From, double To) Edges(XElement slice)
    {
        var match = SlicePath().Match(slice.Text("d")!);
        match.Success.ShouldBeTrue(slice.Text("d"));
        double Share(string x, string y) => (Math.Atan2(Number(match, x) - Number(match, "cx"), Number(match, "cy") - Number(match, y)) / (2 * Math.PI) + 1) % 1;
        return (Share("x1", "y1"), Share("x2", "y2"));
    }

    private static double FromMiddle(Match line, string x, string y) =>
        Math.Sqrt(Math.Pow(Number(line, x) - 240, 2) + Math.Pow(Number(line, y) - 75, 2));

    private static double Number(Match match, string group) => double.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^M (?<x1>[\d.]+) (?<y1>[\d.]+) L (?<x2>[\d.]+) (?<y2>[\d.]+) H [\d.]+$")]
    private static partial Regex LinePath();

    [GeneratedRegex(@"^M (?<cx>[\d.]+) (?<cy>[\d.]+) L (?<x1>[\d.]+) (?<y1>[\d.]+) A [\d.]+ [\d.]+ 0 (?<large>[01]) 1 (?<x2>[\d.]+) (?<y2>[\d.]+) Z$")]
    private static partial Regex SlicePath();

    [Test]
    public void TheMixOfTheExample_IsDrawnClockwiseFromTheTop_FromItsValues()
    {
        var slices = Svg(Example).Of("path", "slice");

        slices.Count.ShouldBe(7);
        var share = 0d;
        foreach (var (slice, value) in slices.Zip(Example))
        {
            var (from, to) = Edges(slice);
            from.ShouldBe(share, 0.001);
            share += (double)(value.Value / 840_102.36m);
            to.ShouldBe(share % 1, 0.001);
        }

        slices.ShouldAllBe(slice => slice.Text("stroke") == "#FFFFFF" && slice.Text("stroke-width") == "1");
    }

    /// <summary>R39: two fills take turns, and the last of an odd number has the third.</summary>
    [TestCase(2, new[] { First, Second })]
    [TestCase(3, new[] { First, Second, Third })]
    [TestCase(4, new[] { First, Second, First, Second })]
    [TestCase(7, new[] { First, Second, First, Second, First, Second, Third })]
    public void NoTwoNeighbours_ShareAFill(int count, string[] fills) =>
        Svg(Equal(count)).Of("path", "slice").Select(slice => slice.Text("fill")).ShouldBe(fills);

    [Test]
    public void OneSlice_IsAFullCircleInTheFirstColour()
    {
        var svg = Svg(new PieSlice("Cash and cash equivalents 100.00%", 5m));

        svg.Of("path", "slice").ShouldBeEmpty();
        svg.Of("circle", "slice").ShouldHaveSingleItem().Text("fill").ShouldBe(First);
        svg.Of("text", "slice-label").ShouldHaveSingleItem().Value.ShouldBe("Cash and cash equivalents 100.00%");
    }

    /// <summary>R39: a slice of more than a half goes the long way round.</summary>
    [Test]
    public void ASliceOfMoreThanAHalf_IsTheLargeArc() =>
        Svg(new PieSlice("A", 3m), new PieSlice("B", 1m)).Of("path", "slice")
            .Select(slice => SlicePath().Match(slice.Text("d")!).Groups["large"].Value).ShouldBe(["1", "0"]);

    /// <summary>R39: every slice has its label on a line, on the side of the slice, and no two labels of a side overlap or leave the
    /// drawing.</summary>
    [Test]
    public void EachLabel_StandsClearBesideItsSlice()
    {
        foreach (var slices in new[] { Example, Equal(10), [new("Big", 1_000m), .. Equal(6)], [.. Equal(6), new("Big", 1_000m)] })
        {
            var svg = Svg(slices);
            var labels = svg.Of("text", "slice-label");

            labels.Select(label => label.Value).Order().ShouldBe(slices.Select(slice => slice.Label).Order());
            var lines = svg.Of("path", "slice-line").Select(line => LinePath().Match(line.Text("d")!)).ToList();
            lines.Count.ShouldBe(slices.Length);
            // The line leaves the edge of the slice and turns outside the circle: it crosses no slice.
            lines.ShouldAllBe(line => line.Success && FromMiddle(line, "x2", "y2") >= FromMiddle(line, "x1", "y1") - 0.02);
            foreach (var side in labels.GroupBy(label => label.Text("text-anchor")))
            {
                var places = side.Select(label => label.Number("y")).Order().ToList();
                places.Zip(places.Skip(1), (a, b) => b - a).ShouldAllBe(gap => gap >= 8.99);
                places[0].ShouldBeGreaterThan(5);
                places[^1].ShouldBeLessThan(150);
                side.ShouldAllBe(label => side.Key == "start" ? label.Number("x") > 240 : label.Number("x") < 240);
                side.ShouldAllBe(label => label.Value.Length * 4.5 < (side.Key == "start" ? 480 - label.Number("x") : label.Number("x")));
            }
        }
    }

    [Test]
    public void APieWithNothingToDraw_IsRefused()
    {
        Should.Throw<ArgumentException>(() => Svg());
        Should.Throw<ArgumentException>(() => Svg(new PieSlice("A", 1m), new PieSlice("B", 0m)));
    }
}
