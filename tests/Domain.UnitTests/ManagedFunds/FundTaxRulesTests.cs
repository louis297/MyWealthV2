using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund tax R11, R13, R15 to R17 and R20 to R22 (docs/features/fund-tax.md), with the figures of its §1.1 and the examples of
/// Inland Revenue's guide IR860 that its §11 names.</summary>
public class FundTaxRulesTests
{
    private const decimal Price = 1.0420m;

    [TestCase("2028-03-31", 2028, 4, "2028-01-01", "2028-03-31")]
    [TestCase("2028-04-01", 2029, 1, "2028-04-01", "2028-06-30")]
    [TestCase("2027-12-31", 2028, 3, "2027-10-01", "2027-12-31")]
    [TestCase("2027-07-01", 2028, 2, "2027-07-01", "2027-09-30")]
    [TestCase("2028-02-29", 2028, 4, "2028-01-01", "2028-03-31")]
    public void AQuarter_IsThreeCalendarMonths_OfATaxYear(string day, int taxYear, int quarter, string from, string to) =>
        FundTaxRules.QuarterOf(DateOnly.Parse(day))
            .ShouldBe(new FundTaxPeriod(taxYear, quarter, DateOnly.Parse(from), DateOnly.Parse(to)));

    [Test]
    public void TheFirstQuarter_StartsOnTheDayOfTheSettings()
    {
        var from = new DateOnly(2027, 12, 29);

        FundTaxRules.QuarterOf(new DateOnly(2027, 12, 31), from)
            .ShouldBe(new FundTaxPeriod(2028, 3, from, new DateOnly(2027, 12, 31)));
        FundTaxRules.QuarterOf(new DateOnly(2028, 1, 1), from)
            .ShouldBe(new FundTaxPeriod(2028, 4, new DateOnly(2028, 1, 1), new DateOnly(2028, 3, 31)));
    }

    /// <summary>Fund-limits R25: the last quarter ends on the last PIE day, and the days of R30 are the ends of the months after
    /// it.</summary>
    [Test]
    public void TheLastQuarter_EndsOnTheLastPieDay()
    {
        var (from, to) = (new DateOnly(2027, 12, 29), new DateOnly(2028, 2, 10));

        FundTaxRules.QuarterOf(new DateOnly(2028, 1, 1), from, to).ShouldBe(new FundTaxPeriod(2028, 4, new DateOnly(2028, 1, 1), to));
        FundTaxRules.QuarterOf(from, from, to).ShouldBe(new FundTaxPeriod(2028, 3, from, new DateOnly(2027, 12, 31)));
        FundTaxRules.QuarterOf(from, from, from.AddDays(1)).ShouldBe(new FundTaxPeriod(2028, 3, from, from.AddDays(1)));
        (FundTaxRules.PaymentDueOn(to), FundTaxRules.AdjustmentDueOn(to)).ShouldBe((new DateOnly(2028, 3, 31), new DateOnly(2028, 4, 30)));
        (FundTaxRules.PaymentDueOn(new DateOnly(2028, 3, 31)), FundTaxRules.AdjustmentDueOn(new DateOnly(2028, 3, 31)))
            .ShouldBe((new DateOnly(2028, 4, 30), new DateOnly(2028, 5, 31)));
    }

    [TestCase(5_000, 400_000, 1_000_000, 2_000)]
    [TestCase(5_000, 120_000, 1_000_000, 600)]
    [TestCase(350, 80_000, 1_000_000, 28)]
    [TestCase(-800, 200_000, 1_000_000, -160)]
    [TestCase(300, 120_000, 800_000, 45)]
    [TestCase(400, 80_000, 800_000, 40)]
    [TestCase(0, 80_000, 800_000, 0)]
    public void AShare_OfADay(decimal figure, decimal units, decimal onIssue, decimal share) =>
        FundTaxRules.Share(figure, units, onIssue).ShouldBe(share);

    [Test]
    public void AShare_IsKeptTo8Decimals_AwayFromZero()
    {
        FundTaxRules.Share(100m, 1m, 3m).ShouldBe(33.33333333m);
        FundTaxRules.Share(200m, 1m, 3m).ShouldBe(66.66666667m);
        FundTaxRules.Share(-200m, 1m, 3m).ShouldBe(-66.66666667m);
    }

    [TestCase(1_830, 28, 512.40)]
    [TestCase(915, 17.5, 160.13)]
    [TestCase(549, 10.5, 57.65)]
    [TestCase(366, 0, 0)]
    [TestCase(840, 28, 235.20)]
    [TestCase(-915, 17.5, -160.13)]
    public void TheTax_IsTheRateTimesTheAmount_RoundedOnce(decimal amount, decimal rate, decimal tax) =>
        FundTaxRules.Tax(rate, amount).ShouldBe(tax);

