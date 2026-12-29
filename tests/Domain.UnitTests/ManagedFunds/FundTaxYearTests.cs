using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundTaxFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund-tax-statements R3, R30 to R32 (docs/features/fund-tax-statements.md): the tax year of a fund, with the figures of
/// §1.1.</summary>
public class FundTaxYearTests
{
    private static readonly DateOnly EndOfMarch = new(2028, 3, 31);

    private static FundTaxQuarter WaitingFourthQuarter(bool complete = true) =>
        FundTaxQuarter.WorkOut(Attributed(EndOfMarch), FourthQuarter, complete, InputsOfTheFourthQuarter(), RunId, At);

    [Test]
    public void TheYearOfTheExample_IsTheSumOfItsSummaries()
    {
        var year = FundTaxYear.Of([AppliedFourthQuarter(), Applied()]);

        (year.TaxYear, year.From, year.To, year.Through, year.Final, year.Complete).ShouldBe((2028, Wednesday, EndOfMarch, EndOfMarch, true, true));
        year.Quarters.Select(quarter => quarter.Quarter).ShouldBe([3, 4]);
        year.Summaries.Select(summary => summary.AccountId).ShouldBe([A, B, C, D, E]);
        year.Summaries.ShouldAllBe(summary => summary.Final);
        year.CertificateCount.ShouldBe(5);
        (year.TotalIncome, year.TotalTaxCreditsUsed, year.TaxPaid).ShouldBe((12_500m, 2_025.62m, 510.43m));
        year.LowerRates.ShouldBe(new TaxAtLowerRates(915m, -9.87m, 170m));
        (year.ZeroRatedIncome, year.ZeroRatedForeignTaxCredits, year.ZeroRatedImputationCredits).ShouldBe((2_006.12m, 140.01m, 158.01m));
        year.ExitedInvestorsTaxPayment.ShouldBe(0m);
    }

    /// <summary>R9, R30: a quarter that waits is in the list of the quarters and in no figure.</summary>
    [TestCase(true)]
    [TestCase(false)]
    public void AYearWhoseLastQuarterWaits_IsNotFinal(bool complete)
    {
        var year = FundTaxYear.Of([Applied(), WaitingFourthQuarter(complete)]);

        (year.Final, year.Through, year.To, year.Complete).ShouldBe((false, Friday, EndOfMarch, true));
        year.Quarters.Select(quarter => quarter.Status)
            .ShouldBe([FundTaxQuarterStatus.Applied, complete ? FundTaxQuarterStatus.Ready : FundTaxQuarterStatus.Held]);
        (year.CertificateCount, year.TotalIncome, year.TaxPaid).ShouldBe((5, 4_500m, 120.53m));
        year.LowerRates.ShouldBe(new TaxAtLowerRates(0m, 0m, 0m));
        year.Summaries.ShouldAllBe(summary => !summary.Final && summary.Through == Friday);
    }

    [Test]
    public void AYearWithNoAppliedQuarter_HasNoFigure()
    {
        var year = FundTaxYear.Of([WorkedOut()]);

        (year.Final, year.Through, year.CertificateCount, year.TotalIncome, year.TaxPaid).ShouldBe((false, null, 0, 0m, 0m));
        (year.From, year.To).ShouldBe((Wednesday, EndOfMarch));
    }

    /// <summary>R3: only the quarter to 31 March makes a year final.</summary>
    [Test]
    public void AYear_IsFinal_WhenItsFourthQuarterIsApplied()
    {
        FundTaxYear.IsFinal([Applied()]).ShouldBeFalse();
        FundTaxYear.IsFinal([Applied(), WaitingFourthQuarter()]).ShouldBeFalse();
        FundTaxYear.IsFinal([Applied(), AppliedFourthQuarter()]).ShouldBeTrue();
        FundTaxYear.IsFinal([]).ShouldBeFalse();
    }

    /// <summary>Fund-limits R25: the quarter of the last PIE day is the last of the fund, and the year is final with it.</summary>
    [Test]
    public void AYear_IsFinal_WhenTheQuarterOfTheLastPieDayIsApplied()
    {
        FundTaxYear.IsFinal([Applied()], Friday).ShouldBeTrue();
        FundTaxYear.IsFinal([WorkedOut()], Friday).ShouldBeFalse();
        FundTaxYear.IsFinal([Applied()], Friday.AddDays(9)).ShouldBeFalse();
        FundTaxYear.IsFinal([], Friday).ShouldBeFalse();
        FundTaxYear.IsFinal([Applied(), AppliedFourthQuarter()], EndOfMarch.AddDays(20)).ShouldBeTrue();

        var year = FundTaxYear.Of([Applied()], Friday);

        (year.Final, year.Through, year.To).ShouldBe((true, Friday, EndOfMarch));
        year.Summaries.ShouldAllBe(summary => summary.Final);
    }

    /// <summary>R31: a quarter that was held and released.</summary>
    [Test]
    public void AYearWithAReleasedQuarter_IsNotComplete()
    {
        var released = Applied(Quarter, Inputs(), UnitsWithE.Where(row => row.Key != E).ToDictionary(), complete: false);

        FundTaxYear.Of([released, AppliedFourthQuarter()]).Complete.ShouldBeFalse();
    }

    /// <summary>R32: 15 May and 31 May after the tax year.</summary>
    [Test]
    public void TheDaysTheActNames()
    {
        var year = FundTaxYear.Of([Applied()]);

        (year.InformationDueOn, year.StatementsDueOn).ShouldBe((new DateOnly(2028, 5, 15), new DateOnly(2028, 5, 31)));
    }

    [Test]
    public void QuartersOfTwoYears_OrNone_AreRefused()
    {
        var next = Applied(new FundTaxPeriod(2029, 1, new(2028, 4, 1), new(2028, 6, 30)), [], new Dictionary<int, decimal>());

        Should.Throw<DomainException>(() => FundTaxYear.Of([]));
        Should.Throw<DomainException>(() => FundTaxYear.Of([Applied(), next]));
    }

    /// <summary>R30: the tax paid of the year is what the fund owed for its quarters, less what was cancelled whole.</summary>
    [Test]
    public void TheTaxPaid_IsTheTaxOfItsQuarters() =>
        FundTaxYear.Of([Applied(), AppliedFourthQuarter()]).TaxPaid.ShouldBe(Applied().TaxPayable!.Value + AppliedFourthQuarter().TaxPayable!.Value);
}
