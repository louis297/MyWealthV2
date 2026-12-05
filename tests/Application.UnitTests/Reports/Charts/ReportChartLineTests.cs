using System.Xml.Linq;
using MyWealthV2.Application.Reports.Charts;
using MyWealthV2.Domain.Performance;
using MyWealthV2.Domain.UnitTests.Performance;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.Reports.Charts;

/// <summary>Performance-report R29, R31–R33, R35, R36: a line chart of a report, read as XML.</summary>
public class ReportChartLineTests
{
    private static DateOnly D(int day) => new DateOnly(2026, 7, 1).AddDays(day - 1);

    private static LineChart Money(IReadOnlyList<ChartDay> days, IReadOnlyList<ChartDay>? reference = null) =>
        new(782, 150, days, ChartValueKind.Money, 2, "Value", reference, reference is null ? null : "Start value plus net money in",
            "Incomplete day");

    private static List<ChartDay> Days(params (decimal Value, bool Incomplete)[] values) =>
        values.Select((value, i) => new ChartDay(D(i + 1), value.Value, value.Incomplete)).ToList();

    private static AccountReturn Example => CustomerExample.Compute(CustomerExample.Jun(15), CustomerExample.Jul(5));

    /// <summary>Chart 1 of §1.1: the value of each day and the contributed value.</summary>
    private static LineChart ValueChart()
    {
        var days = Example.Days;
        return Money(
            days.Select(day => new ChartDay(day.Date, day.Value!.Value, !day.Complete)).ToList(),
            days.Select(day => new ChartDay(day.Date, day.Contributed!.Value)).ToList());
    }

    /// <summary>Chart 2 of §1.1: the return to date after advisory fees of each day that has an index.</summary>
    private static LineChart ReturnChart() =>
        new(381, 130,
            Example.Days.Where(day => day.Index is not null)
                .Select(day => new ChartDay(day.Date, decimal.Round((day.Index!.Value - 1m) * 100m, 4, MidpointRounding.AwayFromZero)))
                .ToList(),
            ChartValueKind.Return,
            GapLegend: "Across days that could not be used");

    private static XElement Svg(LineChart chart) => ChartSvg.Parse(ReportChart.Line(chart));

    [Test]
    public void TheSvg_HasTheSizeOfTheChart_InPoints_OnTheGroundColour()
    {
        var svg = Svg(ValueChart());

        (svg.Text("width"), svg.Text("height"), svg.Text("viewBox")).ShouldBe(("782", "150", "0 0 782 150"));
        var ground = svg.Of("rect", "ground").ShouldHaveSingleItem();
        (ground.Text("fill"), ground.Number("width"), ground.Number("height")).ShouldBe(("#FFFFFF", 782, 150));
    }

    [Test]
    public void EveryText_IsLatoAt7Point5_LabelsMuted_AndAValueInTheTextColourAtWeight700()
    {
        var svg = Svg(ValueChart());

        var texts = svg.Descendants(ChartSvg.Ns + "text").ToList();
        texts.ShouldNotBeEmpty();
        texts.ShouldAllBe(text => text.Text("font-family") == "Lato" && text.Text("font-size") == "7.5");
        svg.Of("text", "value-label").Concat(svg.Of("text", "time-label")).Concat(svg.Of("text", "end-name"))
            .ShouldAllBe(text => text.Text("fill") == "#5B6472");
        svg.Of("text", "end-value").ShouldAllBe(text => text.Text("fill") == "#111827" && text.Text("font-weight") == "700");
    }

    [Test]
    public void OneStretchPerPairOfDays_DashedWhereItStartsOrEndsOnAnIncompleteDay()
    {
        var svg = Svg(Money(Days((100m, false), (101m, false), (60m, true), (102m, false), (103m, false))));

        var stretches = svg.Of("line", "stretch");
        stretches.Count.ShouldBe(4);
        stretches.Select(line => line.Text("stroke-dasharray")).ShouldBe([null, "3 2", "3 2", null]);
        stretches.ShouldAllBe(line => line.Text("stroke") == "#0B5F7A" && line.Text("stroke-width") == "1.25");
        stretches.Where(line => line.Text("stroke-dasharray") == null)
            .ShouldAllBe(line => line.Text("stroke-linecap") == "round" && line.Text("stroke-linejoin") == "round");
        stretches.Where(line => line.Text("stroke-dasharray") != null).ShouldAllBe(line => line.Text("stroke-linecap") == "butt");
    }

