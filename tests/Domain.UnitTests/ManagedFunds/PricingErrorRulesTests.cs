using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.DealingFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund pricing errors R11, R15 to R20 and R26 (docs/features/fund-pricing-errors.md), with the figures of its
/// §1.1.</summary>
public class PricingErrorRulesTests
{
    private const DealingInstructionKind Application = DealingInstructionKind.Application;
    private const DealingInstructionKind Redemption = DealingInstructionKind.Redemption;

    private const decimal PublishedTuesday = 1.1059m;
    private const decimal CorrectTuesday = 1.1005m;
    private const decimal PublishedWednesday = 1.1078m;
    private const decimal CorrectWednesday = 1.1025m;

    private readonly ManagedFund _fund = Fund();

    /// <summary>The deal of an instruction at the published price and again at the correct one, and their difference.</summary>
    private DealDifference Differs(
        DealingInstructionKind kind, decimal published, decimal correct, RedemptionForm? form = null, decimal? requested = null,
        decimal held = 0m, decimal minimumHolding = 0m)
    {
        var day = DayOf(Monday);
        var instruction = kind == Application
            ? DealingInstruction.EnterApplication(_fund, AccountOf(), requested!.Value, day, null, Adviser, Entered)
            : DealingInstruction.EnterRedemption(_fund, AccountOf(), form!.Value, requested, day, null, Adviser, Entered);
        var settings = Settings(_fund, minimumHolding);
        var dealt = instruction.WorkOut(Price(_fund, Monday, published), settings, held, 2)!;
        instruction.MarkDealt(dealt, 501, 601, Run);

        var again = instruction.WorkOutAgain(correct, settings, held, 2);
        return PricingErrorRules.Difference(
            kind, new DealFigures(dealt.Units, dealt.Amount), new DealFigures(again?.Units ?? 0m, again?.Amount ?? 0m), correct, 2);
    }

    private DealDifference Sam() => Differs(Application, PublishedTuesday, CorrectTuesday, requested: 20_000m);

    private DealDifference Taylor() => Differs(Application, PublishedTuesday, CorrectTuesday, requested: 3_000m);

    private DealDifference Jordan() =>
        Differs(Redemption, PublishedTuesday, CorrectTuesday, RedemptionForm.Units, 5_000m, held: 60_000m);

    private DealDifference Riley() => Differs(Application, PublishedWednesday, CorrectWednesday, requested: 500m);

    private DealDifference Casey() => Differs(Redemption, PublishedWednesday, CorrectWednesday, RedemptionForm.All, held: 40_000m);

    [TestCase(1_102_160.00, 1_001_508.1781, 4, 1.1005)]
    [TestCase(1_121_550.00, 1_017_305.7184, 4, 1.1025)]
    [TestCase(1_102_160.00, 1_001_508.1781, 2, 1.10)]
    [TestCase(1.00005, 1, 4, 1.0001)]
    public void TheCorrectPrice_IsTheStatedValuePerUnit_ToTheDecimalsOfTheDay(decimal value, decimal units, int decimals, decimal price) =>
        PricingErrorRules.CorrectPrice(value, units, decimals).ShouldBe(price);

    [TestCase(1.1059, 1.1005, 0.49)]
    [TestCase(1.1078, 1.1025, 0.48)]
    [TestCase(1.0500, 1.0450, 0.48)]
    [TestCase(1.1000, 1.1005, -0.05)]
    [TestCase(1.0000, 2.0000, -50.00)]
    public void TheSize_IsAPercentageOfTheCorrectPrice_AndBelow0WhenTheDayWasUnderstated(
        decimal published, decimal correct, decimal percent) =>
        PricingErrorRules.ErrorPercent(published, correct).ShouldBe(percent);

