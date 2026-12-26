using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund dealing R5, R10, R15, R16 and R18 (docs/features/fund-dealing.md): the pricing day of an entry, the units of
/// an application, the units and the money of a redemption, and the reserved units. The figures are those of its §1.1.</summary>
public class DealingRulesTests
{
    private static readonly DateOnly Monday = new(2027, 2, 15);
    private static readonly DateOnly Friday = new(2027, 2, 19);

    private static ManagedFund Fund() => ManagedFund.Open(
        7, "North Balanced Fund", Currency.Create("NZD", "New Zealand Dollar", 2), new DateOnly(2027, 2, 1), null, null, new DateOnly(2027, 1, 20));

    private static UnitPricingTerms Terms(TimeOnly? cutOff = null, params DayOfWeek[] days) =>
        new(days.Length == 0 ? PricingWeekdays.MondayToFriday : PricingWeekdays.Of(days), 4, 4, 5m)
        {
            CutOffTime = cutOff ?? new TimeOnly(2, 0)
        };

    private static DateTimeOffset At(DateOnly day, int hour, int minute, int second = 0) =>
        new(day.ToDateTime(new TimeOnly(hour, minute, second)), TimeSpan.Zero);

    [Test]
    public void ACutOff_IsTheDayAtTheCutOffTime_InUtc()
    {
        var cutOff = DealingRules.CutOff(Monday, new TimeOnly(2, 0));

        (cutOff, cutOff.Offset).ShouldBe((At(Monday, 2, 0), TimeSpan.Zero));
    }

    /// <summary>R5: an entry before the cut-off gets the day, and one at the cut-off or later the next pricing day.</summary>
    [TestCase(0, 1, 30, 0, 0)]
    [TestCase(0, 1, 59, 59, 0)]
    [TestCase(0, 2, 0, 0, 1)]
    [TestCase(0, 3, 10, 0, 1)]
    [TestCase(4, 1, 59, 59, 4)]
    [TestCase(4, 2, 0, 0, 7)]
    [TestCase(5, 1, 0, 0, 7)]
    [TestCase(6, 23, 0, 0, 7)]
    public void AnEntry_GetsTheFirstPricingDay_WhoseCutOffIsAfterIt(int day, int hour, int minute, int second, int pricingDay)
    {
        var settings = new[] { UnitPricingSettings.First(Fund(), Terms()) };

        var dealing = DealingRules.PricingDayFor(At(Monday.AddDays(day), hour, minute, second), Monday.AddDays(-7), settings);

        dealing.ShouldBe(new DealingDay(Monday.AddDays(pricingDay), At(Monday.AddDays(pricingDay), 2, 0)));
    }

    /// <summary>R5: an entry on the day itself is never before a cut-off at the start of the day.</summary>
    [Test]
    public void ACutOffAtMidnight_GivesTheNextDay()
    {
        var settings = new[] { UnitPricingSettings.First(Fund(), Terms(new TimeOnly(0, 0))) };

        DealingRules.PricingDayFor(At(Monday, 0, 0), Monday, settings).PricingDay.ShouldBe(Monday.AddDays(1));
        DealingRules.PricingDayFor(At(Monday.AddDays(-1), 23, 59), Monday.AddDays(-7), settings).PricingDay.ShouldBe(Monday);
    }

    /// <summary>R5: each day has the cut-off and the weekdays of its own row.</summary>
    [Test]
    public void ARowThatStartsInBetween_GivesItsDaysTheirCutOff()
    {
        var today = new DateOnly(2027, 1, 20);
        UnitPricingSettings[] settings =
        [
            UnitPricingSettings.First(Fund(), Terms()),
            UnitPricingSettings.From(Fund(), Monday.AddDays(1), Terms(new TimeOnly(6, 30), DayOfWeek.Wednesday), today)
        ];

        DealingRules.PricingDayFor(At(Monday, 1, 0), Monday, settings).ShouldBe(new DealingDay(Monday, At(Monday, 2, 0)));
        DealingRules.PricingDayFor(At(Monday, 2, 0), Monday, settings)
            .ShouldBe(new DealingDay(Monday.AddDays(2), At(Monday.AddDays(2), 6, 30)));
        DealingRules.PricingDayFor(At(Monday.AddDays(2), 6, 30), Monday, settings).PricingDay.ShouldBe(Monday.AddDays(9));
    }

    /// <summary>R5 with fund-units R12: a day before the fund's first day to price is no pricing day.</summary>
    [Test]
    public void AnEntryBeforeTheFundStarts_GetsItsFirstPricingDay()
    {
        var settings = new[] { UnitPricingSettings.First(Fund(), Terms()) };

        DealingRules.PricingDayFor(At(Monday, 1, 0), Friday.AddDays(1), settings).PricingDay.ShouldBe(Monday.AddDays(7));
        DealingRules.PricingDayFor(At(Monday, 1, 0), Friday, settings).PricingDay.ShouldBe(Friday);
    }

    /// <summary>R18: an instruction of a day with no price moves to the next pricing day.</summary>
    [Test]
    public void TheNextPricingDay_SkipsTheDaysThatAreNone()
    {
        var settings = new[] { UnitPricingSettings.First(Fund(), Terms()) };

        DealingRules.NextPricingDay(Monday, settings).ShouldBe(Monday.AddDays(1));
        DealingRules.NextPricingDay(Friday, settings).ShouldBe(Monday.AddDays(7));
    }