    [Test]
    public void AnIncompleteDay_HasAHollowMarker_TheFirstAndTheLastOnlyInARunOfThreeOrMore()
    {
        var values = Enumerable.Range(1, 12).Select(day => (100m + day, day is 2 or 4 or 5 or (>= 7 and <= 11))).ToArray();
        var chart = Money(Days(values));
        var svg = Svg(chart);

        var hollow = svg.Of("circle", "marker-hollow");
        var xs = hollow.Select(marker => marker.Number("cx")).ToList();
        var x = Places(svg, chart);
        xs.ShouldBe([x[2], x[4], x[5], x[7], x[11]], tolerance: 0.01);
        hollow.ShouldAllBe(marker => marker.Text("fill") == "#FFFFFF" && marker.Text("stroke") == "#0B5F7A"
                                     && marker.Text("r") == "2.5" && marker.Text("stroke-width") == "1.25");
    }

    [Test]
    public void TheLastDay_HasAFilledMarker_OrAHollowOneWhenItIsIncomplete()
    {
        var svg = Svg(Money(Days((100m, false), (101m, false), (102m, false))));

        var last = svg.Of("circle", "marker-last").ShouldHaveSingleItem();
        (last.Text("fill"), last.Text("stroke"), last.Text("r"), last.Text("stroke-width")).ShouldBe(("#0B5F7A", "#FFFFFF", "2.5", "1.25"));
        svg.Of("circle", "marker-hollow").ShouldBeEmpty();

        var incomplete = Svg(Money(Days((100m, false), (101m, false), (102m, true))));
        incomplete.Of("circle", "marker-last").ShouldBeEmpty();
        incomplete.Of("circle", "marker-hollow").Count.ShouldBe(1);
    }

    [Test]
    public void AnIncompleteDayOutsideTheAxis_HasItsMarkerOnTheEdge_AndTheLineIsCut()
    {
        var svg = Svg(Money(Days((100m, false), (101m, false), (10m, true), (102m, false))));

        svg.Of("line", "axis").ShouldNotBeEmpty();
        var lowest = svg.Of("line", "axis").First().Number("y1");
        svg.Of("circle", "marker-hollow").ShouldHaveSingleItem().Number("cy").ShouldBe(lowest, 0.01);
        var clip = svg.Descendants(ChartSvg.Ns + "clipPath").ShouldHaveSingleItem();
        clip.Attribute("id").ShouldNotBeNull();
        svg.Of("line", "stretch").ShouldAllBe(line => line.Parent!.Text("clip-path") == $"url(#{clip.Text("id")})");
    }

    [Test]
    public void TheReferenceLine_IsDrawnInSteps_AndCountsForTheAxis()
    {
        var svg = Svg(Money(
            Days((100m, false), (101m, false), (102m, false), (103m, false)),
            Days((50m, false), (50m, false), (80m, false), (80m, false))));

        var reference = svg.Of("path", "reference").ShouldHaveSingleItem();
        (reference.Text("stroke"), reference.Text("stroke-width"), reference.Text("fill")).ShouldBe(("#7B8594", "1", "none"));
        var commands = reference.Text("d")!.Where(char.IsLetter).ToArray();
        commands.ShouldBe(['M', 'H', 'H', 'V', 'H']);
        svg.Of("text", "value-label").Select(label => label.Value).ShouldBe(["40", "60", "80", "100", "120"]);
    }

    [Test]
    public void AReferenceLineWithNoValueOnADay_IsNotDrawn_AndTheValueIsTheOnlyEndLabel()
    {
        var chart = Money(Days((100m, false), (101m, false))) with { Reference = null, ReferenceName = null };

        var svg = Svg(chart);

        svg.Of("path", "reference").ShouldBeEmpty();
        svg.Of("text", "end-value").Select(text => text.Value).ShouldBe(["101.00"]);
        svg.Of("text", "end-name").ShouldBeEmpty();
    }