    [TestCase(1.1059, 1.1005, true)]
    [TestCase(1.1078, 1.1025, true)]
    [TestCase(1.0030, 1.0000, true)]
    [TestCase(1.0029, 1.0000, false)]
    [TestCase(1.0031, 1.0000, true)]
    [TestCase(0.9970, 1.0000, true)]
    [TestCase(0.9971, 1.0000, false)]
    public void ADifferenceOfExactlyTheThreshold_ReachesIt(decimal published, decimal correct, bool reaches) =>
        PricingErrorRules.ReachesThreshold(published, correct, 0.30m).ShouldBe(reaches);

    [Test]
    public void TheThreshold_IsNotTestedOnTheRoundedPercentage()
    {
        // 0.0033 of 1.1005 is 0.29986%, which prints as 0.30.
        PricingErrorRules.ErrorPercent(1.1038m, 1.1005m).ShouldBe(0.30m);
        PricingErrorRules.ReachesThreshold(1.1038m, 1.1005m, 0.30m).ShouldBeFalse();
    }

    [Test]
    public void AnApplicationAtTooHighAPrice_IsShortOfUnits()
    {
        Sam().ShouldBe(new DealDifference(88.7397m, 0m, 88.7397m, 97.66m));
        Taylor().ShouldBe(new DealDifference(13.3110m, 0m, 13.3110m, 14.65m));
        Riley().ShouldBe(new DealDifference(2.1697m, 0m, 2.1697m, 2.39m));
    }

    [Test]
    public void TheExampleOfTheRoadmap_IsShortOf91Units() =>
        Differs(Application, 1.0500m, 1.0450m, requested: 20_000m).UnitsShort.ShouldBe(91.1369m);

    [Test]
    public void AnApplicationAtTooLowAPrice_GotTooManyUnits()
    {
        var difference = Differs(Application, 1.1000m, 1.1005m, requested: 20_000m);

        (difference.UnitsShort, difference.CashShort, difference.LossUnits, difference.Loss).ShouldBe((-8.2607m, 0m, -8.2607m, -9.09m));
    }

    [Test]
    public void ARedemptionAtTooHighAPrice_GotTooMuchMoney()
    {
        var jordan = Jordan();
        (jordan.UnitsShort, jordan.CashShort, jordan.Loss).ShouldBe((0m, -27.00m, -27.00m));
        jordan.LossUnits.ShouldBe(-27.00m / CorrectTuesday);

        var casey = Casey();
        (casey.UnitsShort, casey.CashShort, casey.Loss).ShouldBe((0m, -212.00m, -212.00m));
    }

    [Test]
    public void ARedemptionAtTooLowAPrice_IsShortOfMoney()
    {
        var units = Differs(Redemption, 1.1000m, 1.1005m, RedemptionForm.Units, 5_000m, held: 60_000m);
        (units.UnitsShort, units.CashShort, units.Loss).ShouldBe((0m, 2.50m, 2.50m));

        var all = Differs(Redemption, 1.1000m, 1.1025m, RedemptionForm.All, held: 40_000m);
        (all.UnitsShort, all.CashShort, all.Loss).ShouldBe((0m, 100.00m, 100.00m));
    }

    [TestCase(1.1059, 904.2409, -4.4370, -4.88)]
    [TestCase(1.1000, 909.0910, 0.4131, 0.45)]
    public void ARedemptionByAmount_CancelledTheUnitsOfTheWrongPrice_ForTheMoneyItAskedFor(
        decimal published, decimal dealt, decimal unitsShort, decimal loss)
    {
        var difference = Differs(Redemption, published, CorrectTuesday, RedemptionForm.Amount, 1_000m, held: 60_000m);

        DealingRules.Redeem(RedemptionForm.Amount, 1_000m, published, 60_000m, 0m, 4, 2).Units.ShouldBe(dealt);
        (difference.UnitsShort, difference.CashShort, difference.Loss).ShouldBe((unitsShort, 0m, loss));
    }

