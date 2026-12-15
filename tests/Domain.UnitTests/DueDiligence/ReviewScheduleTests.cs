using MyWealthV2.Domain.DueDiligence;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-review R10: the interval of a record and the day of its next review.</summary>
public class ReviewScheduleTests
{
    private static readonly DateOnly Reviewed = new(2027, 2, 3);

    [Test]
    public void NeitherNumber_GivesNoNextReview()
    {
        ReviewSchedule.NextReviewOn(Reviewed, null, null, isEnhanced: false).ShouldBeNull();
        ReviewSchedule.NextReviewOn(Reviewed, null, null, isEnhanced: true).ShouldBeNull();
    }

    [Test]
    public void TheRatingsMonthsAlone_AreTheInterval()
    {
        ReviewSchedule.NextReviewOn(Reviewed, 24, null, isEnhanced: false).ShouldBe(new DateOnly(2029, 2, 3));
        ReviewSchedule.NextReviewOn(Reviewed, 24, null, isEnhanced: true).ShouldBe(new DateOnly(2029, 2, 3));
    }

    [Test]
    public void TheEnhancedMonthsAlone_AreTheInterval_OnlyAtTheEnhancedLevel()
    {
        ReviewSchedule.NextReviewOn(Reviewed, null, 12, isEnhanced: true).ShouldBe(new DateOnly(2028, 2, 3));
        ReviewSchedule.NextReviewOn(Reviewed, null, 12, isEnhanced: false).ShouldBeNull();
        ReviewSchedule.NextReviewOn(Reviewed, 24, 12, isEnhanced: false).ShouldBe(new DateOnly(2029, 2, 3));
    }

    [TestCase(24, 12, 2028, 2, 3)]
    [TestCase(6, 12, 2027, 8, 3)]
    [TestCase(12, 12, 2028, 2, 3)]
    public void WithBoth_TheSmallerIsTheInterval(int rating, int enhanced, int year, int month, int day)
    {
        ReviewSchedule.NextReviewOn(Reviewed, rating, enhanced, isEnhanced: true).ShouldBe(new DateOnly(year, month, day));
    }

    [Test]
    public void ADayTheMonthLacks_BecomesItsLastDay()
    {
        ReviewSchedule.NextReviewOn(new DateOnly(2026, 8, 31), 6, null, isEnhanced: false).ShouldBe(new DateOnly(2027, 2, 28));
        ReviewSchedule.NextReviewOn(new DateOnly(2028, 2, 29), 12, null, isEnhanced: false).ShouldBe(new DateOnly(2029, 2, 28));
        ReviewSchedule.NextReviewOn(new DateOnly(2027, 8, 31), 6, null, isEnhanced: false).ShouldBe(new DateOnly(2028, 2, 29));
    }

    [Test]
    public void ARecord_IsDueOnTheDay_AndAfter_AndNotTheDayBefore()
    {
        var next = new DateOnly(2028, 12, 17);

        ReviewSchedule.IsDue(next, new DateOnly(2028, 12, 16)).ShouldBeFalse();
        ReviewSchedule.IsDue(next, next).ShouldBeTrue();
        ReviewSchedule.IsDue(next, new DateOnly(2028, 12, 18)).ShouldBeTrue();
        ReviewSchedule.IsDue(null, new DateOnly(2099, 1, 1)).ShouldBeFalse();
    }
}
