using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund units R9 to R12 (docs/features/fund-units.md): the shape of a row of pricing settings, the row of a day, a
/// row in effect and a pending one, and a pricing day.</summary>
public class UnitPricingSettingsTests
{
    private static readonly DateOnly Today = new(2027, 1, 20);
    private static readonly DateOnly Monday = new(2027, 2, 1);

    private static ManagedFund Fund() => ManagedFund.Open(
        7, "North Balanced Fund", Currency.Create("NZD", "New Zealand Dollar", 2), Monday, null, null, Today);

    private static UnitPricingTerms Terms(
        int priceDecimals = 4, int unitDecimals = 4, decimal limit = 5m, params DayOfWeek[] days) =>
        new(days.Length == 0 ? PricingWeekdays.MondayToFriday : PricingWeekdays.Of(days), priceDecimals, unitDecimals, limit);

    [Test]
    public void TheStartingValues_AreMondayToFriday_FourDecimals_AndFivePercent()
    {
        var row = UnitPricingSettings.First(Fund(), UnitPricingTerms.Starting);

        row.PricingWeekdays.Days.ShouldBe(
            [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday]);
        row.PricingWeekdays.Mask.ShouldBe(31);
        (row.PriceDecimals, row.UnitDecimals, row.PriceMoveLimitPercent).ShouldBe((4, 4, 5m));
        (row.TenantId, row.EffectiveFrom).ShouldBe((7, null));
        row.PublicId.ShouldNotBe(Guid.Empty);
    }

    [TestCase(DayOfWeek.Monday, 1)]
    [TestCase(DayOfWeek.Wednesday, 4)]
    [TestCase(DayOfWeek.Saturday, 32)]
    [TestCase(DayOfWeek.Sunday, 64)]
    public void AWeekday_IsOneBit_MondayFirst(DayOfWeek day, int mask)
    {
        PricingWeekdays.Of([day]).Mask.ShouldBe(mask);
        PricingWeekdays.FromMask(mask).Days.ShouldBe([day]);
    }

    [Test]
    public void TheWeekdays_AreInTheOrderOfTheWeek_WhateverOrderTheyCameIn()
    {
        var days = PricingWeekdays.Of([DayOfWeek.Sunday, DayOfWeek.Friday, DayOfWeek.Monday]);

        days.Days.ShouldBe([DayOfWeek.Monday, DayOfWeek.Friday, DayOfWeek.Sunday]);
        days.ShouldBe(PricingWeekdays.Of([DayOfWeek.Monday, DayOfWeek.Friday, DayOfWeek.Sunday]));
    }

    [Test]
    public void NoWeekday_OrOneNamedTwice_IsRefused()
    {
        Should.Throw<DomainException>(() => PricingWeekdays.Of([]));
        Should.Throw<DomainException>(() => PricingWeekdays.Of([DayOfWeek.Monday, DayOfWeek.Monday]));
        Should.Throw<DomainException>(() => PricingWeekdays.Of([(DayOfWeek)7]));
        Should.Throw<DomainException>(() => PricingWeekdays.FromMask(0));
        Should.Throw<DomainException>(() => PricingWeekdays.FromMask(128));
    }

    [TestCase(0, 0, 0.01)]
    [TestCase(8, 8, 100)]
    public void TheEndsOfEachShape_AreTaken(int priceDecimals, int unitDecimals, decimal limit)
    {
        var row = UnitPricingSettings.First(Fund(), Terms(priceDecimals, unitDecimals, limit));

        (row.PriceDecimals, row.UnitDecimals, row.PriceMoveLimitPercent).ShouldBe((priceDecimals, unitDecimals, limit));
    }

    [TestCase(-1, 4, 5)]
    [TestCase(9, 4, 5)]
    [TestCase(4, -1, 5)]
    [TestCase(4, 9, 5)]
    [TestCase(4, 4, 0)]
    [TestCase(4, 4, -1)]
    [TestCase(4, 4, 100.01)]
    [TestCase(4, 4, 2.505)]
    public void AFieldOutsideItsShape_IsRefused_OnEveryWrite(int priceDecimals, int unitDecimals, decimal limit)
    {
        var terms = Terms(priceDecimals, unitDecimals, limit);
        var pending = UnitPricingSettings.From(Fund(), Monday, Terms(), Today);

        Should.Throw<DomainException>(() => UnitPricingSettings.First(Fund(), terms));
        Should.Throw<DomainException>(() => UnitPricingSettings.From(Fund(), Monday, terms, Today));
        Should.Throw<DomainException>(() => pending.Change(Fund(), Monday, terms, Today));
        (pending.PriceDecimals, pending.UnitDecimals, pending.PriceMoveLimitPercent).ShouldBe((4, 4, 5m));
    }

