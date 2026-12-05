using MyWealthV2.Application.Reports.Charts;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.Reports.Charts;

/// <summary>Performance-report R30: every worked case of adviser-portal-chart-look "The value axis" and "The time axis",
/// with a character width of 7 and a gap of 8, as the portal's ticks.test.ts has them.</summary>
public class ReportChartTicksTests
{
    private static AxisPoint[] Span(decimal low, decimal high) => [new(low), new(high)];

    private static string Join(IEnumerable<string> labels) => string.Join(", ", labels);

    private static IEnumerable<TestCaseData> MoneyCases()
    {
        yield return new TestCaseData(Span(462_127.52m, 528_935.85m), 20_000m, "460K, 480K, 500K, 520K, 540K")
            .SetName("Money 462,127.52 to 528,935.85");
        yield return new TestCaseData(
                Span(462_127.52m, 528_935.85m).Append(new AxisPoint(371_902.10m, true)).ToArray(), 20_000m, "460K, 480K, 500K, 520K, 540K")
            .SetName("Money with an incomplete day not counted");
        yield return new TestCaseData(Span(34_750.72m, 56_067.91m), 10_000m, "30K, 40K, 50K, 60K").SetName("Money 34,750.72 to 56,067.91");
        yield return new TestCaseData(Span(1_180_500m, 2_463_000m), 500_000m, "1.0M, 1.5M, 2.0M, 2.5M").SetName("Money 1,180,500 to 2,463,000");
        yield return new TestCaseData(Span(39_300_000m, 40_200_000m), 250_000m, "39.25M, 39.50M, 39.75M, 40.00M, 40.25M")
            .SetName("Money 39,300,000 to 40,200,000");
        yield return new TestCaseData(Span(1_000_000m, 1_090_000m), 25_000m, "1,000K, 1,025K, 1,050K, 1,075K, 1,100K")
            .SetName("Money 1,000,000 to 1,090,000");
        yield return new TestCaseData(Span(812.40m, 1_033.90m), 100m, "800, 900, 1,000, 1,100").SetName("Money 812.40 to 1,033.90");
        yield return new TestCaseData(Span(500_000m, 500_000m), 2_500m, "495.0K, 497.5K, 500.0K, 502.5K, 505.0K")
            .SetName("Money 500,000 every day");
        yield return new TestCaseData(Span(99_800m, 100_300m), 1_000m, "99K, 100K, 101K, 102K").SetName("Money 99,800 to 100,300");
    }

    [TestCaseSource(nameof(MoneyCases))]
    public void AChartOfMoney_HasTheStepAndTheLabelsOfTheChartLook(AxisPoint[] points, decimal step, string labels)
    {
        var axis = ReportChartTicks.ValueAxis(points, includesZero: false);

        axis.Step.ShouldBe(step);
        Join(ReportChartTicks.MoneyLabels(axis)).ShouldBe(labels);
    }

    [Test]
    public void AnIncompleteDay_IsCounted_WhenTheChartHasFewerThanTwoCompleteDays()
    {
        var axis = ReportChartTicks.ValueAxis([new AxisPoint(371_902.10m, true), new AxisPoint(528_935.85m)], includesZero: false);

        Join(ReportChartTicks.MoneyLabels(axis)).ShouldBe("350K, 400K, 450K, 500K, 550K");
    }

    [Test]
    public void EveryValueZero_GivesOneTick()
    {
        var axis = ReportChartTicks.ValueAxis(Span(0m, 0m), includesZero: false);

        axis.Ticks.ShouldBe([0m]);
        ReportChartTicks.MoneyLabels(axis).ShouldBe(["0"]);
    }

    [Test]
    public void ValuesOnBothSidesOfZero_IncludeIt()
    {
        var axis = ReportChartTicks.ValueAxis(Span(-1_200m, 3_400m), includesZero: true);

        axis.Step.ShouldBe(2_000m);
        Join(ReportChartTicks.MoneyLabels(axis)).ShouldBe("-2,000, 0, 2,000, 4,000");
    }