    [TestCase(10_000.00, 1.0816, 4, 9_245.5621)]
    [TestCase(5_000.00, 1.0850, 4, 4_608.2949)]
    [TestCase(5_000.00, 1.0850, 0, 4_608)]
    [TestCase(1_000.00, 1.0000, 4, 1_000)]
    [TestCase(0.01, 200.0000, 4, 0)]
    public void AnApplication_BuysUnits_RoundedDown(decimal amount, decimal price, int decimals, decimal units) =>
        DealingRules.UnitsFor(amount, price, decimals).ShouldBe(units);

    [Test]
    public void ARedemptionByUnits_PaysTheirWorth_RoundedDown() =>
        DealingRules.Redeem(RedemptionForm.Units, 12_345.6789m, 1.0850m, 40_000m, 0m, 4, 2)
            .ShouldBe(new RedemptionDeal(12_345.6789m, 13_395.06m, false));

    /// <summary>R16: it pays the amount and cancels a little more than its worth.</summary>
    [Test]
    public void ARedemptionByAmount_CancelsUnits_RoundedUp() =>
        DealingRules.Redeem(RedemptionForm.Amount, 5_000.00m, 1.0838m, 27_654.3211m, 0m, 4, 2)
            .ShouldBe(new RedemptionDeal(4_613.3974m, 5_000.00m, false));

    [Test]
    public void ARedemptionOfAll_CancelsWhatIsHeld() =>
        DealingRules.Redeem(RedemptionForm.All, null, 1.0838m, 27_654.3211m, 0m, 4, 2)
            .ShouldBe(new RedemptionDeal(27_654.3211m, 29_971.75m, true));

    /// <summary>R16: never more than the account holds, and then the money is that of the units.</summary>
    [TestCase(RedemptionForm.Units, 100.0001)]
    [TestCase(RedemptionForm.Amount, 108.39)]
    public void ARedemptionAboveTheHolding_TakesAll(RedemptionForm form, decimal requested) =>
        DealingRules.Redeem(form, requested, 1.0838m, 100m, 0m, 4, 2).ShouldBe(new RedemptionDeal(100m, 108.38m, true));

    /// <summary>R16: an amount whose units are exactly what is held is paid as it was asked for.</summary>
    [Test]
    public void ARedemptionByAmount_ThatTakesExactlyTheHolding_PaysTheAmount() =>
        DealingRules.Redeem(RedemptionForm.Amount, 108.37m, 1.0838m, 99.9908m, 0m, 4, 2)
            .ShouldBe(new RedemptionDeal(99.9908m, 108.37m, true));

    /// <summary>R16: what would stay is above 0 and below the least holding, so nothing stays.</summary>
    [TestCase(RedemptionForm.Units, 90.0001, 100, 108.38, true)]
    [TestCase(RedemptionForm.Amount, 97.55, 100, 108.38, true)]
    [TestCase(RedemptionForm.Units, 90, 90, 97.54, false)]
    public void TheLeastHolding_TurnsARedemptionIntoAll(RedemptionForm form, decimal requested, decimal units, decimal money, bool all) =>
        DealingRules.Redeem(form, requested, 1.0838m, 100m, 10m, 4, 2).ShouldBe(new RedemptionDeal(units, money, all));

    /// <summary>R16: a remainder can leave an account though it is worth nothing.</summary>
    [Test]
    public void ARedemption_WhoseMoneyIsZero_StillCancelsItsUnits() =>
        DealingRules.Redeem(RedemptionForm.All, null, 1.0838m, 0.0001m, 0m, 4, 2).ShouldBe(new RedemptionDeal(0.0001m, 0m, true));

    [Test]
    public void AnAccountThatHoldsNothing_RedeemsNothing() =>
        Should.Throw<DomainException>(() => DealingRules.Redeem(RedemptionForm.All, null, 1m, 0m, 0m, 4, 2));

    /// <summary>R10: a redemption by units reserves its units; one by amount or of all reserves all.</summary>
    [Test]
    public void TheReservedUnits_AreThoseOfTheWaitingRedemptions()
    {
        DealingRules.ReservedUnits([], 40_000m).ShouldBe(0m);
        DealingRules.ReservedUnits([new(RedemptionForm.Units, 12_345.6789m), new(RedemptionForm.Units, 1m)], 40_000m).ShouldBe(12_346.6789m);
        DealingRules.ReservedUnits([new(RedemptionForm.Amount, null)], 40_000m).ShouldBe(40_000m);
        DealingRules.ReservedUnits([new(RedemptionForm.Units, 1m), new(RedemptionForm.All, null)], 40_000m).ShouldBe(40_000m);
    }

    /// <summary>§5: at most what the account holds, also after an earlier redemption took more than it asked for.</summary>
    [Test]
    public void TheReservedUnits_AreAtMostWhatIsHeld() =>
        DealingRules.ReservedUnits([new(RedemptionForm.Units, 30m), new(RedemptionForm.Units, 20m)], 40m).ShouldBe(40m);
}