    [Test]
    public void ALaterRow_StartsAfterToday()
    {
        UnitPricingSettings.From(Fund(), Today.AddDays(1), Terms(), Today).EffectiveFrom.ShouldBe(Today.AddDays(1));

        Should.Throw<DomainException>(() => UnitPricingSettings.From(Fund(), Today, Terms(), Today))
            .Message.ShouldBe("EffectiveFrom must be after today (UTC).");
    }

    /// <summary>R11: the first row is always in effect; another is from its first day on.</summary>
    [Test]
    public void ARow_IsInEffect_FromItsFirstDay()
    {
        UnitPricingSettings.First(Fund(), Terms()).IsInEffect(Today).ShouldBeTrue();

        var row = UnitPricingSettings.From(Fund(), Monday, Terms(), Today);
        row.IsInEffect(Monday.AddDays(-1)).ShouldBeFalse();
        row.IsInEffect(Monday).ShouldBeTrue();
        row.IsInEffect(Monday.AddDays(1)).ShouldBeTrue();
    }

    [Test]
    public void APendingRow_IsChangedAsAWhole_ToADayAfterToday()
    {
        var row = UnitPricingSettings.From(Fund(), Monday, Terms(), Today);

        row.Change(Fund(), Monday.AddDays(7), Terms(6, 2, 3m, DayOfWeek.Wednesday), Today);

        (row.EffectiveFrom, row.PriceDecimals, row.UnitDecimals, row.PriceMoveLimitPercent).ShouldBe((Monday.AddDays(7), 6, 2, 3m));
        row.PricingWeekdays.Days.ShouldBe([DayOfWeek.Wednesday]);
        Should.Throw<DomainException>(() => row.Change(Fund(), Today, Terms(), Today)).Message.ShouldBe("EffectiveFrom must be after today (UTC).");
        row.EffectiveFrom.ShouldBe(Monday.AddDays(7));
        Should.NotThrow(() => row.EnsurePending(Today));
    }

    [Test]
    public void ARowInEffect_IsNotChanged_AndNotDeleted()
    {
        var first = UnitPricingSettings.First(Fund(), Terms());
        var reached = UnitPricingSettings.From(Fund(), Monday, Terms(), Today);

        Should.Throw<UnitPricingSettingsInEffectException>(() => first.Change(Fund(), Monday, Terms(), Today));
        Should.Throw<UnitPricingSettingsInEffectException>(() => first.EnsurePending(Today));
        Should.Throw<UnitPricingSettingsInEffectException>(() => reached.Change(Fund(), Monday.AddDays(9), Terms(), Monday));
        Should.Throw<UnitPricingSettingsInEffectException>(() => reached.EnsurePending(Monday));
    }

    /// <summary>R10: the row with the latest first day on or before the day, or the first row.</summary>
    [Test]
    public void TheRowOfADay_IsTheLatestThatStarted()
    {
        var first = UnitPricingSettings.First(Fund(), Terms());
        var second = UnitPricingSettings.From(Fund(), Monday, Terms(), Today);
        var third = UnitPricingSettings.From(Fund(), Monday.AddDays(7), Terms(), Today);
        UnitPricingSettings[] rows = [third, first, second];

        UnitPricingSettings.On(rows, Monday.AddDays(-1)).ShouldBeSameAs(first);
        UnitPricingSettings.On(rows, Monday).ShouldBeSameAs(second);
        UnitPricingSettings.On(rows, Monday.AddDays(6)).ShouldBeSameAs(second);
        UnitPricingSettings.On(rows, Monday.AddDays(7)).ShouldBeSameAs(third);
        UnitPricingSettings.On(rows, Monday.AddYears(3)).ShouldBeSameAs(third);
    }

    /// <summary>R12: the weekday decides; the platform has no list of holidays.</summary>
    [Test]
    public void APricingDay_IsAWeekdayOfTheSettings()
    {
        var weekdays = UnitPricingSettings.First(Fund(), Terms());
        Enumerable.Range(0, 7).Select(offset => weekdays.IsPricingDay(Monday.AddDays(offset)))
            .ShouldBe([true, true, true, true, true, false, false]);

        var weekly = UnitPricingSettings.First(Fund(), Terms(days: DayOfWeek.Sunday));
        Enumerable.Range(0, 7).Select(offset => weekly.IsPricingDay(Monday.AddDays(offset)))
            .ShouldBe([false, false, false, false, false, false, true]);
    }

