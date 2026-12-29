using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundUpdateFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund-update R12, R13: the return after tax, for a model unit holder at the top rate.</summary>
public class ModelUnitHolderTests
{
    private static readonly DateOnly EndOfQuarterThree = new(2027, 12, 31);

    private static ModelUnitHolder Walk(DateOnly from, DateOnly to, IEnumerable<AttributedDay> days, params AppliedTaxQuarter[] quarters) =>
        ModelUnitHolder.Walk(from.AddDays(-1), to, days, quarters);

    private static AttributedDay Day(int year, int month, int day, decimal taxable, decimal imputation = 0m, decimal foreignTax = 0m) =>
        new(new DateOnly(year, month, day), 1m, taxable, imputation, foreignTax, true);

    private static FundReturn Of(DateOnly? from, DateOnly to, FundTaxHistory? tax, DateOnly? statedOn = null) =>
        FundReturn.Of(new FundReturnInputs(Prices(), tax), from, to, statedOn);

    [Test]
    public void TheTopRate_Is28() => PrescribedInvestorRates.Top.ShouldBe(PrescribedInvestorRates.All.Max());

    /// <summary>§1.1, step by step.</summary>
    [Test]
    public void TheWalkOfTheExample()
    {
        var holder = ModelUnitHolder.Walk(OpeningDay, QuarterEnd, Attributions, [QuarterThree, QuarterFour]);

        holder.Stretches.Where(stretch => stretch.Attributed != 0m).ShouldBe(
        [
            new ModelUnitHolderStretch(EndOfQuarterThree, 0.004575m, 0.001281m, 0.0005m, 0.00035m, 0.000431m, AppliedDay),
            new ModelUnitHolderStretch(QuarterEnd, 0.009995905086m, 0.002798853424m, 0.001249482965m, 0.000749689779m, 0.000799680680m, null)
        ]);
        (holder.Units, holder.AccruedTax).ShouldBe((0.999586372361m, 0.000799680680m));
    }

    /// <summary>§1.1: 3.18% in the past year, and 4.06% a year since the fund started.</summary>
    [Test]
    public void TheReturnsOfTheExample()
    {
        Of(OpeningDay.AddDays(1), QuarterEnd, TaxHistory()).AfterTax.ShouldBe(new FundReturnAfterTax(
            FundReturnTaxStatus.Ok, new FundReturnFigure(1.0317897840m, 3.1790m, null), MultiRatePieFrom, 0, 0.999586372361m, 0.000799680680m));
        Of(null, QuarterEnd, TaxHistory()).AfterTax.Figure.ShouldBe(new FundReturnFigure(1.0472666307m, 4.7267m, 4.0558m));
    }

    /// <summary>R12: a quarter whose applied day is after the period is accrued, like one that is not applied at all.</summary>
    [Test]
    public void AQuarterThatIsNotAppliedInThePeriod_IsAccrued()
    {
        var before = Walk(new DateOnly(2027, 4, 1), AppliedDay.AddDays(-1), Attributions, QuarterThree);
        var never = Walk(new DateOnly(2027, 4, 1), AppliedDay.AddDays(-1), Attributions);

        // 0.000431 of quarter 3, and 28% of the 0.0001 of 2 January.
        (before.Units, before.AccruedTax).ShouldBe((1m, 0.000459m));
        (never.Units, never.AccruedTax).ShouldBe((1m, 0.000459m));
        Walk(new DateOnly(2027, 4, 1), AppliedDay, Attributions, QuarterThree).ShouldSatisfyAllConditions(
            on => on.Units.ShouldBe(0.999586372361m), on => on.AccruedTax.ShouldBe(0.000028m));
    }

