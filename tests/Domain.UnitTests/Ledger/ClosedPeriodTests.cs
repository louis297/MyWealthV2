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

    // Closed-day-market-data example 2: the close date changes C1 to C4 of a Tenant with Custodial accounts only.
    private static readonly (DateOnly? ClosedThroughAfter, DateTimeOffset ChangedAt) C1 = (new DateOnly(2026, 3, 31), At(2026, 4, 10, 2, 0, 0));
    private static readonly (DateOnly? ClosedThroughAfter, DateTimeOffset ChangedAt) C2 = (new DateOnly(2026, 4, 30), At(2026, 5, 11, 2, 0, 0));
    private static readonly (DateOnly? ClosedThroughAfter, DateTimeOffset ChangedAt) C3 = (new DateOnly(2026, 4, 15), At(2026, 5, 20, 3, 0, 0));
    private static readonly (DateOnly? ClosedThroughAfter, DateTimeOffset ChangedAt) C4 = (new DateOnly(2026, 4, 30), At(2026, 5, 21, 2, 0, 0));

    // The sixteen cells of the second table of example 2: the change a day is closed since, after each change (0 = not closed).
    [TestCase(1, 3, 20, 1)]
    [TestCase(2, 3, 20, 1)]
    [TestCase(3, 3, 20, 1)]
    [TestCase(4, 3, 20, 1)]
    [TestCase(1, 4, 10, 0)]
    [TestCase(2, 4, 10, 2)]
    [TestCase(3, 4, 10, 2)]
    [TestCase(4, 4, 10, 2)]
    [TestCase(1, 4, 20, 0)]
    [TestCase(2, 4, 20, 2)]
    [TestCase(3, 4, 20, 0)]
    [TestCase(4, 4, 20, 4)]
    [TestCase(1, 5, 5, 0)]
    [TestCase(2, 5, 5, 0)]
    [TestCase(3, 5, 5, 0)]
    [TestCase(4, 5, 5, 0)]
    public void ClosedSince_Example2_TheChangeEachDayIsClosedSince(int after, int month, int day, int expected)
    {
        var all = new[] { C1, C2, C3, C4 };

        var since = ClosedPeriod.ClosedSince(all[..after], new DateOnly(2026, month, day));

        since.ShouldBe(expected == 0 ? null : all[expected - 1].ChangedAt);
    }

    [Test]
    public void ClosedSince_WithNoChange_NoDayHasAnInstant()
    {
        ClosedPeriod.ClosedSince([], new DateOnly(2026, 3, 20)).ShouldBeNull();
        ClosedPeriod.ClosedSince([], DateOnly.MinValue).ShouldBeNull();
    }

    [Test]
    public void ClosedSince_ADayAfterTheCloseDate_HasNone()
    {
        ClosedPeriod.ClosedSince([C1], new DateOnly(2026, 3, 31)).ShouldBe(C1.ChangedAt);
        ClosedPeriod.ClosedSince([C1], new DateOnly(2026, 4, 1)).ShouldBeNull();
    }

    [Test]
    public void ClosedSince_AReopeningToTheDayItself_KeepsTheInstant()
    {
        (DateOnly? ClosedThroughAfter, DateTimeOffset ChangedAt) reopen = (new DateOnly(2026, 4, 10), At(2026, 5, 20, 3, 0, 0));

        ClosedPeriod.ClosedSince([C1, C2, reopen], new DateOnly(2026, 4, 10)).ShouldBe(C2.ChangedAt);
    }

    [Test]
    public void ClosedSince_AReopeningToNone_AndANewClose_GiveTheInstantOfTheNewClose()
    {
        (DateOnly? ClosedThroughAfter, DateTimeOffset ChangedAt) none = (null, At(2026, 5, 20, 3, 0, 0));
        (DateOnly? ClosedThroughAfter, DateTimeOffset ChangedAt) close = (new DateOnly(2026, 3, 31), At(2026, 5, 21, 2, 0, 0));

        ClosedPeriod.ClosedSince([C1, none], new DateOnly(2026, 3, 20)).ShouldBeNull();
        ClosedPeriod.ClosedSince([C1, none, close], new DateOnly(2026, 3, 20)).ShouldBe(close.ChangedAt);
    }

    [Test]
    public void ClosedSince_OfTwoClosedDays_TheEarlierIsNeverClosedSinceALaterInstant()
    {
        var all = new[] { C1, C2, C3, C4 };
        for (var after = 1; after <= all.Length; after++)
        {
            var changes = all[..after];
            DateTimeOffset? previous = null;
            for (var day = new DateOnly(2026, 3, 1); day <= new DateOnly(2026, 5, 10); day = day.AddDays(1))
            {
                if (ClosedPeriod.ClosedSince(changes, day) is not { } since)
                {
                    continue;
                }

                if (previous is { } earlier)
                {
                    earlier.ShouldBeLessThanOrEqualTo(since, $"after C{after}, {day}");
                }

                previous = since;
            }
        }
    }

    private static DateTimeOffset At(int year, int month, int day, int hour, int minute, int second) =>
        new(year, month, day, hour, minute, second, TimeSpan.Zero);
}
