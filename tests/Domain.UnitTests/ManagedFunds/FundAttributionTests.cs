using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundTaxFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund tax R10 to R12 (docs/features/fund-tax.md): the income of a day, shared by the units of the day before.</summary>
public class FundAttributionTests
{
    [Test]
    public void ADay_IsSharedByTheUnitsOfEachAccount()
    {
        var attribution = FundAttribution.From(Income(Wednesday, 5_000m, imputation: 350m), UnitsWithE, RunId, At);

        (attribution.TenantId, attribution.ManagedFundId, attribution.Date).ShouldBe((DealingFixtures.TenantId, DealingFixtures.FundId, Wednesday));
        (attribution.TaxYear, attribution.UnitsOnIssue, attribution.LineCount).ShouldBe((2028, 1_000_000m, 5));
        (attribution.TaxableAmount, attribution.ImputationCredits, attribution.ForeignTaxCredits).ShouldBe((5_000m, 350m, 0m));
        (attribution.AttributedAmount, attribution.UnattributedAmount).ShouldBe((5_000m, 0m));
        (attribution.Complete, attribution.ValuationRunId, attribution.AttributedAt).ShouldBe((true, RunId, At));
        attribution.Lines.Select(line => (line.AccountId, line.Units, line.Amount, line.ImputationCredit, line.ForeignTaxCredit)).ShouldBe(
        [
            (A, 400_000m, 2_000m, 140m, 0m), (B, 200_000m, 1_000m, 70m, 0m), (C, 120_000m, 600m, 42m, 0m),
            (D, 80_000m, 400m, 28m, 0m), (E, 200_000m, 1_000m, 70m, 0m)
        ]);
        attribution.Lines.ShouldAllBe(line => line.TenantId == DealingFixtures.TenantId);
    }

    [Test]
    public void ALoss_IsSharedAsIncomeIs()
    {
        var attribution = FundAttribution.From(Income(Wednesday.AddDays(1), -800m), UnitsWithE, RunId, At);

        attribution.Lines.Select(line => line.Amount).ShouldBe([-320m, -160m, -96m, -64m, -160m]);
        attribution.AttributedAmount.ShouldBe(-800m);
    }

    [Test]
    public void AnAccountWithNoUnit_HasNoLine()
    {
        var units = new Dictionary<int, decimal>(UnitsWithE) { [E] = 0m };

        var attribution = FundAttribution.From(Income(Friday, 300m, foreignTax: 400m), units, RunId, At);

        attribution.UnitsOnIssue.ShouldBe(800_000m);
        attribution.Lines.Select(line => (line.AccountId, line.Amount, line.ForeignTaxCredit)).ShouldBe(
            [(A, 150m, 200m), (B, 75m, 100m), (C, 45m, 60m), (D, 30m, 40m)]);
    }

    [Test]
    public void WhatTheRoundingLeaves_IsNobodys()
    {
        var units = new Dictionary<int, decimal> { [A] = 1m, [B] = 1m, [C] = 1m };

        var attribution = FundAttribution.From(Income(Wednesday, 100m), units, RunId, At);

        attribution.Lines.ShouldAllBe(line => line.Amount == 33.33333333m);
        (attribution.AttributedAmount, attribution.UnattributedAmount).ShouldBe((99.99999999m, 0.00000001m));
    }

    [Test]
    public void ADayWithNoUnitOnIssue_IsNobodys()
    {
        var attribution = FundAttribution.From(Income(Wednesday, 5_000m, 350m), new Dictionary<int, decimal>(), RunId, At);

        attribution.Lines.ShouldBeEmpty();
        (attribution.UnitsOnIssue, attribution.LineCount).ShouldBe((0m, 0));
        (attribution.TaxableAmount, attribution.AttributedAmount, attribution.UnattributedAmount).ShouldBe((5_000m, 0m, 5_000m));
    }

    [Test]
    public void AnIncompleteDay_IsMarked() =>
        FundAttribution.From(Income(Wednesday, 10m, complete: false), UnitsWithE, RunId, At).Complete.ShouldBeFalse();

    [Test]
    public void UnitsBelow0_AreRefused() =>
        Should.Throw<DomainException>(() =>
            FundAttribution.From(Income(Wednesday, 10m), new Dictionary<int, decimal> { [A] = 5m, [B] = -1m }, RunId, At));
}
