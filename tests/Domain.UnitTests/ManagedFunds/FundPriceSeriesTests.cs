using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundUpdateFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund-update R3, R9: the price of a day.</summary>
public class FundPriceSeriesTests
{
    private static readonly DateOnly Friday = new(2028, 3, 24);
    private static readonly DateOnly Monday = Friday.AddDays(3);
    private static readonly DateOnly Wednesday = Friday.AddDays(5);

    /// <summary>The Tuesday was passed over: it has no published price.</summary>
    private static readonly FundPriceSeries Week = Series((Wednesday, 1.03m), (Friday, 1.01m), (Monday, 1.02m));

    [TestCase(0, 0, 1.01)]
    [TestCase(1, 0, 1.01, Description = "A Saturday reads the Friday")]
    [TestCase(2, 0, 1.01, Description = "A Sunday reads the Friday")]
    [TestCase(3, 3, 1.02)]
    [TestCase(4, 3, 1.02, Description = "A day that was passed over reads the day before")]
    [TestCase(5, 5, 1.03)]
    [TestCase(400, 5, 1.03, Description = "A day after the last price reads the last price")]
    public void TheDay_ReadsTheLastPriceOnOrBeforeIt(int day, int ofDay, decimal price) =>
        Week.PriceOf(Friday.AddDays(day)).ShouldBe(new FundPriceOfDay(Friday.AddDays(ofDay), price));

    [Test]
    public void TheFirstPriceDay_IsTheEarliest() => Week.FirstPriceDay.ShouldBe(Friday);

    [Test]
    public void ADayBeforeTheFirstPriceDay_HasNoPrice() =>
        Should.Throw<DomainException>(() => Week.PriceOf(Friday.AddDays(-1))).Message.ShouldBe("A managed fund has no unit price before its first price day.");

    [Test]
    public void AFundWithNoPrice_HasNoFirstPriceDay()
    {
        var none = Series();

        none.FirstPriceDay.ShouldBeNull();
        Should.Throw<DomainException>(() => none.PriceOf(Friday));
    }
}
