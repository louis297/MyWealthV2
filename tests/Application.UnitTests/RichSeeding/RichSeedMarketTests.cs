using MyWealthV2.Infrastructure.Data.RichSeeding;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.RichSeeding;

// rich-demo-seed R22: a random walk from the generator that stays within 40 % of the opening value.
public class RichSeedMarketTests
{
    private static readonly DateOnly Anchor = RichSeedMarket.AnchorDay;

    [Test]
    public void Factor_IsOneOnTheAnchorDay()
    {
        RichSeedMarket.Factor(2026, "VTI", Anchor).ShouldBe(1m);
    }

    [Test]
    public void Factor_StaysWithinFortyPercent_OverThreeYearsEachWay()
    {
        foreach (var key in new[] { "VTI", "7203", "NZD|USD" })
        {
            for (var day = Anchor.AddDays(-3 * 365); day <= Anchor.AddDays(3 * 365); day = day.AddDays(1))
            {
                var factor = RichSeedMarket.Factor(2026, key, day);
                factor.ShouldBeGreaterThanOrEqualTo(0.6m);
                factor.ShouldBeLessThanOrEqualTo(1.4m);
            }
        }
    }

    [Test]
    public void Factor_DependsOnlyOnSeedKeyAndDay()
    {
        var day = Anchor.AddDays(200);

        RichSeedMarket.Factor(2026, "VTI", day).ShouldBe(RichSeedMarket.Factor(2026, "VTI", day));
        RichSeedMarket.Factor(2026, "AAPL", day).ShouldNotBe(RichSeedMarket.Factor(2026, "VTI", day));
        RichSeedMarket.Factor(7, "VTI", day).ShouldNotBe(RichSeedMarket.Factor(2026, "VTI", day));
    }

    [Test]
    public void Factor_Moves_AndNextDaysAreClose()
    {
        var factors = Enumerable.Range(1, 120)
            .Select(offset => RichSeedMarket.Factor(2026, "VTI", Anchor.AddDays(offset)))
            .ToList();

        factors.Distinct().Count().ShouldBeGreaterThan(100);
        factors.Zip(factors.Skip(1)).ShouldAllBe(pair => Math.Abs(pair.First - pair.Second) <= 0.05m);
    }
}

// market-data-on-demand R2–R4: a seed-fed series is continued from its latest row through the run day by the walk's
// ratio; a series whose latest row has another source, and one with no row, get nothing.
public class RichSeedTopUpPlanTests
{
    private const int Seed = 2026;

    // A Friday ten days before the run day, a Monday.
    private static readonly DateOnly Last = new(2026, 11, 27);
    private static readonly DateOnly RunDay = new(2026, 12, 7);