    /// <summary>R12: the day a quarter is applied on is still taken with the units of the day before.</summary>
    [Test]
    public void TheUnits_ChangeAtTheEndOfTheAppliedDay()
    {
        AttributedDay[] days = [Day(2027, 12, 30, 1m), Day(2028, 1, 3, 1m), Day(2028, 1, 4, 1m)];

        var holder = Walk(new DateOnly(2027, 12, 1), new DateOnly(2028, 1, 4), days, new AppliedTaxQuarter(EndOfQuarterThree, AppliedDay, 1m));

        // 0.28 of a unit is cancelled: 1 on the Monday, 0.72 on the Tuesday.
        (holder.Units, holder.Stretches[^1].Attributed).ShouldBe((0.72m, 1.72m));
    }

    /// <summary>R12: imputation credits above the tax are paid out in units.</summary>
    [Test]
    public void ANetTaxBelowZero_AddsUnits()
    {
        var holder = Walk(new DateOnly(2027, 10, 1), new DateOnly(2028, 1, 31), [Day(2027, 10, 5, 0.10m, imputation: 0.05m)], QuarterThree);

        (holder.Units, holder.AccruedTax).ShouldBe((1.021113243762m, 0m));
        holder.Stretches[0].NetTax.ShouldBe(-0.022m);
    }

    /// <summary>R12, fund-tax R16: foreign tax is used first and never above the tax. What is left goes to the next quarter, and is lost at
    /// 31 March.</summary>
    [Test]
    public void ForeignTaxThatIsNotUsed_IsCarriedAndLostAtTheEndOfTheTaxYear()
    {
        AttributedDay[] days =
        [
            Day(2027, 5, 1, 0.10m, foreignTax: 0.048m), Day(2027, 8, 1, 0.05m), Day(2027, 11, 1, -0.10m, imputation: 0.01m),
            Day(2028, 2, 1, 0.01m), Day(2028, 5, 1, 0.10m)
        ];

        var holder = Walk(new DateOnly(2027, 4, 1), new DateOnly(2028, 6, 30), days);

        holder.Stretches.Select(stretch => (stretch.Tax, stretch.ForeignTaxUsed, stretch.ImputationCredits, stretch.NetTax)).ShouldBe(
        [
            (0.028m, 0.028m, 0m, 0m), (0.014m, 0.014m, 0m, 0m), (-0.028m, 0m, 0.01m, -0.038m), (0.0028m, 0.0028m, 0m, 0m), (0.028m, 0m, 0m, 0.028m)
        ]);
        (holder.Units, holder.AccruedTax).ShouldBe((1m, -0.01m));
    }

    /// <summary>R12: only the days of the period count, from the day after the opening day.</summary>
    [Test]
    public void APeriodInsideAQuarter_CountsItsOwnDays()
    {
        var holder = Walk(new DateOnly(2027, 12, 30), EndOfQuarterThree, Attributions, QuarterThree);

        var stretch = holder.Stretches.ShouldHaveSingleItem();
        (stretch.Attributed, stretch.AppliedDay).ShouldBe((-0.000425m, null));
        holder.AccruedTax.ShouldBe(-0.000119m);
    }

    [Test]
    public void ADayWithNoUnitOnIssue_IsNotCounted() =>
        Walk(new DateOnly(2027, 12, 1), EndOfQuarterThree, [new AttributedDay(new DateOnly(2027, 12, 29), 0m, 5_000m, 350m, 10m, true)])
            .ShouldSatisfyAllConditions(holder => holder.Units.ShouldBe(1m), holder => holder.AccruedTax.ShouldBe(0m));

    /// <summary>R13: with no settings, or with a first day after the period, the platform works out no tax.</summary>
    [Test]
    public void AFundThatIsNoPieByTheEndOfThePeriod_HasNoFigure()
    {
        var none = FundReturnAfterTax.None(FundReturnTaxStatus.NoTaxSettings);

        Of(null, QuarterEnd, null).AfterTax.ShouldBe(none);
        Of(null, MultiRatePieFrom.AddDays(-1), TaxHistory()).AfterTax.ShouldBe(none);
        Of(null, MultiRatePieFrom, TaxHistory()).AfterTax.Status.ShouldBe(FundReturnTaxStatus.Ok);
    }

