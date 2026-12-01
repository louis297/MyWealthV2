using MyWealthV2.Domain.Ledger;
using MyWealthV2.Domain.Valuations;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Ledger;

/// <summary>Outside-date booking R6, R7: the first open day of a Custodial account, with the clock on Tue 8 Dec.</summary>
public class OpenDaysTests
{
    private static readonly DateOnly Today = new(2026, 12, 8);
    private static readonly DateOnly Created = new(2026, 12, 1);

    private static DateOnly First(
        DateOnly? valuedThrough = null,
        DateOnly? interestAccruedThrough = null,
        DateOnly? closureCompletedOn = null,
        DateOnly? createdOn = null,
        DateOnly? advisoryFeeAccruedThrough = null) =>
        OpenDays.First(
            ValuationRules.LastFinalDay(Today), valuedThrough, interestAccruedThrough, advisoryFeeAccruedThrough, closureCompletedOn,
            createdOn ?? Created);

    private static DateOnly Dec(int day) => new(2026, 12, day);

    [Test]
    public void AnAccountWithNoDates_OpensYesterday() => First().ShouldBe(Dec(7));

    [Test]
    public void AValuationThroughTheFifth_OpensYesterday() => First(valuedThrough: Dec(5)).ShouldBe(Dec(7));

    [Test]
    public void InterestAccruedThroughTheLastFinalDay_OpensYesterday() =>
        First(interestAccruedThrough: Dec(6)).ShouldBe(Dec(7));

    [Test]
    public void InterestAccruedThroughYesterday_OpensToday() => First(interestAccruedThrough: Dec(7)).ShouldBe(Dec(8));

    [Test]
    public void InterestAccruedThroughToday_LeavesNoDayOpen()
    {
        var first = First(interestAccruedThrough: Dec(8));

        first.ShouldBe(Dec(9));
        OpenDays.Contains(first, Today, Dec(7)).ShouldBeFalse();
        OpenDays.Contains(first, Today, Dec(8)).ShouldBeFalse();
    }

    [Test]
    public void AnAccountCreatedToday_OpensToday() => First(createdOn: Dec(8)).ShouldBe(Dec(8));

    [Test]
    public void AClosureCompletedYesterday_OpensToday() => First(closureCompletedOn: Dec(7)).ShouldBe(Dec(8));

    [Test]
    public void TheLatestDateCounts() =>
        First(valuedThrough: Dec(6), interestAccruedThrough: Dec(7), closureCompletedOn: Dec(5)).ShouldBe(Dec(8));

    /// <summary>Advisory-fee-accrual R24: the advisory fee accrued-through date counts like the other dates.</summary>
    [Test]
    public void AnAdvisoryFeeAccruedThroughYesterday_OpensToday() => First(advisoryFeeAccruedThrough: Dec(7)).ShouldBe(Dec(8));

    [Test]
    public void AnAdvisoryFeeAccruedThroughTheLatest_Counts() =>
        First(valuedThrough: Dec(6), interestAccruedThrough: Dec(6), advisoryFeeAccruedThrough: Dec(8)).ShouldBe(Dec(9));

    [TestCase(6, false)]
    [TestCase(7, true)]
    [TestCase(8, true)]
    [TestCase(9, false)]
    public void TheOpenDays_AreFromTheFirstThroughToday(int day, bool open) =>
        OpenDays.Contains(Dec(7), Today, Dec(day)).ShouldBe(open);
}