    [Test]
    public void ASeedFedPriceSeries_IsContinuedThroughTheRunDay_OnWeekdaysOnly()
    {
        var rows = RichSeedMarket.PlanTopUp(Seed, "VTI", new LatestRow(Last, 250m, RichSeedMarket.Source), RunDay, weekdaysOnly: true, decimals: 2);

        rows.Keys.Order().ShouldBe([
            new DateOnly(2026, 11, 30), new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 3),
            new DateOnly(2026, 12, 4), new DateOnly(2026, 12, 7)
        ]);
    }

    [Test]
    public void EveryNewRow_IsTheLatestValueTimesTheWalksRatio()
    {
        var rows = RichSeedMarket.PlanTopUp(Seed, "VTI", new LatestRow(Last, 250m, RichSeedMarket.Source), RunDay, weekdaysOnly: true, decimals: 2);

        rows.ShouldContainKey(new DateOnly(2026, 11, 30));
        var last = RichSeedMarket.Factor(Seed, "VTI", Last);
        foreach (var (day, value) in rows)
        {
            value.ShouldBe(decimal.Round(250m * RichSeedMarket.Factor(Seed, "VTI", day) / last, 2, MidpointRounding.AwayFromZero), day.ToString());
        }

        // The first new row is one weekend of the walk away from the latest one.
        Math.Abs(rows[new DateOnly(2026, 11, 30)] / 250m - 1m).ShouldBeLessThan(0.15m);
    }

    [Test]
    public void ASeedFedRateSeries_IsContinuedEveryDay_WithEightDecimals()
    {
        var rows = RichSeedMarket.PlanTopUp(Seed, "USD|NZD", new LatestRow(Last, 1.71234567m, RichSeedMarket.Source), RunDay, weekdaysOnly: false, decimals: 8);

        rows.Keys.Order().ShouldBe(Enumerable.Range(1, 10).Select(offset => Last.AddDays(offset)));
        var day = Last.AddDays(1);
        rows[day].ShouldBe(decimal.Round(
            1.71234567m * RichSeedMarket.Factor(Seed, "USD|NZD", day) / RichSeedMarket.Factor(Seed, "USD|NZD", Last), 8,
            MidpointRounding.AwayFromZero));
    }

    [TestCase("EODHD")]
    [TestCase("Frankfurter")]
    [TestCase("Simulator")]
    public void ASeriesWhoseLatestRowHasAnotherSource_GetsNothing(string source)
    {
        RichSeedMarket.PlanTopUp(Seed, "VTI", new LatestRow(Last, 250m, source), RunDay, weekdaysOnly: true, decimals: 2)
            .ShouldBeEmpty();
    }

    [Test]
    public void ASeriesWithNoRow_GetsNothing()
    {
        RichSeedMarket.PlanTopUp(Seed, "VTI", null, RunDay, weekdaysOnly: true, decimals: 2).ShouldBeEmpty();
    }

    [Test]
    public void ALatestRowOnTheRunDay_GetsNothing()
    {
        RichSeedMarket.PlanTopUp(Seed, "USD|NZD", new LatestRow(RunDay, 1.7m, RichSeedMarket.Source), RunDay, weekdaysOnly: false, decimals: 8)
            .ShouldBeEmpty();
    }

    [Test]
    public void ALatestPriceOnTheFridayBeforeAWeekendRunDay_GetsNothing()
    {
        RichSeedMarket.PlanTopUp(Seed, "VTI", new LatestRow(new DateOnly(2026, 12, 4), 250m, RichSeedMarket.Source), new DateOnly(2026, 12, 6),
                weekdaysOnly: true, decimals: 2)
            .ShouldBeEmpty();
    }

    // R3: the top-up continues the walk of the full run without a step, up to rounding.
    [Test]
    public void ATopUp_ContinuesTheFullRunsWalk()
    {
        var fullRun = RichSeedMarket.PlanSeries(Seed, "VTI", new SeedWindow(Last), new Dictionary<DateOnly, decimal>(), 250m, weekdaysOnly: true, decimals: 2);
        var latest = fullRun.Rows[Last];
        var later = RichSeedMarket.PlanSeries(Seed, "VTI", new SeedWindow(RunDay), new Dictionary<DateOnly, decimal>(), 250m, weekdaysOnly: true, decimals: 2);

        var rows = RichSeedMarket.PlanTopUp(Seed, "VTI", new LatestRow(Last, latest, RichSeedMarket.Source), RunDay, weekdaysOnly: true, decimals: 2);

        rows.Count.ShouldBe(6);
        foreach (var (day, value) in rows)
        {
            Math.Abs(value - later.Rows[day]).ShouldBeLessThanOrEqualTo(0.02m, day.ToString());
        }
    }
}

// rich-seed-outside-development R11–R14: which series are live, the backward walk of a live series ending on its first
// row, the full walk of the others, and the opening value of a catalog instrument with no stored row.
public class RichSeedSeriesPlanTests
{
    private const int Seed = 2026;
    private static readonly SeedWindow Window = new(new DateOnly(2026, 12, 4));

    [Test]
    public void ARowOnTheSeventhDayBeforeTheRunDay_MakesTheSeriesLive()
    {
        var plan = Plan(Stored((Window.RunDay.AddDays(-7), 250m)), opening: null);

        plan.Live.ShouldBeTrue();
    }

    [Test]
    public void ARowOnlyOnTheEighthDayBeforeTheRunDay_IsNotLive_AndWithoutAnOpeningGetsNoRow()
    {
        var plan = Plan(Stored((Window.RunDay.AddDays(-8), 250m)), opening: null);

        plan.Live.ShouldBeFalse();
        plan.Rows.ShouldBeEmpty();
    }

    [Test]
    public void ALiveSeries_IsContinuedBackwardsOnly_AndMeetsItsFirstRowWithoutAStep()
    {
        var first = new DateOnly(2026, 1, 2);
        var stored = Stored((first, 120m), (new DateOnly(2026, 1, 5), 121m), (Window.To, 150m));

        var plan = Plan(stored, opening: 100m);

        plan.Live.ShouldBeTrue();
        plan.Rows.Keys.ShouldAllBe(day => day < first);
        var factors = RichSeedMarket.Series(Seed, "AAPL", Window.From, first);
        var weekdays = Days(Window.From, first.AddDays(-1)).Where(IsWeekday).ToList();
        plan.Rows.Keys.Order().ShouldBe(weekdays);
        foreach (var day in weekdays)
        {
            plan.Rows[day].ShouldBe(decimal.Round(120m * factors[day] / factors[first], 2, MidpointRounding.AwayFromZero), day.ToString());
        }

        // The day before the first row is one step of the walk away from it.
        var lastWritten = weekdays.Max();
        Math.Abs(plan.Rows[lastWritten] / 120m - 1m).ShouldBeLessThan(0.1m);
    }

