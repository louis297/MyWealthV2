using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.ManagedFunds.FundIncomeLineReason;
using static MyWealthV2.Domain.ManagedFunds.FundIncomeLineStatus;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund income R7, R10, R11 and R18 to R20 (docs/features/fund-income.md): the tax year of a day, the amount of the
/// periodic method, what a FIF treatment makes of a source, and the totals, with the figures of §1.1.</summary>
public class FundIncomeRulesTests
{
    private const decimal Rate = 0.05m;

    [TestCase(2027, 3, 31, 2027)]
    [TestCase(2027, 4, 1, 2028)]
    [TestCase(2027, 12, 31, 2028)]
    [TestCase(2028, 1, 1, 2028)]
    [TestCase(2028, 3, 31, 2028)]
    [TestCase(2028, 4, 1, 2029)]
    public void TheTaxYearOfADay_IsReadFromTheDateAsWritten(int year, int month, int day, int taxYear) =>
        TaxYear.OfDay(new DateOnly(year, month, day)).ShouldBe(taxYear);

    /// <summary>Tax year 2028 has 29 February 2028 in it; tax year 2029 starts after it.</summary>
    [TestCase(2027, 365)]
    [TestCase(2028, 366)]
    [TestCase(2029, 365)]
    [TestCase(2100, 365)]
    public void ATaxYear_HasTheDaysFromItsFirstOfAprilToItsLastOfMarch(int taxYear, int days)
    {
        TaxYear.DaysIn(taxYear).ShouldBe(days);
        TaxYear.DaysIn(taxYear).ShouldBe(new DateOnly(taxYear, 3, 31).DayNumber - new DateOnly(taxYear - 1, 4, 1).DayNumber + 1);
    }

    [TestCase(247_500.00, 366, 33.81147541)]
    [TestCase(82_500.00, 366, 11.27049180)]
    [TestCase(248_791.20, 366, 33.98786885)]
    [TestCase(83_260.80, 366, 11.37442623)]
    [TestCase(248_724.00, 366, 33.97868852)]
    [TestCase(247_500.00, 365, 33.90410959)]
    [TestCase(400_000.00, 365, 54.79452055)]
    [TestCase(400_000.00, 366, 54.64480874)]
    [TestCase(0.00, 366, 0)]
    public void APeriodicAmount_IsTheRateOnTheOpeningValue_ForOneDayOfTheTaxYear(decimal openingValue, int days, decimal amount) =>
        FundIncomeRules.PeriodicAmount(openingValue, Rate, days).ShouldBe(amount);

    [Test]
    public void AHolding_GivesAnAmountUnderThePeriodicMethodOnly()
    {
        Table(FundIncomeRules.ForHolding).ShouldBe(
        [
            FundIncomeTreatment.Wait,
            FundIncomeTreatment.NoLine,
            FundIncomeTreatment.NoLine,
            FundIncomeTreatment.Line(NotWorkedOut, Treatment),
            FundIncomeTreatment.Line(Income),
            FundIncomeTreatment.Line(NotWorkedOut, Treatment)
        ]);
    }

    [Test]
    public void ADividend_IsIncomeUnlessThePeriodicMethodCoversIt()
    {
        Table(FundIncomeRules.ForDividend).ShouldBe(
        [
            FundIncomeTreatment.Wait,
            FundIncomeTreatment.Line(Income),
            FundIncomeTreatment.Line(Income),
            FundIncomeTreatment.Line(NotWorkedOut, Treatment),
            FundIncomeTreatment.Line(NotIncome, FairDividendRateMethod),
            FundIncomeTreatment.Line(NotWorkedOut, Treatment)
        ]);
    }

    [Test]
    public void ASale_IsNeverIncome()
    {
        Table(FundIncomeRules.ForDisposal).ShouldBe(
        [
            FundIncomeTreatment.Wait,
            FundIncomeTreatment.Line(NotIncome, ExcludedShareProceeds),
            FundIncomeTreatment.Line(NotIncome, ExcludedShareProceeds),
            FundIncomeTreatment.Line(NotWorkedOut, Treatment),
            FundIncomeTreatment.Line(NotIncome, FairDividendRateMethod),
            FundIncomeTreatment.Line(NotWorkedOut, Treatment)
        ]);
    }

