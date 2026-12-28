using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundTaxFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund-tax-statements R27 to R29, R31 and R32 (docs/features/fund-tax-statements.md): the figures of a quarter under the names
/// of Inland Revenue's periodic return, with those of §1.1.</summary>
public class QuarterReturnFiguresTests
{
    private const decimal ThirdAssets = 833_741.18m;
    private const decimal FourthAssets = 840_102.36m;

    private static readonly FundTaxPeriod Second = new(2028, 2, new DateOnly(2027, 7, 1), new DateOnly(2027, 9, 30));

    private static QuarterReturnFigures Of(
        FundTaxQuarter quarter, IReadOnlyList<FundIncome> incomes, IReadOnlyDictionary<int, decimal> units, decimal assets) =>
        QuarterReturnFigures.From(quarter, incomes, [.. incomes.Select(income => FundAttribution.From(income, units, RunId, At))], assets);

    private static QuarterReturnFigures Third() => Of(Applied(), IncomesOfTheThirdQuarter(), UnitsWithE, ThirdAssets);

    private static QuarterReturnFigures Fourth() =>
        Of(AppliedFourthQuarter(), IncomesOfTheFourthQuarter(), UnitsAfterTheThirdQuarter, FourthAssets);

    [Test]
    public void TheThirdQuarter_OfTheExample()
    {
        var figures = Third();

        (figures.PeriodEnd, figures.TotalInvestmentAssetValue).ShouldBe((Friday, ThirdAssets));
        (figures.GrossIncome, figures.DeductibleExpenses, figures.NetIncome, figures.CombinedIncome).ShouldBe((5_410.03m, 910.03m, 4_500m, 4_500m));
        (figures.TaxableIncome, figures.TaxableLoss, figures.TotalIncomeToAttribute, figures.TotalLossToAttribute).ShouldBe((4_500m, 0m, 4_500m, 0m));
        (figures.IncomeNotAttributed, figures.UnattributedAmount, figures.IncomeOfExitedInvestors).ShouldBe((0m, 0m, 840m));
        (figures.Zero, figures.Low, figures.Mid, figures.Top).ShouldBe(
            (new AttributedAtRate(1_206m, 0m), new AttributedAtRate(549m, 0m), new AttributedAtRate(915m, 0m), new AttributedAtRate(1_830m, 0m)));
        (figures.TaxLiability, figures.ExitedInvestorsTaxPayment, figures.NetTaxLiability).ShouldBe((120.53m, 0m, 120.53m));
        (figures.ForeignTaxCredit, figures.ImputationCredit).ShouldBe((357.65m, 252m));
        (figures.Complete, figures.ReturnDueOn).ShouldBe((true, new DateOnly(2028, 1, 31)));
        figures.IncompleteDays.ShouldBeEmpty();
    }

    [Test]
    public void TheFourthQuarter_OfTheExample()
    {
        var figures = Fourth();

        (figures.PeriodEnd, figures.TotalInvestmentAssetValue).ShouldBe((new DateOnly(2028, 3, 31), FourthAssets));
        (figures.GrossIncome, figures.DeductibleExpenses, figures.NetIncome, figures.CombinedIncome).ShouldBe((10_513.42m, 2_513.42m, 8_000m, 8_000m));
        (figures.TaxableIncome, figures.TaxableLoss).ShouldBe((8_000m, 0m));
        (figures.IncomeNotAttributed, figures.UnattributedAmount, figures.IncomeOfExitedInvestors).ShouldBe((0m, -0.00000001m, 0m));
        (figures.Zero, figures.Low, figures.Mid, figures.Top).ShouldBe(
            (new AttributedAtRate(800.12m, 0m), new AttributedAtRate(1_200.58m, 0m), new AttributedAtRate(0m, 0m), new AttributedAtRate(5_999.30m, 0m)));
        (figures.TaxLiability, figures.NetTaxLiability, figures.ForeignTaxCredit, figures.ImputationCredit).ShouldBe((389.90m, 389.90m, 875.98m, 539.99m));
        figures.ReturnDueOn.ShouldBe(new DateOnly(2028, 4, 30));
    }

    /// <summary>R28: position 33 is the tax payable of the quarter; 31 is the tax of the taxed lines less 34 and 36.</summary>
    [Test]
    public void WhatAddsUp_AddsUp()
    {
        foreach (var (figures, quarter) in new[] { (Third(), Applied()), (Fourth(), AppliedFourthQuarter()) })
        {
            figures.NetTaxLiability.ShouldBe(quarter.TaxPayable!.Value);
            quarter.Lines.Where(line => TaxLineKinds.Of(line.Outcome!.Value) == TaxLineKind.Taxed).Sum(line => line.Tax)
                .ShouldBe(figures.TaxLiability + figures.ForeignTaxCredit + figures.ImputationCredit);
        }
    }