    [Test]
    public void TheFiveLines_OfTheWorkedExample()
    {
        // A: foreign tax below the tax is used in full, then the imputation credits.
        var a = FundTaxRules.Work(28m, 1_830m, 0m, 200m, 140m, 3);
        a.ShouldBe(new FundTaxFigures(512.40m, 200m, 0m, 0m, 140m));
        a.NetTax.ShouldBe(172.40m);

        var b = FundTaxRules.Work(17.5m, 915m, 0m, 100m, 70m, 3);
        b.ShouldBe(new FundTaxFigures(160.13m, 100m, 0m, 0m, 70m));
        b.NetTax.ShouldBe(-9.87m);

        // C: foreign tax is used only up to the tax, and the imputation credits have no such limit.
        var c = FundTaxRules.Work(10.5m, 549m, 0m, 60m, 42m, 3);
        c.ShouldBe(new FundTaxFigures(57.65m, 57.65m, 2.35m, 0m, 42m));
        c.NetTax.ShouldBe(-42m);

        var d = FundTaxRules.Work(0m, 366m, 0m, 40m, 28m, 3);
        d.ShouldBe(new FundTaxFigures(0m, 0m, 0m, 0m, 0m));
        d.NetTax.ShouldBe(0m);

        var e = FundTaxRules.Work(28m, 840m, 0m, 0m, 70m, 3);
        e.ShouldBe(new FundTaxFigures(235.20m, 0m, 0m, 0m, 70m));
        e.NetTax.ShouldBe(165.20m);
    }

    [Test]
    public void ForeignTax_IsCarriedInsideTheTaxYear_AndThenLost()
    {
        // IR860, examples 1 and 2 of the foreign tax credits.
        var third = FundTaxRules.Work(17.5m, 100m, 0m, 30m, 0m, 3);
        third.ShouldBe(new FundTaxFigures(17.50m, 17.50m, 12.50m, 0m, 0m));

        var fourth = FundTaxRules.Work(17.5m, 100m, third.ForeignTaxCreditsCarriedForward, 15m, 0m, 4);
        fourth.ShouldBe(new FundTaxFigures(17.50m, 17.50m, 0m, 10m, 0m));
        fourth.NetTax.ShouldBe(0m);
    }

    [Test]
    public void ImputationCredits_AboveTheTax_AreGiven()
    {
        // IR860, the example of the imputation credits.
        FundTaxRules.Work(17.5m, 1_000m, 0m, 0m, 280m, 2).NetTax.ShouldBe(-105m);
    }

    [Test]
    public void ANetLoss_UsesNoForeignTax_AndGivesACredit()
    {
        var figures = FundTaxRules.Work(28m, -1_000m, 5m, 10m, 20m, 1);

        figures.ShouldBe(new FundTaxFigures(-280m, 0m, 15m, 0m, 20m));
        figures.NetTax.ShouldBe(-300m);
    }

    [TestCase(1)]
    [TestCase(4)]
    public void ARateOf0_UsesNoCredit_AndLosesWhatItBroughtForward(int quarter) =>
        FundTaxRules.Work(0m, 366m, 2.35m, 40m, 28m, quarter).ShouldBe(new FundTaxFigures(0m, 0m, 0m, 2.35m, 0m));

    [Test]
    public void TheTaxOfAFund_IsTheSumOverItsUnitHolders()
    {
        // IR860 page 31: five investors with 20 % each, three at 17.5 % and two at 28 %.
        decimal[] rates = [17.5m, 17.5m, 17.5m, 28m, 28m];
        var amount = FundTaxRules.Share(17_000m, 20m, 100m) + FundTaxRules.Share(-7_000m, 20m, 100m);

        rates.Sum(rate => FundTaxRules.Tax(rate, amount)).ShouldBe(2_170m);
    }

    [Test]
    public void ACreditOfAQuarter_IsTheSumOfItsDays_RoundedOnce()
    {
        FundTaxRules.Money(0.00333333m + 0.00333333m).ShouldBe(0.01m);
        FundTaxRules.Money(41.99500000m).ShouldBe(42.00m);
    }

    [Test]
    public void TheOutcomes_OfTheWorkedExample()
    {
        Decide(28m, 512.40m, 172.40m, 400_000m)
            .ShouldBe(new FundTaxDecision(FundTaxLineOutcome.UnitsCancelled, 28m, 165.4511m, 172.40m));
        Decide(17.5m, 160.13m, -9.87m, 200_000m)
            .ShouldBe(new FundTaxDecision(FundTaxLineOutcome.UnitsIssued, 17.5m, 9.4721m, -9.87m));
        Decide(10.5m, 57.65m, -42m, 120_000m)
            .ShouldBe(new FundTaxDecision(FundTaxLineOutcome.UnitsIssued, 10.5m, 40.3071m, -42m));
        Decide(0m, 0m, 0m, 80_000m)
            .ShouldBe(new FundTaxDecision(FundTaxLineOutcome.ZeroRated, 0m, 0m, 0m));
        Decide(28m, 235.20m, 165.20m, 0m)
            .ShouldBe(new FundTaxDecision(FundTaxLineOutcome.Exited, 0m, 0m, 0m));
        FundTaxRules.Value(400_000m, Price, 2).ShouldBe(416_800.00m);
    }