    [Test]
    public void ARedemptionByAmount_ThatWouldHaveTakenEveryUnit_DiffersInBoth()
    {
        // 904.2409 of 905 units at 1.1059; at 1.1005 the money needs 908.6779, so all 905 for 995.95.
        var difference = Differs(Redemption, PublishedTuesday, CorrectTuesday, RedemptionForm.Amount, 1_000m, held: 905m);

        (difference.UnitsShort, difference.CashShort, difference.Loss).ShouldBe((-0.7591m, -4.05m, -4.89m));
        difference.LossUnits.ShouldBe(-0.7591m + -4.05m / CorrectTuesday);
    }

    [Test]
    public void ARedemption_IsWorkedOutAgainWithTheLeastHoldingOfItsDay()
    {
        // At 1.1059 it leaves 95.7591 units, above the least holding of 95; at 1.1005 it would leave 91.3221, so all go.
        var difference = Differs(
            Redemption, PublishedTuesday, CorrectTuesday, RedemptionForm.Amount, 1_000m, held: 1_000m, minimumHolding: 95m);

        (difference.UnitsShort, difference.CashShort).ShouldBe((904.2409m - 1_000m, 1_100.50m - 1_000m));
    }

    [Test]
    public void AnApplicationThatBuysNoUnitAtTheCorrectPrice_WouldHaveBeenRejected()
    {
        var instruction = DealingInstruction.EnterApplication(_fund, AccountOf(), 1.10m, DayOf(Monday), null, Adviser, Entered);
        var whole = UnitPricingSettings.First(_fund, UnitPricingTerms.Starting with { UnitDecimals = 0 });
        instruction.MarkDealt(instruction.WorkOut(Price(_fund, Monday, 1.1000m), whole, 0m, 2)!, 501, 601, Run);

        instruction.WorkOutAgain(1.1005m, whole, 0m, 2).ShouldBeNull();
        PricingErrorRules.Difference(Application, new DealFigures(1m, 1.10m), default, 1.1005m, 2)
            .ShouldBe(new DealDifference(-1m, 1.10m, -1m + 1.10m / 1.1005m, 0.00m));
    }

    [Test]
    public void TheLinesOfTheExample_AreTheOnesOfTheSpec()
    {
        Line(Sam()).ShouldBe(new CompensationFigures(CompensationPosition.Disadvantaged, 88.7397m, 97.66m, 88.7397m, 97.66m, false));
        Line(Taylor()).ShouldBe(new CompensationFigures(CompensationPosition.Disadvantaged, 13.3110m, 14.65m, 13.3110m, 14.65m, false));
        Line(Riley()).ShouldBe(new CompensationFigures(CompensationPosition.Disadvantaged, 2.1697m, 2.39m, 2.1697m, 2.39m, true));

        var jordan = Line(Jordan());
        (jordan.Position, jordan.Loss, jordan.Units, jordan.Amount, jordan.BelowMinimum)
            .ShouldBe((CompensationPosition.Advantaged, -27.00m, null, null, false));
        var casey = Line(Casey());
        (casey.Position, casey.Loss, casey.Units, casey.Amount, casey.BelowMinimum)
            .ShouldBe((CompensationPosition.Advantaged, -212.00m, null, null, false));
    }

    [TestCase(0, false)]
    [TestCase(2.39, false)]
    [TestCase(2.40, true)]
    public void ALossOfTheLeastCompensation_IsPaid_AndAMinimumOf0PaysEverything(decimal minimum, bool below) =>
        PricingErrorRules.Line([Riley()], minimum, 4).BelowMinimum.ShouldBe(below);

    [Test]
    public void AGainAndALossOfOneAccount_AreNetted()
    {
        var line = Line(Sam(), Jordan());

        (line.Position, line.Loss, line.Amount).ShouldBe((CompensationPosition.Disadvantaged, 70.66m, 70.66m));
        // 88.7397 − 27.00 ÷ 1.1005 = 64.20539…, rounded down.
        line.Units.ShouldBe(64.2053m);
    }