    [Test]
    public void EndLabels_WriteTheAmountInFull_WithTheirNames_AndAreMovedApartWhenTheyWouldOverlap()
    {
        var chart = Money(Days((90m, false), (100.00m, false)), Days((90m, false), (99.99m, false)));

        var svg = Svg(chart);

        var values = svg.Of("text", "end-value");
        values.Select(text => text.Value).ShouldBe(["100.00", "99.99"]);
        svg.Of("text", "end-name").Select(text => text.Value).ShouldBe(["Value", "Start value plus net money in"]);
        var (upper, lower) = (values[0].Number("y"), values[1].Number("y"));
        (lower - upper).ShouldBeGreaterThanOrEqualTo(17);
        // Each moved by half: they stay around the place of the two values, which are less than a point apart.
        var last = svg.Of("circle", "marker-last").Single().Number("cy");
        ((upper + lower) / 2).ShouldBe(last + 2.7, 1);
    }

    [Test]
    public void AReturn_HasItsEndLabelWithASignAndTwoDecimals_AndAnAxisThatIncludesZero()
    {
        var chart = new LineChart(381, 130, Days((0.5m, false), (1.2m, false), (2.4703m, false)), ChartValueKind.Return);

        var svg = Svg(chart);

        svg.Of("text", "end-value").Select(text => text.Value).ShouldBe(["+2.47%"]);
        svg.Of("text", "value-label").Select(label => label.Value).ShouldBe(["0.0%", "+0.5%", "+1.0%", "+1.5%", "+2.0%", "+2.5%"]);
    }

    [Test]
    public void AStretchAcrossDaysThatAreNotInTheSeries_IsDashed_WithNoMarkerOnThem()
    {
        var series = new List<ChartDay> { new(D(1), 0m), new(D(2), 1m), new(D(5), 1.5m), new(D(6), 2m) };
        var chart = new LineChart(381, 130, series, ChartValueKind.Return, GapLegend: "Across days that could not be used");

        var svg = Svg(chart);

        svg.Of("line", "stretch").Select(line => line.Text("stroke-dasharray")).ShouldBe([null, "3 2", null]);
        svg.Of("circle", "marker-hollow").ShouldBeEmpty();
        Legend(svg).ShouldBe(["Across days that could not be used"]);
    }

    [Test]
    public void TheLegend_IsDrawnOnlyWhenItHasSomethingToSay()
    {
        Svg(Money(Days((100m, false), (101m, false)))).Of("g", "legend").ShouldBeEmpty();

        var svg = Svg(Money(Days((100m, false), (60m, true), (101m, false))));
        Legend(svg).ShouldBe(["Incomplete day"]);
        svg.Of("text", "time-label").ShouldNotBeEmpty();
        var legend = svg.Of("g", "legend").Single();
        legend.Descendants(ChartSvg.Ns + "circle").Single().Text("fill").ShouldBe("#FFFFFF");
        legend.Descendants(ChartSvg.Ns + "line").Single().Text("stroke-dasharray").ShouldBe("3 2");
        // One line under the time axis, 4 points below its labels.
        var timeLabel = svg.Of("text", "time-label").Max(label => label.Number("y"));
        legend.Descendants(ChartSvg.Ns + "text").Single().Number("y").ShouldBeGreaterThan(timeLabel + 4);
        legend.Descendants(ChartSvg.Ns + "text").Single().Number("y").ShouldBeLessThanOrEqualTo(150);
    }

    [Test]
    public void OneDayOnly_DrawsTheMarkerOfThatDay_AndNoLine()
    {
        var svg = Svg(Money(Days((100m, false))));

        svg.Of("line", "stretch").ShouldBeEmpty();
        var marker = svg.Of("circle", "marker-last").ShouldHaveSingleItem();
        svg.Of("line", "axis").ShouldNotBeEmpty();
        var grid = svg.Of("line", "grid").Concat(svg.Of("line", "axis")).First();
        marker.Number("cx").ShouldBe((grid.Number("x1") + grid.Number("x2")) / 2, 0.01);
        svg.Of("text", "time-label").Select(label => label.Value).ShouldBe(["1 Jul 2026"]);
    }