    [Test]
    public void AHoldingWorthTheTax_IsExiting_AndIsCancelledWhole()
    {
        // 100 units are worth 104.20.
        Decide(28m, 104.20m, 4.20m, 100m).ShouldBe(new FundTaxDecision(FundTaxLineOutcome.Exited, 0m, 100m, 104.20m));
        Decide(28m, 104.21m, 104.21m, 100m).ShouldBe(new FundTaxDecision(FundTaxLineOutcome.Exited, 0m, 100m, 104.20m));
        Decide(28m, 104.19m, 104.19m, 100m).Outcome.ShouldBe(FundTaxLineOutcome.UnitsCancelled);
    }

    [Test]
    public void ALoss_IsNoExit_UnlessNothingIsHeld()
    {
        Decide(28m, -280m, -280m, 100m).Outcome.ShouldBe(FundTaxLineOutcome.UnitsIssued);
        Decide(28m, -280m, -280m, 0m).ShouldBe(new FundTaxDecision(FundTaxLineOutcome.Exited, 0m, 0m, 0m));
    }

    [Test]
    public void AUnitHolderAt0_IsNotExiting_ThoughNothingIsHeld() =>
        Decide(0m, 0m, 0m, 0m).Outcome.ShouldBe(FundTaxLineOutcome.ZeroRated);

    [Test]
    public void ACreditBelowTheSmallestPartOfAUnit_IssuesNothing()
    {
        Decide(28m, 10m, 0m, 100m).ShouldBe(new FundTaxDecision(FundTaxLineOutcome.NothingToAdjust, 28m, 0m, 0m));
        FundTaxRules.Decide(28m, 10m, -0.40m, 100m, Price, unitDecimals: 0, moneyDecimals: 2)
            .ShouldBe(new FundTaxDecision(FundTaxLineOutcome.NothingToAdjust, 28m, 0m, -0.40m));
    }

    [Test]
    public void ACancellation_IsNeverMoreThanWhatIsHeld()
    {
        // 1.5 units are worth 1.56; 1.50 of tax rounds up to 2 whole units.
        FundTaxRules.UnitsToCancel(1.50m, Price, 0, 1.5m).ShouldBe(1.5m);
        FundTaxRules.UnitsToCancel(1.50m, Price, 0, 10m).ShouldBe(2m);
        FundTaxRules.UnitsToCancel(1.0420m, Price, 4, 10m).ShouldBe(1m);
        FundTaxRules.UnitsToIssue(-1.50m, Price, 0).ShouldBe(1m);
    }

    /// <summary>R8: 42 calendar days, and overdue on the day after them.</summary>
    [Test]
    public void AnIrdNumber_IsOverdueAfterSixWeeks_ForAResidentWhoGaveNone()
    {
        var became = new DateOnly(2027, 12, 20);
        FundTaxRules.IrdNumberDueBy(became).ShouldBe(new DateOnly(2028, 1, 31));

        bool IsOverdue(TaxResidency residency, bool held, DateOnly today) => FundTaxRules.IsIrdNumberOverdue(
            CustomerTaxProfile.Create(7, 90, residency, held, null, 4, FundTaxFixtures.At), became, today);

        IsOverdue(TaxResidency.NewZealand, false, new DateOnly(2028, 1, 31)).ShouldBeFalse();
        IsOverdue(TaxResidency.NewZealand, false, new DateOnly(2028, 2, 1)).ShouldBeTrue();
        IsOverdue(TaxResidency.NewZealand, true, new DateOnly(2028, 2, 1)).ShouldBeFalse();
        IsOverdue(TaxResidency.Overseas, false, new DateOnly(2028, 2, 1)).ShouldBeFalse();
        // Nothing saved reads as a resident who gave no number.
        FundTaxRules.IsIrdNumberOverdue(CustomerTaxProfile.NotProvided, became, new DateOnly(2028, 2, 1)).ShouldBeTrue();
    }

    private static FundTaxDecision Decide(decimal rate, decimal tax, decimal netTax, decimal held) =>
        FundTaxRules.Decide(rate, tax, netTax, held, Price, unitDecimals: 4, moneyDecimals: 2);
}
