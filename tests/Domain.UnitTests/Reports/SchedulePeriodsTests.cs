using System.Globalization;
using MyWealthV2.Domain.Reports;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Reports;

/// <summary>Report-schedule-period R3, R4 (§1.1, example 1): the days of a schedule period from the run day.</summary>
public class SchedulePeriodsTests
{
    // Example 1, every cell.
    [TestCase("2027-01-03", SchedulePeriod.LastMonth, "2026-12-01", "2026-12-31")]
    [TestCase("2027-01-03", SchedulePeriod.LastQuarter, "2026-10-01", "2026-12-31")]
    [TestCase("2027-01-03", SchedulePeriod.LastHalfYear, "2026-07-01", "2026-12-31")]
    [TestCase("2027-01-03", SchedulePeriod.LastYear, "2026-01-01", "2026-12-31")]
    [TestCase("2027-03-31", SchedulePeriod.LastMonth, "2027-02-01", "2027-02-28")]
    [TestCase("2027-03-31", SchedulePeriod.LastQuarter, "2026-10-01", "2026-12-31")]
    [TestCase("2027-03-31", SchedulePeriod.LastHalfYear, "2026-07-01", "2026-12-31")]
    [TestCase("2027-03-31", SchedulePeriod.LastYear, "2026-01-01", "2026-12-31")]
    [TestCase("2027-04-01", SchedulePeriod.LastMonth, "2027-03-01", "2027-03-31")]
    [TestCase("2027-04-01", SchedulePeriod.LastQuarter, "2027-01-01", "2027-03-31")]
    [TestCase("2027-04-01", SchedulePeriod.LastHalfYear, "2026-07-01", "2026-12-31")]
    [TestCase("2027-04-01", SchedulePeriod.LastYear, "2026-01-01", "2026-12-31")]
    [TestCase("2027-07-03", SchedulePeriod.LastMonth, "2027-06-01", "2027-06-30")]
    [TestCase("2027-07-03", SchedulePeriod.LastQuarter, "2027-04-01", "2027-06-30")]
    [TestCase("2027-07-03", SchedulePeriod.LastHalfYear, "2027-01-01", "2027-06-30")]
    [TestCase("2027-07-03", SchedulePeriod.LastYear, "2026-01-01", "2026-12-31")]
    [TestCase("2028-03-01", SchedulePeriod.LastMonth, "2028-02-01", "2028-02-29")]
    [TestCase("2028-03-01", SchedulePeriod.LastQuarter, "2027-10-01", "2027-12-31")]
    [TestCase("2028-03-01", SchedulePeriod.LastHalfYear, "2027-07-01", "2027-12-31")]
    [TestCase("2028-03-01", SchedulePeriod.LastYear, "2027-01-01", "2027-12-31")]
    public void Resolve_IsTheLatestWholePeriodBeforeTheRunDay_Example1(
        string runDay, SchedulePeriod period, string first, string last) =>
        SchedulePeriods.Resolve(period, Day(runDay)).ShouldBe(new SchedulePeriodDays(Day(first), Day(last)));

    // The first and the last day of a month, a quarter, a half year and a year as run day.
    [TestCase("2026-05-01", SchedulePeriod.LastMonth, "2026-04-01", "2026-04-30")]
    [TestCase("2026-05-31", SchedulePeriod.LastMonth, "2026-04-01", "2026-04-30")]
    [TestCase("2026-10-01", SchedulePeriod.LastQuarter, "2026-07-01", "2026-09-30")]
    [TestCase("2026-12-31", SchedulePeriod.LastQuarter, "2026-07-01", "2026-09-30")]
    [TestCase("2026-07-01", SchedulePeriod.LastHalfYear, "2026-01-01", "2026-06-30")]
    [TestCase("2026-12-31", SchedulePeriod.LastHalfYear, "2026-01-01", "2026-06-30")]
    [TestCase("2026-01-01", SchedulePeriod.LastYear, "2025-01-01", "2025-12-31")]
    [TestCase("2026-12-31", SchedulePeriod.LastYear, "2025-01-01", "2025-12-31")]
    [TestCase("2026-01-01", SchedulePeriod.LastMonth, "2025-12-01", "2025-12-31")]
    [TestCase("2026-01-01", SchedulePeriod.LastQuarter, "2025-10-01", "2025-12-31")]
    [TestCase("2026-01-01", SchedulePeriod.LastHalfYear, "2025-07-01", "2025-12-31")]
    public void Resolve_OnTheFirstOrLastDayOfAPeriod_ReportsThePeriodBefore(
        string runDay, SchedulePeriod period, string first, string last) =>
        SchedulePeriods.Resolve(period, Day(runDay)).ShouldBe(new SchedulePeriodDays(Day(first), Day(last)));

    [Test]
    public void Resolve_LastMonth_EndsOnTheLastDayOfALeapFebruary()
    {
        SchedulePeriods.Resolve(SchedulePeriod.LastMonth, new DateOnly(2028, 3, 15))
            .ShouldBe(new SchedulePeriodDays(new DateOnly(2028, 2, 1), new DateOnly(2028, 2, 29)));
        SchedulePeriods.Resolve(SchedulePeriod.LastMonth, new DateOnly(2027, 3, 15))
            .ShouldBe(new SchedulePeriodDays(new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 28)));
    }

    [Test]
    public void Resolve_NeverReachesTheRunDay()
    {
        var runDay = new DateOnly(2026, 1, 1);
        for (var day = 0; day < 800; day++, runDay = runDay.AddDays(1))
        {
            foreach (var period in Enum.GetValues<SchedulePeriod>())
            {
                var days = SchedulePeriods.Resolve(period, runDay);
                days.Last.ShouldBeLessThan(runDay);
                days.First.ShouldBeLessThanOrEqualTo(days.Last);
                days.First.Day.ShouldBe(1);
                days.Last.AddDays(1).Day.ShouldBe(1);
            }
        }
    }

    [TestCase("LastMonth", SchedulePeriod.LastMonth)]
    [TestCase("LastQuarter", SchedulePeriod.LastQuarter)]
    [TestCase("LastHalfYear", SchedulePeriod.LastHalfYear)]
    [TestCase("LastYear", SchedulePeriod.LastYear)]
    public void TryParse_TakesTheFourNames(string name, SchedulePeriod period) =>
        SchedulePeriods.TryParse(name).ShouldBe(period);

    [TestCase(null)]
    [TestCase("")]
    [TestCase("lastMonth")]
    [TestCase("LASTMONTH")]
    [TestCase("0")]
    [TestCase("1")]
    [TestCase(" LastMonth")]
    [TestCase("LastWeek")]
    public void TryParse_RefusesAnyOtherSpelling(string? name) => SchedulePeriods.TryParse(name).ShouldBeNull();

    private static DateOnly Day(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
