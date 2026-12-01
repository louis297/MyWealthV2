using MyWealthV2.Domain.Ledger;
using MyWealthV2.Domain.Valuations;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Ledger;

/// <summary>Outside-date booking R10, R11: the candidate instant of a record (example 1).</summary>
public class OutsideDateBookingTests
{
    private static readonly DateOnly Created = new(2026, 12, 1);
    private static readonly DateOnly Monday = new(2026, 12, 7);

    private static DateTimeOffset At(int day, int hour) => new(2026, 12, day, hour, 0, 0, TimeSpan.Zero);

    /// <summary>The candidate for an Account of example 1 (K1, no stored-through date) at <paramref name="now"/>.</summary>
    private static DateTimeOffset? CandidateAt(DateOnly outsideDate, DateTimeOffset now)
    {
        var first = OpenDays.First(ValuationRules.LastFinalDay(LedgerDay.Of(now)), null, null, null, null, Created);
        return OutsideDateBooking.Candidate(outsideDate, now, first);
    }

    [Test]
    public void ALineProcessedOnItsValueDate_HasNoCandidate() => CandidateAt(Monday, At(7, 21)).ShouldBeNull();

    [Test]
    public void ALineProcessedTheNextDay_IsBookedAtTheLastInstantOfItsValueDate() =>
        CandidateAt(Monday, At(8, 2)).ShouldBe(DateTimeOffset.Parse("2026-12-07T23:59:59.9999999Z"));

    [Test]
    public void ALineProcessedTwoDaysLater_HasNoCandidate() => CandidateAt(Monday, At(9, 2)).ShouldBeNull();

    [Test]
    public void ALineDatedAfterToday_HasNoCandidate() => CandidateAt(new DateOnly(2026, 12, 9), At(8, 2)).ShouldBeNull();

    [TestCase(6, true)]
    [TestCase(7, true)]
    [TestCase(8, false)]
    [TestCase(9, false)]
    public void ARecord_IsLateWhenItsDateIsBeforeToday(int day, bool late) =>
        OutsideDateBooking.IsLate(new DateOnly(2026, 12, day), At(8, 2)).ShouldBe(late);

    [Test]
    public void ADayThatIsNotOpen_HasNoCandidate() =>
        OutsideDateBooking.Candidate(Monday, At(8, 2), new DateOnly(2026, 12, 8)).ShouldBeNull();
}
