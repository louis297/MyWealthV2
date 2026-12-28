using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundTaxFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund-tax-statements R3, R9 to R11 and R14 (docs/features/fund-tax-statements.md): the tax lines of one Account in one fund
/// for one tax year, summed, with the figures of §1.1.</summary>
public class UnitHolderTaxSummaryTests
{
    private static readonly FundTaxPeriod First = new(2028, 1, new DateOnly(2027, 4, 1), new DateOnly(2027, 6, 30));
    private static readonly FundTaxPeriod Second = new(2028, 2, new DateOnly(2027, 7, 1), new DateOnly(2027, 9, 30));
    private static readonly IReadOnlyDictionary<int, decimal> Held = new Dictionary<int, decimal> { [A] = 400_000m };

    private static UnitHolderTaxSummary Of(int account, bool final = true, params FundTaxQuarter[] quarters) =>
        UnitHolderTaxSummary.From([.. quarters.SelectMany(quarter => quarter.Lines).Where(line => line.AccountId == account)], final);

    private static UnitHolderTaxSummary OfTheYear(int account) => Of(account, true, AppliedFourthQuarter(), Applied());

    /// <summary>A quarter with one line of A.</summary>
    private static FundTaxQuarter One(
        FundTaxPeriod period, decimal rate, decimal attributed, decimal imputation = 0m, decimal foreignTax = 0m, decimal held = 400_000m) =>
        Applied(period, [new(A, 1, Rate(rate), attributed, imputation, foreignTax, 0m)], new Dictionary<int, decimal> { [A] = held });

    [TestCase(FundTaxLineOutcome.UnitsCancelled, TaxLineKind.Taxed)]
    [TestCase(FundTaxLineOutcome.UnitsIssued, TaxLineKind.Taxed)]
    [TestCase(FundTaxLineOutcome.NothingToAdjust, TaxLineKind.Taxed)]
    [TestCase(FundTaxLineOutcome.ZeroRated, TaxLineKind.ZeroRated)]
    [TestCase(FundTaxLineOutcome.Exited, TaxLineKind.ZeroRated)]
    public void ALine_IsTaxedOrZeroRated_ByItsOutcome(FundTaxLineOutcome outcome, TaxLineKind kind) => TaxLineKinds.Of(outcome).ShouldBe(kind);

    /// <summary>§1.1: the five summaries, to the cent.</summary>
    [TestCase(A, 5_828.92, 1_632.10, 699.87, 439.92, 1_139.79, 492.31, 0.00)]
    [TestCase(B, 2_915.38, 720.24, 350.05, 220.03, 570.08, 150.16, 0.00)]
    [TestCase(C, 1_749.58, 183.71, 183.71, 132.04, 315.75, -132.04, 26.36)]
    [TestCase(D, 1_166.12, 0.00, 0.00, 0.00, 0.00, 0.00, 0.00)]
    [TestCase(E, 840.00, 0.00, 0.00, 0.00, 0.00, 0.00, 0.00)]
    public void TheTaxedFigures_OfTheExample(
        int account, decimal income, decimal tax, decimal foreignTax, decimal imputation, decimal credits, decimal net, decimal notUsed)
    {
        var summary = OfTheYear(account);

        summary.AttributedIncome.ShouldBe(income);
        (summary.GrossTax, summary.ForeignTaxCreditsUsed, summary.ImputationCreditsUsed).ShouldBe((tax, foreignTax, imputation));
        (summary.CreditsUsed, summary.NetTax, summary.ForeignTaxCreditsNotUsed).ShouldBe((credits, net, notUsed));
    }

    /// <summary>§1.1: E is exited, and the tax of 235.20 and the credit of 70.00 on the stored line are no tax and no credit used.</summary>
    [TestCase(A, 0.00, 0.00, 0.00, 470.1273, 0)]
    [TestCase(B, 0.00, 0.00, 0.00, 152.4096, 9.4721)]
    [TestCase(C, 0.00, 0.00, 0.00, 0, 126.0594)]
    [TestCase(D, 1_166.12, 140.01, 88.01, 0, 0)]
    [TestCase(E, 840.00, 0.00, 70.00, 0, 0)]
    public void TheZeroRatedFigures_AndTheUnits_OfTheExample(
        int account, decimal income, decimal foreignTax, decimal imputation, decimal cancelled, decimal issued)
    {
        var summary = OfTheYear(account);

        (summary.ZeroRatedIncome, summary.ZeroRatedForeignTaxCredits, summary.ZeroRatedImputationCredits).ShouldBe((income, foreignTax, imputation));
        (summary.ExitPayment, summary.UnitsCancelled, summary.UnitsIssued).ShouldBe((0m, cancelled, issued));
    }

    [TestCase(A, 28, false)]
    [TestCase(B, 28, true)]
    [TestCase(C, 10.5, false)]
    [TestCase(D, 0, false)]
    [TestCase(E, 0, false)]
    public void TheRate_IsThatOfTheLatestTaxedLine(int account, decimal rate, bool changed)
    {
        var summary = OfTheYear(account);

        (summary.RateAtYearEnd, summary.RateChanged).ShouldBe((rate, changed));
    }

    [Test]
    public void TheLinesAtEachRate_AndAtTheLowerOne_AreShownApart()
    {
        var b = OfTheYear(B);

        b.ByRate.ShouldBe([new TaxAtRate(17.5m, 915m, 160.13m, 170m, -9.87m), new TaxAtRate(28m, 2_000.38m, 560.11m, 400.08m, 160.03m)]);
        b.LowerRates.ShouldBe(new TaxAtLowerRates(915m, -9.87m, 170m));
        OfTheYear(A).LowerRates.ShouldBeNull();
        OfTheYear(A).ByRate.ShouldHaveSingleItem().RatePercent.ShouldBe(28m);
        OfTheYear(D).ByRate.ShouldBeEmpty();
        OfTheYear(D).LowerRates.ShouldBeNull();
    }