    /// <summary>R13, R20: in the figures of a quarter, a year that ended before the first day as a PIE counts no tax.</summary>
    [Test]
    public void AFundThatIsAPieOnTheDayItIsAskedFor_CountsNoTaxBeforeThatDay()
    {
        var result = Of(null, MultiRatePieFrom.AddDays(-1), TaxHistory(), statedOn: QuarterEnd);

        result.AfterTax.Status.ShouldBe(FundReturnTaxStatus.Ok);
        result.AfterTax.Figure.ShouldBe(result.BeforeTax);
        result.AfterTax.TaxFrom.ShouldBe(MultiRatePieFrom);
    }

    [TestCase(null)]
    [TestCase("2028-03-30")]
    public void ADayThatWaitsForItsIncome_LeavesNoFigure(string? through)
    {
        var tax = TaxHistory() with { AttributedThrough = through is null ? null : DateOnly.Parse(through) };

        Of(null, QuarterEnd, tax).AfterTax.ShouldBe(FundReturnAfterTax.None(FundReturnTaxStatus.NotAttributed));
    }

    /// <summary>Fund-limits R25: the last quarter ends on the last PIE day, inside its three months, and is applied as any other.</summary>
    [Test]
    public void TheLastQuarter_EndsOnTheLastPieDay()
    {
        var last = new DateOnly(2028, 2, 10);
        AttributedDay[] days = [Day(2028, 2, 10, 1m)];
        AppliedTaxQuarter[] applied = [new(last, new DateOnly(2028, 2, 14), 1m)];

        var holder = ModelUnitHolder.Walk(EndOfQuarterThree, QuarterEnd, days, applied, last);

        holder.Stretches.Select(stretch => (stretch.To, stretch.NetTax, stretch.AppliedDay)).ShouldBe([(last, 0.28m, applied[0].AppliedDay), (QuarterEnd, 0m, null)]);
        (holder.Units, holder.AccruedTax).ShouldBe((0.72m, 0m));
        ModelUnitHolder.Walk(EndOfQuarterThree, new DateOnly(2028, 2, 13), days, applied, last).ShouldSatisfyAllConditions(
            before => before.Units.ShouldBe(1m), before => before.AccruedTax.ShouldBe(0.28m));
    }

    /// <summary>Fund-limits R25: a return waits for the attribution through the earlier of its last day and the last PIE day.</summary>
    [Test]
    public void AReturn_WaitsForNoIncomeAfterTheLastPieDay()
    {
        var last = new DateOnly(2028, 3, 29);
        var tax = TaxHistory(last) with { MultiRatePieTo = last };

        var result = Of(null, QuarterEnd, tax);

        result.AfterTax.Status.ShouldBe(FundReturnTaxStatus.Ok);
        result.AfterTax.Figure.ShouldBe(Of(null, QuarterEnd, TaxHistory()).AfterTax.Figure);
        Of(null, QuarterEnd, tax with { AttributedThrough = last.AddDays(-1) }).AfterTax.ShouldBe(FundReturnAfterTax.None(FundReturnTaxStatus.NotAttributed));
        Of(null, last.AddDays(-1), tax with { AttributedThrough = last.AddDays(-2) }).AfterTax.Status.ShouldBe(FundReturnTaxStatus.NotAttributed);
    }

    /// <summary>R13: the first day whose income is taxed.</summary>
    [Test]
    public void TaxFrom_IsNeverBeforeThePeriod() =>
        Of(new DateOnly(2028, 1, 1), QuarterEnd, TaxHistory()).AfterTax.TaxFrom.ShouldBe(new DateOnly(2028, 1, 1));

    /// <summary>R13: the days of the period whose income left something out.</summary>
    [Test]
    public void IncompleteDays_AreThoseOfThePeriod()
    {
        var tax = TaxHistory() with { Days = [.. Attributions.Select(day => day with { Complete = day.Date.Month == 1 })] };

        Of(null, QuarterEnd, tax).AfterTax.IncompleteDays.ShouldBe(4);
        Of(new DateOnly(2028, 1, 1), QuarterEnd, tax).AfterTax.IncompleteDays.ShouldBe(1);
    }
}
