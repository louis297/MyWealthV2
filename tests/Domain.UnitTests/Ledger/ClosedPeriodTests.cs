using MyWealthV2.Domain.Ledger;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Ledger;

/// <summary>Period-close R5, R6: the closed period ends at 00:00 UTC of the day after the close date (example 2).</summary>
public class ClosedPeriodTests
{
    private static readonly DateOnly March30 = new(2026, 3, 30);
    private static readonly DateOnly March31 = new(2026, 3, 31);

    [Test]
    public void TheLastSecondOfTheCloseDate_IsClosed_AndMidnightAfterIt_IsOpen()
    {
        ClosedPeriod.Contains(March31, At(2026, 3, 31, 23, 59, 59)).ShouldBeTrue();
        ClosedPeriod.Contains(March31, At(2026, 4, 1, 0, 0, 0)).ShouldBeFalse();
    }

    [Test]
    public void AnInstantWithAnOffset_IsJudgedInUtc()
    {
        // 1 April 12:30 in New Zealand (+13:00) is 31 March 23:30 UTC.
        ClosedPeriod.Contains(March31, new DateTimeOffset(2026, 4, 1, 12, 30, 0, TimeSpan.FromHours(13))).ShouldBeTrue();
    }

    [Test]
    public void NoCloseDate_ContainsNothing()
    {
        ClosedPeriod.Contains(null, DateTimeOffset.MinValue).ShouldBeFalse();
        ClosedPeriod.Contains(null, At(2026, 3, 31, 0, 0, 0)).ShouldBeFalse();
    }

    // Example 2: the five instants, for the close dates 30 March and 31 March.
    [TestCase(2026, 3, 30, 22, 0, true, true)]
    [TestCase(2026, 3, 31, 10, 59, false, true)]
    [TestCase(2026, 3, 31, 11, 0, false, true)]
    [TestCase(2026, 3, 31, 23, 59, false, true)]
    [TestCase(2026, 4, 1, 0, 0, false, false)]
    public void Example2_EachInstant_ForTheTwoCloseDates(
        int year, int month, int day, int hour, int minute, bool closedThrough30March, bool closedThrough31March)
    {
        var instant = At(year, month, day, hour, minute, 0);

        (ClosedPeriod.Contains(March30, instant), ClosedPeriod.Contains(March31, instant))
            .ShouldBe((closedThrough30March, closedThrough31March));
    }

    [Test]
    public void OpensAt_IsMidnightUtcOfTheDayAfter()
    {
        ClosedPeriod.OpensAt(March31).ShouldBe(At(2026, 4, 1, 0, 0, 0));
        ClosedPeriod.OpensAt(March31).Offset.ShouldBe(TimeSpan.Zero);
        ClosedPeriod.OpensAt(new DateOnly(2026, 12, 31)).ShouldBe(At(2027, 1, 1, 0, 0, 0));
    }

    // Closed-tax-year R3, example 1: the fifteen cells of five close dates and three tax years.
    [TestCase(2025, 3, 31, true, false, false)]
    [TestCase(2026, 3, 30, true, false, false)]
    [TestCase(2026, 3, 31, true, true, false)]
    [TestCase(2026, 12, 31, true, true, false)]
    public void CoversTaxYear_Example1(int year, int month, int day, bool covers2025, bool covers2026, bool covers2027)
    {
        var closedThrough = new DateOnly(year, month, day);

        (ClosedPeriod.CoversTaxYear(closedThrough, 2025),
                ClosedPeriod.CoversTaxYear(closedThrough, 2026),
                ClosedPeriod.CoversTaxYear(closedThrough, 2027))
            .ShouldBe((covers2025, covers2026, covers2027));
    }

    [TestCase(2009)]
    [TestCase(2025)]
    [TestCase(2026)]
    [TestCase(2027)]
    public void CoversTaxYear_NoCloseDate_CoversNoTaxYear(int taxYear)
    {
        ClosedPeriod.CoversTaxYear(null, taxYear).ShouldBeFalse();
    }

    [Test]
    public void CoversTaxYear_TheThirtyFirstOfMarch_CoversItsTaxYearAndEveryEarlierOne_AndNotTheNext()
    {
        for (var taxYear = 2009; taxYear <= 2026; taxYear++)
        {
            ClosedPeriod.CoversTaxYear(March31, taxYear).ShouldBeTrue($"tax year {taxYear}");
        }

        ClosedPeriod.CoversTaxYear(March31, 2027).ShouldBeFalse();
        ClosedPeriod.CoversTaxYear(March30, 2026).ShouldBeFalse();
        ClosedPeriod.CoversTaxYear(March30, 2025).ShouldBeTrue();
    }

    private static DateTimeOffset At(int year, int month, int day, int hour, int minute, int second) =>
        new(year, month, day, hour, minute, second, TimeSpan.Zero);
}