    /// <summary>R11: the lower rates are those below the highest, and their credits are those attributed, used or not.</summary>
    [Test]
    public void OfThreeRates_TheTwoBelowTheHighest_AreTheLowerOnes()
    {
        var summary = Of(A, true, One(First, 10.5m, 1_000m, foreignTax: 200m), One(Second, 28m, 1_000m), One(Quarter, 17.5m, 1_000m, imputation: 10m));

        summary.ByRate.Select(rate => rate.RatePercent).ShouldBe([10.5m, 17.5m, 28m]);
        summary.LowerRates.ShouldBe(new TaxAtLowerRates(2_000m, 165m, 210m));
        (summary.RateAtYearEnd, summary.RateChanged).ShouldBe((17.5m, true));
        (summary.ForeignTaxCreditsUsed, summary.ForeignTaxCreditsNotUsed).ShouldBe((105m, 95m));
    }

    /// <summary>R11: a rate of 0% that a trust notified counts as a change and is no lower rate.</summary>
    [Test]
    public void AZeroRateAndOneOther_IsAChange_AndNoLowerRate()
    {
        var summary = Of(A, true, One(Second, 28m, 1_000m), One(Quarter, 0m, 500m, imputation: 5m));

        (summary.RateAtYearEnd, summary.RateChanged, summary.LowerRates).ShouldBe((28m, true, null));
        (summary.AttributedIncome, summary.ZeroRatedIncome, summary.GrossTax, summary.NetTax).ShouldBe((1_500m, 500m, 280m, 280m));
        summary.ZeroRatedImputationCredits.ShouldBe(5m);
    }

    /// <summary>R10, R11: the units of a residual holding are cancelled and their value is no tax of the summary; the rate that the line
    /// was worked out at is no change of rate.</summary>
    [Test]
    public void AResidualHolding_IsAnExitPayment()
    {
        var summary = Of(A, true, One(Second, 17.5m, 1_000m), One(Quarter, 28m, 500m, imputation: 5m, held: 10m));

        (summary.ExitPayment, summary.UnitsCancelled).ShouldBe((10.42m, 167.9463m + 10m));
        (summary.GrossTax, summary.NetTax, summary.ImputationCreditsUsed).ShouldBe((175m, 175m, 0m));
        (summary.ZeroRatedIncome, summary.ZeroRatedImputationCredits).ShouldBe((500m, 5m));
        (summary.RateAtYearEnd, summary.RateChanged).ShouldBe((17.5m, false));
    }

    /// <summary>R10: each line is rounded, half away from zero, and then summed; a loss is below 0.</summary>
    [Test]
    public void TheAmounts_AreRoundedLineByLine()
    {
        Of(A, true, One(First, 28m, 100.005m), One(Second, 28m, 100.005m)).AttributedIncome.ShouldBe(200.02m);
        var loss = Of(A, true, One(First, 28m, -100.005m));
        (loss.AttributedIncome, loss.GrossTax, loss.NetTax).ShouldBe((-100.01m, -28m, -28m));
    }

    [Test]
    public void AYearThatIsNotFinal_IsTheYearSoFar()
    {
        var soFar = Of(B, final: false, Applied());
        (soFar.Final, soFar.Through, soFar.AttributedIncome, soFar.RateAtYearEnd, soFar.RateChanged).ShouldBe((false, Friday, 915m, 17.5m, false));

        var year = OfTheYear(B);
        (year.Final, year.Through).ShouldBe((true, new DateOnly(2028, 3, 31)));
        (year.ManagedFundId, year.AccountId, year.CustomerUserId, year.TaxYear).ShouldBe((DealingFixtures.FundId, B, 2, 2028));
        year.Lines.Select(line => line.FundTaxQuarter.Quarter).ShouldBe([3, 4]);
    }

    /// <summary>R9: the lines of one Account in one tax year, of quarters that are applied.</summary>
    [Test]
    public void OtherLines_AreRefused()
    {
        var quarter = Applied();
        Should.Throw<DomainException>(() => UnitHolderTaxSummary.From([], true));
        Should.Throw<DomainException>(() => UnitHolderTaxSummary.From(quarter.Lines, true));
        Should.Throw<DomainException>(() => Of(A, true, WorkedOut()));
        Should.Throw<DomainException>(() => Of(A, true, quarter, One(new FundTaxPeriod(2029, 1, new(2028, 4, 1), new(2028, 6, 30)), 28m, 1m)));
    }

    /// <summary>§1.1: the five add up to the taxable amount of the two quarters.</summary>
    [Test]
    public void TheIncomeOfEveryUnitHolder_AddsUpToThatOfTheFund() =>
        new[] { A, B, C, D, E }.Sum(account => OfTheYear(account).AttributedIncome).ShouldBe(12_500m);

    /// <summary>R11: the code the Customer pays in with, and the tax year.</summary>
    [Test]
    public void TheCertificateReference_IsTheDepositReferenceWithTheTaxYear()
    {
        DepositReference.TryParse("K7M3Q9PXB", out var reference).ShouldBeTrue();

        CertificateReference.Of(reference!, 2028).ShouldBe("K7M3Q9PXB-2028");
    }
}
