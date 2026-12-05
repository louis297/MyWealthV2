using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using MyWealthV2.Application.Reports.Charts;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.Reports.Charts;

/// <summary>Performance-report R31, R34: a bar chart of the return of each month, read as XML.</summary>
public partial class ReportChartBarsTests
{
    private const string Approximate = "Section 3 says which months are approximate.";

    private static XElement Svg(BarChart chart) => ChartSvg.Parse(ReportChart.Bars(chart));

    private static BarChart Chart(params decimal?[] values) =>
        new(381, 130, values.Select((value, i) => new BarSlot(i == 0 ? "Jan 2026" : ((i % 12) + 1).ToString(CultureInfo.InvariantCulture), value)).ToList());

    /// <summary>The place of a bar: its left and right, and the y of its end and of 0.</summary>
    private static (double Left, double Right, double End, double Base) Bar(XElement bar)
    {
        var match = BarPath().Match(bar.Text("d")!);
        match.Success.ShouldBeTrue(bar.Text("d"));
        double N(string group) => double.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);
        return (N("left"), N("right"), N("end"), N("base"));
    }

    [GeneratedRegex(@"^M (?<left>[-\d.]+) (?<base>[-\d.]+) V [-\d.]+ A [\d.]+ [\d.]+ 0 0 [01] [-\d.]+ (?<end>[-\d.]+) H [-\d.]+ A [\d.]+ [\d.]+ 0 0 [01] (?<right>[-\d.]+) [-\d.]+ V [-\d.]+ Z$")]
    private static partial Regex BarPath();

    [Test]
    public void TheMonthsOfTheExample_HaveTheBarsAndTheLabelsOfTheSpec()
    {
        var svg = Svg(new BarChart(381, 130, [new BarSlot("Jun 2026", 1.0493m), new BarSlot("Jul", 1.4063m)], Approximate));

        (svg.Text("width"), svg.Text("height")).ShouldBe(("381", "130"));
        svg.Of("path", "bar").Count.ShouldBe(2);
        svg.Of("text", "slot-label").Select(label => label.Value).ShouldBe(["Jun 2026", "Jul"]);
        svg.Of("text", "bar-value").Select(label => label.Value).ShouldBe(["+1.05%", "+1.41%"]);
        // The step to +2.0% is added so that the value of the July bar stays under the top.
        svg.Of("text", "value-label").Select(label => label.Value).ShouldBe(["0.0%", "+0.5%", "+1.0%", "+1.5%", "+2.0%"]);
        svg.Of("g", "legend").SelectMany(legend => legend.Descendants(ChartSvg.Ns + "text")).Select(text => text.Value).ShouldBe([Approximate]);
    }

    [Test]
    public void ABar_IsAtMost16Wide_And60PercentOfItsSlot_FromZeroToItsValue_InTheSeriesColour()
    {
        var wide = Svg(Chart(1m, 2m));
        wide.Of("path", "bar").Count.ShouldBe(2);
        wide.Of("path", "bar").Select(Bar).ShouldAllBe(bar => Math.Abs(bar.Right - bar.Left - 16) < 0.01);
        wide.Of("path", "bar").ShouldAllBe(bar => bar.Text("fill") == "#0B5F7A");

        var narrow = Svg(Chart(Enumerable.Range(1, 40).Select(i => (decimal?)i / 10m).ToArray()));
        var axis = narrow.Of("line", "axis").First();
        var slot = (axis.Number("x2") - axis.Number("x1")) / 40;
        narrow.Of("path", "bar").Select(Bar).ShouldAllBe(bar => Math.Abs(bar.Right - bar.Left - slot * 0.6) < 0.02);

        var zero = wide.Of("line", "axis").Single(line => true);
        wide.Of("path", "bar").Select(Bar).ShouldAllBe(bar => Math.Abs(bar.Base - zero.Number("y1")) < 0.01 && bar.End < bar.Base);
    }

    [Test]
    public void ASlotWithNoReturn_HasItsLabel_AndNoBar()
    {
        var svg = Svg(Chart(1m, null, 2m));

        svg.Of("path", "bar").Count.ShouldBe(2);
        svg.Of("text", "slot-label").Count.ShouldBe(3);
        svg.Of("text", "bar-value").Select(label => label.Value).ShouldBe(["+1.00%", "+2.00%"]);
    }

    [Test]
    public void ANegativeBar_GoesDownFromZero_WithItsValueUnderIt_AndTheAxisTakesOneMoreStepAtTheBottom()
    {
        var svg = Svg(Chart(-1.45m, 0.3m));

        svg.Of("text", "value-label").Select(label => label.Value).ShouldBe(["-2.0%", "-1.5%", "-1.0%", "-0.5%", "0.0%", "+0.5%"]);
        var negative = Bar(svg.Of("path", "bar")[0]);
        negative.End.ShouldBeGreaterThan(negative.Base);
        svg.Of("text", "bar-value")[0].Number("y").ShouldBeGreaterThan(negative.End);
        svg.Of("text", "bar-value").Select(label => label.Value).ShouldBe(["-1.45%", "+0.30%"]);
    }

    [Test]
    public void NoValueIsWritten_WhenTheWidestDoesNotFitItsSlot()
    {
        var svg = Svg(Chart(Enumerable.Range(1, 60).Select(i => (decimal?)(i % 7 - 3)).ToArray()));

        svg.Of("path", "bar").Count.ShouldBeGreaterThan(0);
        svg.Of("text", "bar-value").ShouldBeEmpty();
        svg.Of("rect", "value-box").ShouldBeEmpty();
    }

    [Test]
    public void EachValue_StandsOnABoxOfTheGroundColour_OverTheGridLines_UnderTheText_AndTouchingNoBar()
    {
        var svg = Svg(new BarChart(381, 130, [new BarSlot("Jun 2026", 1.0493m), new BarSlot("Jul", 1.4063m)]));

        var boxes = svg.Of("rect", "value-box");
        var values = svg.Of("text", "bar-value");
        boxes.Count.ShouldBe(2);
        boxes.ShouldAllBe(box => box.Text("fill") == "#FFFFFF");
        boxes.Select(box => box.Number("width")).ShouldBe(values.Select(value => value.Value.Length * 4.5 + 3), tolerance: 0.01);
        boxes.ShouldAllBe(box => Math.Abs(box.Number("height") - 9) < 0.01);

        var lastGrid = svg.Of("line", "grid").Max(line => svg.Order(line));
        boxes.ShouldAllBe(box => svg.Order(box) > lastGrid);
        boxes.ShouldAllBe(box => svg.Order(box) < values.Min(value => svg.Order(value)));
        boxes.ShouldAllBe(box => svg.Order(box) < svg.Of("path", "bar").Min(bar => svg.Order(bar)));
        boxes.ShouldAllBe(box => svg.Order(box) < svg.Of("line", "axis").Min(line => svg.Order(line)));

        foreach (var (box, bar) in boxes.Zip(svg.Of("path", "bar").Select(Bar)))
        {
            // Above a bar that rises, the box ends 1 point before the end of the bar.
            (box.Number("y") + box.Number("height")).ShouldBe(bar.End - 1, 0.01);
        }
    }

    [Test]
    public void ASlotLabel_ThatWouldBeTooCloseToTheOneBefore_IsNotDrawn()
    {
        var slots = Enumerable.Range(0, 24)
            .Select(i => new BarSlot(i % 12 == 0 ? $"Jan {2026 + i / 12}" : new DateOnly(2026, i % 12 + 1, 1).ToString("MMM", CultureInfo.InvariantCulture), 1m))
            .ToList();

        var svg = Svg(new BarChart(381, 130, slots));

        var labels = svg.Of("text", "slot-label");
        labels.ShouldNotBeEmpty();
        labels.Count.ShouldBeLessThan(24);
        labels[0].Value.ShouldBe("Jan 2026");
        for (var i = 1; i < labels.Count; i++)
        {
            var before = labels[i - 1].Number("x") + labels[i - 1].Value.Length * 4.5 / 2;
            var after = labels[i].Number("x") - labels[i].Value.Length * 4.5 / 2;
            (after - before).ShouldBeGreaterThanOrEqualTo(5);
        }

        labels.ShouldAllBe(label => label.Number("x") + label.Value.Length * 4.5 / 2 <= 381);
    }

    [Test]
    public void TheMeasures_AreThoseOfR31()
    {
        var svg = Svg(Chart(1.0493m, 1.4063m));

        var lines = svg.Of("line", "grid").Concat(svg.Of("line", "axis")).ToList();
        lines.ShouldNotBeEmpty();
        // As wide as "+0.5%" plus 4, and 6 points of room at the right.
        lines.ShouldAllBe(line => line.Number("x1") == 5 * 4.5 + 4 && line.Number("x2") == 381 - 6);
        lines.Min(line => line.Number("y1")).ShouldBe(5);
        svg.Of("path", "bar").ShouldAllBe(bar => Regex.IsMatch(bar.Text("d")!, @" A 2\.5 2\.5 "));
        svg.Of("g", "legend").ShouldBeEmpty();
        svg.Descendants(ChartSvg.Ns + "text").ShouldAllBe(text => text.Text("font-family") == "Lato" && text.Text("font-size") == "7.5");
    }
}
