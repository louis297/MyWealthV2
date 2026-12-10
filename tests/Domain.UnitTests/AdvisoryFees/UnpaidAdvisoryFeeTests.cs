using MyWealthV2.Domain.AdvisoryFees;
using MyWealthV2.Domain.Valuations;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.AdvisoryFees;

/// <summary>Fee-income-report R8: the unpaid part of an advisory fee charge at the end of a past day.</summary>
public class UnpaidAdvisoryFeeTests
{
    private static DateOnly Day(int month, int day) => new(2026, month, day);

    private static DateTimeOffset At(int month, int day, int hour = 3) =>
        new(Day(month, day).ToDateTime(new TimeOnly(hour, 10)), TimeSpan.Zero);

    private static DateTimeOffset EndOf(int month, int day) => LedgerDay.End(Day(month, day));

    private static AdvisoryFeeCollection Collected(decimal amount, DateTimeOffset at) => new(amount, at);

    [Test]
    public void AChargeBilledAfterTheDay_IsNotUnpaidOnIt()
    {
        UnpaidAdvisoryFee.At(150.00m, At(10, 2), [], 0m, null, EndOf(9, 30)).ShouldBe(0m);
    }

    [Test]
    public void AChargeBilledOnTheDay_WithNoCollection_IsUnpaidInFull()
    {
        UnpaidAdvisoryFee.At(150.00m, At(10, 2), [], 0m, null, EndOf(10, 2)).ShouldBe(150.00m);
    }

    [Test]
    public void ACollectionCountsOnlyWhenBookedOnOrBeforeTheDay()
    {
        AdvisoryFeeCollection[] collections = [Collected(25.00m, At(7, 2)), Collected(15.00m, At(8, 10))];

        UnpaidAdvisoryFee.At(40.00m, At(7, 2), collections, 0m, null, EndOf(8, 9)).ShouldBe(15.00m);
        UnpaidAdvisoryFee.At(40.00m, At(7, 2), collections, 0m, null, EndOf(8, 10)).ShouldBe(0.00m);
    }

    [Test]
    public void ACollectionAtTheLastInstantOfTheDay_CountsOnIt()
    {
        AdvisoryFeeCollection[] collections = [Collected(40.00m, LedgerDay.Last(Day(8, 9)))];

        UnpaidAdvisoryFee.At(40.00m, At(7, 2), collections, 0m, null, EndOf(8, 9)).ShouldBe(0.00m);
        UnpaidAdvisoryFee.At(40.00m, At(7, 2), collections, 0m, null, EndOf(8, 8)).ShouldBe(40.00m);
    }

    [Test]
    public void AWaiverCountsOnlyWhenMadeOnOrBeforeTheDay()
    {
        AdvisoryFeeCollection[] collections = [Collected(105.00m, At(6, 2))];

        UnpaidAdvisoryFee.At(155.00m, At(6, 2), collections, 50.00m, At(7, 15, 9), EndOf(7, 14)).ShouldBe(50.00m);
        UnpaidAdvisoryFee.At(155.00m, At(6, 2), collections, 50.00m, At(7, 15, 9), EndOf(7, 15)).ShouldBe(0.00m);
    }

    [Test]
    public void AnInstantAfterEveryTime_GivesTheUnpaidOfTheCharge()
    {
        AdvisoryFeeCollection[] collections = [Collected(55.00m, At(9, 2))];

        UnpaidAdvisoryFee.At(155.00m, At(9, 2), collections, 0m, null, EndOf(12, 31)).ShouldBe(155.00m - 55.00m - 0m);
        UnpaidAdvisoryFee.At(155.00m, At(6, 2), [Collected(105.00m, At(6, 2))], 50.00m, At(7, 15), EndOf(12, 31))
            .ShouldBe(155.00m - 105.00m - 50.00m);
    }

    /// <summary>§1.1: M1 May, 155.00 billed on 2 June, 105.00 collected that day and 50.00 waived on 15 July.</summary>
    [Test]
    public void M1May_OfTheWorkedExample()
    {
        AdvisoryFeeCollection[] collections = [Collected(105.00m, At(6, 2))];
        decimal On(int month, int day) => UnpaidAdvisoryFee.At(155.00m, At(6, 2), collections, 50.00m, At(7, 15, 9), EndOf(month, day));

        (On(6, 30), On(7, 31), On(9, 30)).ShouldBe((50.00m, 0.00m, 0.00m));
    }

    /// <summary>§1.1: U1 June, 40.00 USD billed on 2 July, 25.00 collected that day and 15.00 on 10 August.</summary>
    [Test]
    public void U1June_OfTheWorkedExample()
    {
        AdvisoryFeeCollection[] collections = [Collected(25.00m, At(7, 2)), Collected(15.00m, At(8, 10))];
        decimal On(int month, int day) => UnpaidAdvisoryFee.At(40.00m, At(7, 2), collections, 0m, null, EndOf(month, day));

        (On(6, 30), On(7, 31), On(9, 30)).ShouldBe((0.00m, 15.00m, 0.00m));
    }
}
