using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundTaxFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund tax R27 (docs/features/fund-tax.md): the tax of an applied quarter in a fund valuation, until it is paid.</summary>
public class FundTaxValuationLineTests
{
    [Test]
    public void WhatTheFundOwes_IsALiability_CountedWithNoRate()
    {
        var quarter = Applied();
        quarter.Id = 61;

        var line = FundValuationLine.ForTax(quarter, 0m, 12, "NZD").ShouldNotBeNull();

        (line.TenantId, line.Kind, line.Side, line.AccountId, line.FundTaxQuarterId)
            .ShouldBe((quarter.TenantId, FundValuationLineKind.TaxPayable, FundValuationLineSide.Liability, 12, 61));
        (line.Currency, line.Amount, line.Status, line.FxRate, line.Value).ShouldBe(("NZD", 120.53m, FundValuationLineStatus.Counted, null, 120.53m));
    }

    [Test]
    public void WhatTheFundIsOwed_IsAnAsset()
    {
        var line = FundValuationLine.ForTax(AppliedCredits(), 0m, 12, "NZD").ShouldNotBeNull();

        (line.Kind, line.Side, line.Amount, line.Value)
            .ShouldBe((FundValuationLineKind.TaxReceivable, FundValuationLineSide.Asset, 51.87m, 51.87m));
    }

    /// <summary>What is settled and booked is not owed any more.</summary>
    [Test]
    public void AQuarterThatIsSettledInPart_HasALineOfTheRest()
    {
        FundValuationLine.ForTax(Applied(), 100m, 12, "NZD").ShouldNotBeNull().Amount.ShouldBe(20.53m);
        FundValuationLine.ForTax(AppliedCredits(), 50m, 12, "NZD").ShouldNotBeNull().Amount.ShouldBe(1.87m);
        FundValuationLine.ForTax(Applied(), 120.53m, 12, "NZD").ShouldBeNull();
        Should.Throw<DomainException>(() => FundValuationLine.ForTax(Applied(), 120.54m, 12, "NZD"));
    }

    [Test]
    public void AQuarterWithNothingToPay_HasNoLine()
    {
        Should.Throw<DomainException>(() => FundValuationLine.ForTax(WithOutcomes(), 0m, 12, "NZD"))
            .Message.ShouldBe("Tax is owed for a quarter that is applied and has an amount to pay.");
        var empty = WorkedOut(inputs: []);
        empty.MarkApplied(Monday, Price, RunId, At);
        Should.Throw<DomainException>(() => FundValuationLine.ForTax(empty, 0m, 12, "NZD"));
    }
}