    /// <summary>R27: a loss has a position of its own beside the income of each rate.</summary>
    [Test]
    public void ALossInEachRate_IsInItsOwnPosition()
    {
        FundTaxLineInput[] inputs =
        [
            new(A, 1, Rate(28m), -100m, 0m, 0m, 0m), new(B, 2, Rate(17.5m), -200m, 0m, 0m, 0m), new(C, 3, Rate(10.5m), -300m, 0m, 0m, 0m),
            new(D, 4, Rate(0m), -400m, 0m, 0m, 0m), new(E, 5, Rate(28m), 50m, 0m, 0m, 0m)
        ];

        var figures = Of(Applied(Second, inputs, UnitsWithE), [Income(Second.To, -950m, deductions: 1_000m)], UnitsWithE, 1m);

        (figures.Zero, figures.Low, figures.Mid, figures.Top).ShouldBe(
            (new AttributedAtRate(0m, 400m), new AttributedAtRate(0m, 300m), new AttributedAtRate(0m, 200m), new AttributedAtRate(50m, 100m)));
        (figures.TotalIncomeToAttribute, figures.TotalLossToAttribute, figures.TaxableIncome, figures.TaxableLoss).ShouldBe((50m, 1_000m, 50m, 1_000m));
        (figures.GrossIncome, figures.DeductibleExpenses, figures.CombinedIncome).ShouldBe((50m, 1_000m, -950m));
        figures.NetTaxLiability.ShouldBe(-28m - 35m - 31.50m + 14m);
    }

    /// <summary>R27: who left with units still held paid their value as tax, and their income is at the rate 0 whatever rate the line was
    /// worked out at.</summary>
    [Test]
    public void AResidualHolding_IsATaxPaymentOfWhoLeft()
    {
        FundTaxLineInput[] inputs = [new(A, 1, Rate(28m), 1_000m, 0m, 0m, 0m), new(E, 5, Rate(28m), 500m, 7m, 0m, 0m)];

        var figures = Of(
            Applied(Second, inputs, new Dictionary<int, decimal> { [A] = 400_000m, [E] = 10m }), [Income(Second.To, 1_500m, 7m)], UnitsWithE, 1m);

        (figures.IncomeOfExitedInvestors, figures.Zero, figures.Top).ShouldBe((500m, new AttributedAtRate(500m, 0m), new AttributedAtRate(1_000m, 0m)));
        (figures.TaxLiability, figures.ExitedInvestorsTaxPayment, figures.NetTaxLiability, figures.ImputationCredit).ShouldBe((280m, 10.42m, 290.42m, 0m));
    }

    /// <summary>R29: a day on which nobody held a unit; the platform works out no tax on it.</summary>
    [Test]
    public void AnIncomeOfNobody_IsShown_AndNotTaxed()
    {
        var quarter = Applied(Second, [], new Dictionary<int, decimal>());

        var figures = Of(quarter, [Income(Second.To, 75.004m), Income(Second.To.AddDays(-1), 25.001m)], new Dictionary<int, decimal>(), 0m);

        (figures.IncomeNotAttributed, figures.UnattributedAmount, figures.CombinedIncome).ShouldBe((100.01m, 100.005m, 100.01m));
        (figures.TaxableIncome, figures.TaxLiability, figures.NetTaxLiability).ShouldBe((0m, 0m, 0m));
    }

    /// <summary>R28: the income of the fund is rounded once and that of its unit holders line by line; the cent between them is left.</summary>
    [Test]
    public void ADifferenceOfACent_IsLeft()
    {
        FundTaxLineInput[] inputs = [new(A, 1, Rate(28m), 10.005m, 0m, 0m, 0m), new(B, 2, Rate(28m), 10.005m, 0m, 0m, 0m)];

        var figures = Of(Applied(Second, inputs, UnitsWithE), [Income(Second.To, 20.01m)], new Dictionary<int, decimal> { [A] = 1m, [B] = 1m }, 0m);

        (figures.CombinedIncome, figures.TaxableIncome - figures.TaxableLoss + figures.IncomeNotAttributed).ShouldBe((20.01m, 20.02m));
    }

    /// <summary>R31: a quarter that was held and released gives the days that left something out.</summary>
    [Test]
    public void AReleasedQuarter_NamesItsIncompleteDays()
    {
        var quarter = Applied(Quarter, Inputs(), UnitsWithE.Where(row => row.Key != E).ToDictionary(), complete: false);
        IReadOnlyList<FundIncome> incomes = [Income(Friday, 300m, complete: false), Income(Wednesday, 5_000m, complete: false), Income(Wednesday.AddDays(1), -800m)];

        var figures = Of(quarter, incomes, UnitsWithE, ThirdAssets);

        figures.Complete.ShouldBeFalse();
        figures.IncompleteDays.ShouldBe([Wednesday, Friday]);
    }

    /// <summary>R27: the outcomes of a quarter that is not applied are not known; and the days are those of the quarter.</summary>
    [Test]
    public void AQuarterThatIsNotApplied_AndADayOfAnother_AreRefused()
    {
        Should.Throw<DomainException>(() => Of(WorkedOut(), IncomesOfTheThirdQuarter(), UnitsWithE, ThirdAssets));
        Should.Throw<DomainException>(() => Of(Applied(), IncomesOfTheFourthQuarter(), UnitsWithE, ThirdAssets));
    }
}