    [Test]
    public void TheMeasures_AreThoseOfR31()
    {
        var chart = ValueChart();
        var svg = Svg(chart);

        // Value axis: as wide as "58K", reckoned at 0.6 of 7.5 a character, plus 4.
        var grid = svg.Of("line", "grid").Concat(svg.Of("line", "axis")).ToList();
        grid.ShouldNotBeEmpty();
        grid.ShouldAllBe(line => line.Number("x1") == 17.5);
        // Room at the right: 6, the widest end label reckoned, and 2.
        grid.ShouldAllBe(line => line.Number("x2") == 782 - (6 + "Start value plus net money in".Length * 4.5 + 2));
        // 5 points above the highest grid line.
        grid.Min(line => line.Number("y1")).ShouldBe(5);
        svg.Of("line", "grid").ShouldAllBe(line => line.Text("stroke") == "#E3E6EA" && line.Text("stroke-width") == "0.5");
        svg.Of("line", "axis").ShouldAllBe(line => line.Text("stroke") == "#A9B1BC" && line.Text("stroke-width") == "0.5");
        // The tick marks of the time axis: 2.5 points under the axis line.
        var lowest = svg.Of("line", "axis").Single().Number("y1");
        svg.Of("line", "tick").ShouldAllBe(tick => tick.Number("y1") == lowest && tick.Number("y2") == lowest + 2.5);
    }

    [Test]
    public void TheValueChartOfTheExample_HasTheLabelsOfTheSpec()
    {
        var svg = Svg(ValueChart());

        svg.Of("text", "value-label").Select(label => label.Value).ShouldBe(["58K", "60K", "62K", "64K", "66K"]);
        svg.Of("text", "time-label").Select(label => label.Value).ShouldBe(["22 Jun 2026", "29 Jun"]);
        svg.Of("text", "end-value").Select(text => text.Value).ShouldBe(["59,961.58", "58,460.00"]);
        svg.Of("text", "end-name").Select(text => text.Value).ShouldBe(["Value", "Start value plus net money in"]);
        Legend(svg).ShouldBe(["Incomplete day"]);

        // 29 and 30 June: hollow markers on the lowest grid line, their totals being below the axis.
        var lowest = svg.Of("line", "axis").Single().Number("y1");
        svg.Of("circle", "marker-hollow").Select(marker => marker.Number("cy")).ShouldBe([lowest, lowest], tolerance: 0.01);
        svg.Of("line", "stretch").Count(line => line.Text("stroke-dasharray") != null).ShouldBe(3);
        svg.Of("path", "reference").ShouldHaveSingleItem().Text("d")!.Count(c => c == 'V').ShouldBe(2);
    }

    [Test]
    public void TheReturnChartOfTheExample_HasTheLabelsOfTheSpec()
    {
        var svg = Svg(ReturnChart());

        (svg.Text("width"), svg.Text("height")).ShouldBe(("381", "130"));
        svg.Of("text", "value-label").Select(label => label.Value).ShouldBe(["-1%", "0%", "+1%", "+2%", "+3%"]);
        svg.Of("text", "end-value").Select(text => text.Value).ShouldBe(["+2.47%"]);
        svg.Of("text", "end-name").ShouldBeEmpty();
        var stretches = svg.Of("line", "stretch");
        stretches.Count.ShouldBe(18);
        stretches.Count(line => line.Text("stroke-dasharray") != null).ShouldBe(1);
        svg.Of("circle", "marker-hollow").ShouldBeEmpty();
        Legend(svg).ShouldBe(["Across days that could not be used"]);
        // The lowest tick and 0 have the axis line.
        svg.Of("line", "axis").Count.ShouldBe(2);
    }

    private static List<string> Legend(XElement svg) =>
        svg.Of("g", "legend").SelectMany(legend => legend.Descendants(ChartSvg.Ns + "text")).Select(text => text.Value).ToList();

    /// <summary>The x of each day, 1-based, from the plot's edges.</summary>
    private static double[] Places(XElement svg, LineChart chart)
    {
        svg.Of("line", "axis").ShouldNotBeEmpty();
        var grid = svg.Of("line", "grid").Concat(svg.Of("line", "axis")).First();
        var (left, right) = (grid.Number("x1"), grid.Number("x2"));
        var count = chart.Series.Count;
        return Enumerable.Range(0, count + 1).Select(day => day == 0 ? 0 : left + (day - 1) * (right - left) / (count - 1)).ToArray();
    }
}