    [Test]
    public void DealsThatAddUpToNothing_LeaveTheAccountUnaffected()
    {
        var line = Line(new DealDifference(1m, 0m, 1m, 1.10m), new DealDifference(0m, -1.10m, -1m, -1.10m));

        line.ShouldBe(new CompensationFigures(CompensationPosition.Unaffected, 0m, 0m, null, null, false));
    }

    [Test]
    public void ALossInMoneyWithAGainInUnits_IsShortOfNoUnit()
    {
        // Two days with two prices: the money is owed and the units are below 0.
        var line = Line(new DealDifference(0m, 10m, 5m, 10.00m), new DealDifference(-6m, 0m, -6m, -9.00m));

        (line.Position, line.Loss, line.Units, line.Amount).ShouldBe((CompensationPosition.Disadvantaged, 1.00m, 0m, 1.00m));
    }

    [Test]
    public void AFriday_StandsForItsWeekend()
    {
        UnitPricingSettings[] settings = [Settings(_fund)];

        PricingErrorRules.DaysCarried(Tuesday, settings).ShouldBe([Tuesday]);
        var friday = Monday.AddDays(4);
        PricingErrorRules.DaysCarried(friday, settings).ShouldBe([friday, friday.AddDays(1), friday.AddDays(2)]);
    }

    [Test]
    public void TheFeeOnValueThatWasNotThere_IsCountedPerDay()
    {
        AccruedFee[] fees = [new(1.00m, 30.34410959m), new(1.00m, 30.87534247m)];

        PricingErrorRules.ManagementFeeExcess(fees.Take(1), 5_400.00m).ShouldBe(0.14794521m);
        PricingErrorRules.ManagementFeeExcess(fees, 5_400.00m).ShouldBe(0.29589042m);
        PricingErrorRules.ManagementFeeExcess([], 5_400.00m).ShouldBe(0m);
    }

    [Test]
    public void TheFeeExcess_IsNeverAboveTheFeeThatWasAccrued() =>
        PricingErrorRules.ManagementFeeExcess([new AccruedFee(1.00m, 0.10000000m)], 5_400.00m).ShouldBe(0.10000000m);

    [TestCase(0)]
    [TestCase(-5_400)]
    public void ADayThatWasUnderstated_HasNoFeeExcess(decimal overstatement) =>
        PricingErrorRules.ManagementFeeExcess([new AccruedFee(1.00m, 30.34410959m)], overstatement).ShouldBe(0m);

    [Test]
    public void TheFirmPays_WhatTheFundLost_AndTheFeeExcess_ToTheCent()
    {
        PricingErrorRules.FirmPayment(27.00m + 212.00m, 0.29589042m, 2).ShouldBe(239.30m);
        PricingErrorRules.FirmPayment(0m, 0.005m, 2).ShouldBe(0.01m);
        PricingErrorRules.FirmPayment(0m, 0.0049m, 2).ShouldBe(0.00m);
    }

    [TestCase(18_084.8177, 88.7397, true, CompensationRemedy.Units)]
    [TestCase(18_084.8177, 88.7397, false, CompensationRemedy.Units)]
    [TestCase(0, 13.3110, true, CompensationRemedy.Payment)]
    [TestCase(18_084.8177, 0, true, CompensationRemedy.Payment)]
    [TestCase(0, 13.3110, false, CompensationRemedy.OutsidePlatform)]
    [TestCase(18_084.8177, 0, false, CompensationRemedy.OutsidePlatform)]
    public void ACurrentUnitHolderGetsUnits_AFormerOneMoney_AndOneThatTakesNoPostingNeither(
        decimal held, decimal units, bool canPost, CompensationRemedy remedy) =>
        PricingErrorRules.Remedy(held, units, canPost).ShouldBe(remedy);

    private static CompensationFigures Line(params DealDifference[] deals) => PricingErrorRules.Line(deals, 5.00m, 4);
}