    /// <summary>Every treatment in the order of the enum: NotClassified, NotForeign, ExemptAsxListed, ExemptOther, Attributing,
    /// AttributingNoFdr.</summary>
    private static List<FundIncomeTreatment> Table(Func<FifTreatment, FundIncomeTreatment> rule) =>
        Enum.GetValues<FifTreatment>().Order().Select(rule).ToList();

    [Test]
    public void FridayOfTheExample_HasIncomeAndItsCredit()
    {
        var totals = FundIncomeRules.Totals(
        [
            new(Income, 33.81147541m), new(Income, 11.27049180m), new(Income, 4_050.00m, 1_050.00m, 0m), new(Income, 120.55m),
            new(Deduction, 30.09786301m), new(Deduction, 20.00000000m)
        ]);

        totals.ShouldBe(new FundIncomeTotals(4_215.63196721m, 50.09786301m, 0m, 1_050.00m, 0m, 0));
        (totals.NetAmount, totals.TaxableAmount, totals.Complete).ShouldBe((4_165.53410420m, 4_165.53410420m, true));
    }

    [Test]
    public void SaturdayOfTheExample_HasATaxLoss()
    {
        var totals = FundIncomeRules.Totals(
            [new(Income, 33.98786885m), new(Income, 11.37442623m), new(Deduction, 30.09342466m), new(Deduction, 20m)]);

        (totals.AssessableIncome, totals.Deductions, totals.TaxableAmount).ShouldBe((45.36229508m, 50.09342466m, -4.73112958m));
    }

    [Test]
    public void MondayOfTheExample_ShowsTheProceedsAndCountsThemNowhere()
    {
        var totals = FundIncomeRules.Totals(
        [
            new(Income, 33.98786885m), new(Income, 11.37442623m), new(NotIncome, 83_883.20m), new(Deduction, 30.11246575m), new(Deduction, 20m)
        ]);

        (totals.NotIncomeAmount, totals.AssessableIncome, totals.TaxableAmount).ShouldBe((83_883.20m, 45.36229508m, -4.75017067m));
    }

    /// <summary>R19: the foreign tax of a dividend that the periodic method covers is still a credit; an imputation credit is one
    /// only where the dividend is income.</summary>
    [Test]
    public void WednesdayOfTheExample_HasTheForeignTaxOfADividendThatIsNotIncome()
    {
        var totals = FundIncomeRules.Totals(
            [new(Income, 33.97868852m), new(NotIncome, 2_361.60m, 12.00m, 354.24m), new(Deduction, 30.06301370m), new(Deduction, 20m)]);

        totals.ShouldBe(new FundIncomeTotals(33.97868852m, 50.06301370m, 2_361.60m, 0m, 354.24m, 0));
        totals.TaxableAmount.ShouldBe(-16.08432518m);
    }

    [Test]
    public void ALineThatIsNotWorkedOut_IsCountedAsOne_AndItsCreditsAreLeftOut()
    {
        var totals = FundIncomeRules.Totals(
            [new(Income, 10m), new(NotWorkedOut, null, 5m, 7m), new(NotWorkedOut, null), new(Deduction, 4m)]);

        totals.ShouldBe(new FundIncomeTotals(10m, 4m, 0m, 0m, 0m, 2));
        (totals.TaxableAmount, totals.Complete).ShouldBe((6m, false));
    }

    [Test]
    public void ADayWithNoLine_IsCompleteAndNil()
    {
        var totals = FundIncomeRules.Totals([]);

        totals.ShouldBe(new FundIncomeTotals(0m, 0m, 0m, 0m, 0m, 0));
        totals.Complete.ShouldBeTrue();
    }

    /// <summary>The day of G Gold Ltd in Inland Revenue's guide IR860, page 38 (§11).</summary>
    [Test]
    public void TheDayOfTheGuide_HasANetAmountOf650() =>
        FundIncomeRules.Totals([new(Income, 100m), new(Income, 150m, 42m, 0m), new(Income, 400m)]).NetAmount.ShouldBe(650m);
}
