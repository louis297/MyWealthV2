using MyWealthV2.Domain.AdviceReviews;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.AdviceReviews;

/// <summary>Advice-review R11, R14, R33: when advice was last reviewed and when it is due again.</summary>
public class AdviceReviewScheduleTests
{
    [TestCase("2026-12-29", 12, "2027-12-29")]
    [TestCase("2027-03-11", 1, "2027-04-11")]
    [TestCase("2027-08-31", 6, "2028-02-29")]
    [TestCase("2026-08-31", 6, "2027-02-28")]
    [TestCase("2028-02-29", 12, "2029-02-28")]
    [TestCase("2027-01-15", 120, "2037-01-15")]
    public void TheNextDay_IsTheMonthsLater_AndADayTheMonthLacksIsItsLast(string last, int months, string next)
    {
        AdviceReviewSchedule.NextOn(Day(last), months).ShouldBe(Day(next));
    }

    [Test]
    public void WithNoMonths_ThereIsNoNextDay_AndNothingIsDue()
    {
        AdviceReviewSchedule.NextOn(Day("2026-12-29"), null).ShouldBeNull();
        AdviceReviewSchedule.IsDue(null, Day("2099-01-01")).ShouldBeFalse();
    }

    [TestCase("2027-12-28", false)]
    [TestCase("2027-12-29", true)]
    [TestCase("2027-12-30", true)]
    public void ItIsDue_OnTheDayAndAfter(string today, bool due)
    {
        AdviceReviewSchedule.IsDue(Day("2027-12-29"), Day(today)).ShouldBe(due);
    }

    [TestCase(null, "2026-12-29")]
    [TestCase("2027-03-11", "2027-03-11")]
    [TestCase("2026-12-29", "2026-12-29")]
    [TestCase("2026-11-01", "2026-12-29")]
    public void TheLastReview_IsTheLaterOfTheGivenDayAndTheLatestDecision(string? decidedOn, string lastReviewedOn)
    {
        AdviceReviewSchedule.LastReviewedOn(Day("2026-12-29"), decidedOn is null ? null : Day(decidedOn)).ShouldBe(Day(lastReviewedOn));
    }

    private static DateOnly Day(string day) => DateOnly.ParseExact(day, "yyyy-MM-dd");
}