    [TestCase(-3.4, 4.9, 2.5, "-5.0%, -2.5%, 0.0%, +2.5%, +5.0%")]
    [TestCase(0.21, 0.87, 0.25, "0.00%, +0.25%, +0.50%, +0.75%, +1.00%")]
    [TestCase(-0.8, 2.6, 1, "-1%, 0%, +1%, +2%, +3%")]
    public void AReturn_IncludesZero_AndHasTheLabelsOfTheChartLook(decimal low, decimal high, decimal step, string labels)
    {
        var axis = ReportChartTicks.ValueAxis(Span(low, high), includesZero: true);

        axis.Step.ShouldBe(step);
        Join(ReportChartTicks.PercentLabels(axis)).ShouldBe(labels);
    }

    /// <summary>A plot that is the given width from its first day to its last, with 36 px at its left and 12 at its right.</summary>
    private static IReadOnlyList<TimeTick> Labels(string first, string last, double width, double charWidth = 7, double gap = 8)
    {
        var (start, end) = (DateOnly.Parse(first), DateOnly.Parse(last));
        var days = end.DayNumber - start.DayNumber;
        double X(DateOnly date) => days == 0 ? 36 + width / 2 : 36 + (double)(date.DayNumber - start.DayNumber) / days * width;
        return ReportChartTicks.TimeTicks(start, end, X, 36 + width + 12, charWidth, gap);
    }

    [TestCase("2026-09-05", "2026-12-03", 1000, "1 Oct 2026|1 Nov|1 Dec")]
    [TestCase("2025-12-04", "2026-12-03", 1000, "1 Jan 2026|1 Apr|1 Jul|1 Oct")]
    [TestCase("2026-11-04", "2026-12-03", 1000, "9 Nov 2026|16 Nov|23 Nov|30 Nov")]
    [TestCase("2026-10-20", "2026-12-03", 240, "26 Oct 2026|9 Nov|23 Nov")]
    [TestCase("2026-10-15", "2026-11-30", 1000, "15 Oct 2026|30 Nov")]
    [TestCase("2026-12-01", "2026-12-03", 1000, "1 Dec 2026|3 Dec")]
    [TestCase("2026-12-03", "2026-12-03", 1000, "3 Dec 2026")]
    public void TheTimeAxis_HasTheLabelsOfTheChartLook(string first, string last, double width, string expected)
    {
        Labels(first, last, width).Select(tick => tick.Label).ShouldBe(expected.Split('|'));
    }

    [Test]
    public void TheFirstAndTheLastDay_StayInsideThePlot_WhenTheyAreTheTicks()
    {
        Labels("2026-12-01", "2026-12-03", 1000).Select(tick => (tick.Date, tick.Anchor)).ShouldBe(
            [(new DateOnly(2026, 12, 1), TickAnchor.Start), (new DateOnly(2026, 12, 3), TickAnchor.End)]);
    }

    [Test]
    public void ALabel_IsCentredOnItsTick_Otherwise()
    {
        Labels("2026-09-05", "2026-12-03", 1000).Select(tick => (tick.Date, tick.Anchor)).ShouldBe(
        [
            (new DateOnly(2026, 10, 1), TickAnchor.Middle), (new DateOnly(2026, 11, 1), TickAnchor.Middle),
            (new DateOnly(2026, 12, 1), TickAnchor.Middle)
        ]);
    }

    [Test]
    public void TheWidthOfACharacterAndTheGap_AreArguments()
    {
        // Six Mondays 38 apart: with labels reckoned at 3 a character they all fit, where at 7 every second one is dropped.
        Labels("2026-10-20", "2026-12-03", 240, charWidth: 3, gap: 8).Select(tick => tick.Label)
            .ShouldBe(["26 Oct 2026", "2 Nov", "9 Nov", "16 Nov", "23 Nov", "30 Nov"]);
        Labels("2026-10-20", "2026-12-03", 240, charWidth: 3, gap: 30).Select(tick => tick.Label)
            .ShouldBe(["26 Oct 2026", "9 Nov", "23 Nov"]);
    }
}