    [Test]
    public void ALiveSeries_GetsNoRowAfterItsFirst_SoAHolidayGapStaysWithoutOne()
    {
        var first = new DateOnly(2026, 1, 2);
        // 2026-01-19 (a Monday, Martin Luther King Jr. Day) has no row.
        var stored = Stored((first, 120m), (new DateOnly(2026, 1, 16), 121m), (new DateOnly(2026, 1, 20), 122m), (Window.To, 150m));

        var plan = Plan(stored, opening: 100m);

        plan.Rows.ShouldNotContainKey(new DateOnly(2026, 1, 19));
        plan.Rows.Keys.ShouldAllBe(day => day < first);
    }

    [Test]
    public void ASeriesThatIsNotLive_IsWrittenAsBefore_EveryMissingWeekdayAtTheOpeningTimesTheWalk()
    {
        var kept = new DateOnly(2026, 2, 4);
        var plan = Plan(Stored((kept, 99m)), opening: 100m);

        plan.Live.ShouldBeFalse();
        var factors = RichSeedMarket.Series(Seed, "AAPL", Window.From, Window.RunDay);
        var weekdays = Days(Window.From, Window.RunDay).Where(IsWeekday).Where(day => day != kept).ToList();
        plan.Rows.Keys.Order().ShouldBe(weekdays);
        foreach (var day in weekdays)
        {
            plan.Rows[day].ShouldBe(decimal.Round(100m * factors[day], 2, MidpointRounding.AwayFromZero));
        }
    }

    [Test]
    public void ARateSeries_IsWrittenForEveryDay_ThroughTheRunDay()
    {
        var plan = RichSeedMarket.PlanSeries(Seed, "USD|NZD", Window, Stored(), 1.5m, weekdaysOnly: false, decimals: 8);

        plan.Rows.Keys.Order().ShouldBe(Days(Window.From, Window.RunDay));
        plan.Rows.Values.ShouldAllBe(rate => rate >= 0.9m && rate <= 2.1m);
    }

    // market-data-on-demand R8: a series written in full ends on the last weekday on or before the run day.
    [TestCase("2026-12-07", "2026-12-07")] // Monday
    [TestCase("2026-12-04", "2026-12-04")] // Friday
    [TestCase("2026-12-05", "2026-12-04")] // Saturday
    [TestCase("2026-12-06", "2026-12-04")] // Sunday
    public void APriceSeriesWrittenInFull_EndsOnTheLastWeekdayOnOrBeforeTheRunDay(string runDay, string last)
    {
        var window = new SeedWindow(DateOnly.Parse(runDay));

        var plan = RichSeedMarket.PlanSeries(Seed, "AAPL", window, Stored(), 100m, weekdaysOnly: true, decimals: 2);

        plan.Rows.Keys.Max().ShouldBe(DateOnly.Parse(last));
        plan.Rows.Keys.Min().ShouldBe(window.From.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday
            ? Days(window.From, window.RunDay).First(IsWeekday)
            : window.From);
    }

    // market-data-on-demand R8: a stored row on the run day is kept, not written again.
    [Test]
    public void AStoredRowOnTheRunDay_IsKept()
    {
        var plan = Plan(Stored((Window.RunDay, 99m)), opening: 100m);

        plan.Rows.ShouldNotContainKey(Window.RunDay);
        plan.Rows.Keys.Max().ShouldBe(Window.RunDay.AddDays(-1));
    }

    [Test]
    public void ACatalogInstrumentWithoutAStoredOpeningRow_OpensAtTheCatalogsOpeningPrice()
    {
        RichSeedMarket.OpeningPrice("AAPL", null).ShouldBe(180.00m);
        RichSeedMarket.OpeningPrice("AAPL", 175.25m).ShouldBe(175.25m);
        RichSeedMarket.OpeningPrice("ACME.SIM", 100m).ShouldBe(100m);
        RichSeedMarket.OpeningPrice("ACME.SIM", null).ShouldBeNull();
    }

    private static SeriesPlan Plan(IReadOnlyDictionary<DateOnly, decimal> stored, decimal? opening) =>
        RichSeedMarket.PlanSeries(Seed, "AAPL", Window, stored, opening, weekdaysOnly: true, decimals: 2);

    private static Dictionary<DateOnly, decimal> Stored(params (DateOnly Day, decimal Value)[] rows) =>
        rows.ToDictionary(row => row.Day, row => row.Value);

    private static bool IsWeekday(DateOnly day) => day.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday;

    private static List<DateOnly> Days(DateOnly from, DateOnly to)
    {
        var days = new List<DateOnly>();
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            days.Add(day);
        }

        return days;
    }
}