    /// <summary>R8, R9: a pricing day with no unit on issue is priced at the launch price, so the launch price must still be
    /// above 0 at the decimals of every row.</summary>
    [Test]
    public void ARow_AtWhoseDecimalsTheLaunchPriceIs0_IsRefused()
    {
        var fund = Fund();
        fund.SetUpUnit(0.04m, 4);
        const string message = "The launch price of the fund rounds to 0 at this number of decimal places.";

        Should.Throw<DomainException>(() => UnitPricingSettings.From(fund, Monday, Terms(priceDecimals: 1), Today)).Message.ShouldBe(message);
        var row = UnitPricingSettings.From(fund, Monday, Terms(priceDecimals: 2), Today);
        Should.Throw<DomainException>(() => row.Change(fund, Monday, Terms(priceDecimals: 0), Today)).Message.ShouldBe(message);
        (row.PriceDecimals, fund.HasLaunchPriceAt(2), fund.HasLaunchPriceAt(1)).ShouldBe((2, true, false));
    }

    /// <summary>Fund-dealing R4: the three fields of dealing, which a firm sets to its governing document.</summary>
    [Test]
    public void TheStartingValuesOfDealing_AreACutOffAtTwo_AndNoMinimum()
    {
        var row = UnitPricingSettings.First(Fund(), UnitPricingTerms.Starting);

        (row.CutOffTime, row.MinimumApplicationAmount, row.MinimumHoldingUnits).ShouldBe((new TimeOnly(2, 0), 0m, 0m));
    }

    /// <summary>Fund-dealing R4: they are dated with the row and changed with it.</summary>
    [Test]
    public void TheFieldsOfDealing_AreWrittenWithTheRow()
    {
        var row = UnitPricingSettings.From(
            Fund(), Monday, Terms() with { CutOffTime = new TimeOnly(23, 59), MinimumApplicationAmount = 1_000m, MinimumHoldingUnits = 0.0001m }, Today);
        (row.CutOffTime, row.MinimumApplicationAmount, row.MinimumHoldingUnits).ShouldBe((new TimeOnly(23, 59), 1_000m, 0.0001m));

        row.Change(Fund(), Monday, Terms() with { CutOffTime = new TimeOnly(0, 0), MinimumApplicationAmount = 0.01m }, Today);
        (row.CutOffTime, row.MinimumApplicationAmount, row.MinimumHoldingUnits).ShouldBe((new TimeOnly(0, 0), 0.01m, 0m));
    }

    /// <summary>Fund-dealing R4: a whole minute; an amount and units of 0 or more; units with the decimals of the row.</summary>
    [Test]
    public void AFieldOfDealingOutsideItsShape_IsRefused()
    {
        UnitPricingTerms[] refused =
        [
            Terms() with { CutOffTime = new TimeOnly(2, 0, 1) },
            Terms() with { MinimumApplicationAmount = -0.01m },
            Terms() with { MinimumHoldingUnits = -1m },
            Terms() with { MinimumHoldingUnits = 0.00001m },
            Terms(unitDecimals: 0) with { MinimumHoldingUnits = 0.5m }
        ];

        foreach (var terms in refused)
        {
            Should.Throw<DomainException>(() => UnitPricingSettings.First(Fund(), terms), terms.ToString());
        }
    }
    /// <summary>Fund-pricing-errors R4: the two fields of pricing errors, which a firm sets to its governing document.</summary>
    [Test]
    public void TheStartingValuesOfPricingErrors_AreAThresholdOfPoint3_AndNoLeastCompensation()
    {
        var row = UnitPricingSettings.First(Fund(), UnitPricingTerms.Starting);

        (row.PricingErrorThresholdPercent, row.MinimumCompensationAmount).ShouldBe((0.30m, 0m));
    }

    /// <summary>Fund-pricing-errors R4: they are dated with the row and changed with it.</summary>
    [Test]
    public void TheFieldsOfPricingErrors_AreWrittenWithTheRow()
    {
        var row = UnitPricingSettings.From(
            Fund(), Monday, Terms() with { PricingErrorThresholdPercent = 100m, MinimumCompensationAmount = 5m }, Today);
        (row.PricingErrorThresholdPercent, row.MinimumCompensationAmount).ShouldBe((100m, 5m));

        row.Change(Fund(), Monday, Terms() with { PricingErrorThresholdPercent = 0.01m }, Today);
        (row.PricingErrorThresholdPercent, row.MinimumCompensationAmount).ShouldBe((0.01m, 0m));
    }

    [TestCase(0, 0)]
    [TestCase(-0.3, 0)]
    [TestCase(100.01, 0)]
    [TestCase(0.305, 0)]
    [TestCase(0.3, -0.01)]
    public void AFieldOfPricingErrorsOutsideItsShape_IsRefused(decimal threshold, decimal minimum) =>
        Should.Throw<DomainException>(() => UnitPricingSettings.First(
            Fund(), Terms() with { PricingErrorThresholdPercent = threshold, MinimumCompensationAmount = minimum }));
}
