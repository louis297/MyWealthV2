using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.PricingErrorFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund tax R33 (docs/features/fund-tax.md): units that tax cancelled or issued at a wrong price are deals of the pricing
/// error, beside the instructions of the day. The day is the Tuesday of fund-pricing-errors §1.1: 1.1059 where 1.1005 is
/// right.</summary>
public class PricingErrorTaxDealTests
{
    private const decimal Wrong = 1.1059m;
    private static readonly FundTaxPeriod Quarter = new(2027, 4, new DateOnly(2027, 1, 1), new DateOnly(2027, 3, 31));

    /// <summary>The tax of the quarter to 31 March, applied on <paramref name="day"/>: 172.40 of Sam, a credit of 42.00 to Jordan, and
    /// nothing for Riley, whose rate is 0. With <paramref name="samHolds"/>, Sam has those units and the same tax with no
    /// credits.</summary>
    private static List<FundTaxLine> TaxLines(DateOnly? day = null, decimal? samHolds = null)
    {
        var quarter = FundTaxQuarter.WorkOut(
            FundTaxFixtures.Attributed(Quarter.To), Quarter, complete: true,
            [
                samHolds is null
                    ? new(Sam, 1, FundTaxFixtures.Rate(28m), 1_830m, 140m, 200m, 0m)
                    : new(Sam, 1, FundTaxFixtures.Rate(28m), 615.71m, 0m, 0m, 0m),
                new(Jordan, 2, FundTaxFixtures.Rate(10.5m), 549m, 42m, 60m, 0m),
                new(Riley, 3, FundTaxFixtures.Rate(0m), 366m, 28m, 40m, 0m)
            ],
            RunId, Now);
        foreach (var line in quarter.Lines)
        {
            line.Id = 700 + line.AccountId;
            var held = line.AccountId == Sam ? samHolds ?? 60_000m : 60_000m;
            line.Apply(held, Wrong, 4, 2, line.AccountId == Riley ? null : 900 + line.AccountId, Now);
        }

        quarter.MarkApplied(day ?? Tuesday, Wrong, RunId, Now);
        return [.. quarter.Lines];
    }

    private static PricingError DraftOf(params WorkedDeal[] deals)
    {
        var fund = Fund();
        return Draft(fund, working: new PricingErrorWorking([TuesdayOf(fund) with { Deals = deals }], 0m, 4, 2));
    }

    [Test]
    public void UnitsCancelledForTax_AreWorkedOutAgain_ForTheSameTax()
    {
        var error = DraftOf(new WorkedDeal(TaxLines()[0]));

        var deal = error.Deals.ShouldHaveSingleItem();
        (deal.Kind, deal.DealingInstructionId, deal.FundTaxLineId, deal.HeldBefore)
            .ShouldBe((PricingErrorDealKind.TaxCancellation, null, 700 + Sam, 60_000m));
        (deal.Units, deal.Amount, deal.CorrectUnits, deal.CorrectAmount).ShouldBe((155.8912m, 172.40m, 156.6561m, 172.40m));
        // Fewer units went than should have, so the unit holder gained.
        (deal.UnitsShort, deal.CashShort, deal.Loss).ShouldBe((-0.7649m, 0m, -0.84m));
        error.Lines.ShouldHaveSingleItem().Position.ShouldBe(CompensationPosition.Advantaged);
    }

    [Test]
    public void UnitsIssuedForACredit_AreWorkedOutAgain_ForTheSameCredit()
    {
        var error = DraftOf(new WorkedDeal(TaxLines()[1]));

        var deal = error.Deals.ShouldHaveSingleItem();
        (deal.Kind, deal.DealingInstructionId, deal.FundTaxLineId).ShouldBe((PricingErrorDealKind.TaxIssue, null, 700 + Jordan));
        (deal.Units, deal.Amount, deal.CorrectUnits, deal.CorrectAmount).ShouldBe((37.9781m, 42m, 38.1644m, 42m));
        (deal.UnitsShort, deal.CashShort, deal.Loss).ShouldBe((0.1863m, 0m, 0.21m));
        var line = error.Lines.ShouldHaveSingleItem();
        (line.AccountId, line.Position, line.Units, line.Amount).ShouldBe((Jordan, CompensationPosition.Disadvantaged, 0.1863m, 0.21m));
    }

    /// <summary>R33: one line of the Account for its instruction and its tax.</summary>
    [Test]
    public void TaxAndAnInstruction_OfOneAccount_AreNettedIntoOneLine()
    {
        var error = DraftOf(Application(Fund(), Sam, 201, Tuesday, 20_000.00m, Wrong), new WorkedDeal(TaxLines()[0]));

        error.Deals.Select(deal => deal.Kind).ShouldBe([PricingErrorDealKind.Instruction, PricingErrorDealKind.TaxCancellation]);
        error.Deals.Select(deal => (deal.DealingInstructionId, deal.FundTaxLineId)).ShouldBe([(201, null), (null, 700 + Sam)]);
        var line = error.Lines.ShouldHaveSingleItem();
        (line.Loss, line.Units).ShouldBe((96.82m, 87.9748m));
    }

    /// <summary>R22, R33: no more units can be cancelled than the Account had.</summary>
    [Test]
    public void TheCorrectUnits_AreAtMostWhatTheAccountHeld()
    {
        var error = DraftOf(new WorkedDeal(TaxLines(samHolds: 156m)[0]));

        var deal = error.Deals.ShouldHaveSingleItem();
        (deal.HeldBefore, deal.Units, deal.CorrectUnits).ShouldBe((156m, 155.8912m, 156m));
    }

    [Test]
    public void ALineThatMovedNoUnits_IsNoDeal_AndADealIsOfItsDay()
    {
        Should.Throw<DomainException>(() => new WorkedDeal(TaxLines()[2]))
            .Message.ShouldBe("A tax line is a deal of a pricing error when units were cancelled or issued for it.");
        Should.Throw<DomainException>(() => DraftOf(new WorkedDeal(TaxLines(Wednesday)[0])));
    }
}
