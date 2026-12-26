using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Events;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.Ledger;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.DealingFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund dealing R15, R16, R20 and R21 (docs/features/fund-dealing.md): the Transaction of an application and of a
/// redemption, what it does to the holding, and what it is to the tax year, with the figures of §1.1.</summary>
public class UnitDealingTransactionTests
{
    private const int Account = 11;
    private const int Unit = 71;
    private static readonly Guid Instruction = Guid.Parse("5d0c0000-0000-0000-0000-0000000000a1");
    private static readonly UnitDealing Applied = new(FundId, Monday, 1.0816m, 9_245.5621m);
    private static readonly UnitDealing Redeemed = new(FundId, Tuesday, 1.0850m, 12_345.6789m);

    private static Transaction Issue(
        decimal amount = 10_000m, decimal cash = 10_000m, UnitDealing? dealing = null, TransactionSource? source = null) =>
        Transaction.PostUnitIssue(
            DealingFixtures.TenantId, Account, "NZD", Unit, dealing ?? Applied, amount, Run,
            source ?? TransactionSource.DealingInstruction(Instruction), cash);

    private static Transaction Cancellation(
        decimal amount = 13_395.06m, decimal held = 40_000m, decimal cost = 40_000m, TransactionSource? source = null) =>
        Transaction.PostUnitCancellation(
            DealingFixtures.TenantId, Account, "NZD", Unit, Redeemed, amount, Run,
            source ?? TransactionSource.DealingInstruction(Instruction), held, cost);

    [Test]
    public void TheSourcesOfADeal_NeedAnId()
    {
        Should.Throw<DomainException>(() => TransactionSource.DealingInstruction(Guid.Empty));
        Should.Throw<DomainException>(() => TransactionSource.DealingSettlement(Guid.Empty));
        TransactionSource.DealingInstruction(Instruction).Kind.ShouldBe(TransactionSourceKind.DealingInstruction);
        TransactionSource.DealingSettlement(Instruction).Kind.ShouldBe(TransactionSourceKind.DealingSettlement);
    }

    [Test]
    public void AnIssue_PaysTheAmount_ForUnitsThatCostIt()
    {
        var issue = Issue();

        (issue.TenantId, issue.Type, issue.BookedAt, issue.Memo, issue.Reference).ShouldBe(
            (DealingFixtures.TenantId, TransactionType.UnitIssue, Run, null, null));
        issue.Source.ShouldBe(TransactionSource.DealingInstruction(Instruction));
        var cash = issue.CashLegs.ShouldHaveSingleItem();
        (cash.AccountId, cash.Role, cash.Amount, cash.Currency).ShouldBe((Account, CashLegRole.Principal, -10_000m, "NZD"));
        var units = issue.SecurityLegs.ShouldHaveSingleItem();
        (units.AccountId, units.InstrumentId, units.Quantity, units.CostAmount, units.CostCurrency)
            .ShouldBe((Account, Unit, 9_245.5621m, 10_000m, "NZD"));
        var detail = issue.UnitDealingDetail.ShouldNotBeNull();
        (detail.TenantId, detail.ManagedFundId, detail.PricingDay, detail.UnitPrice, detail.Units)
            .ShouldBe((DealingFixtures.TenantId, FundId, Monday, 1.0816m, 9_245.5621m));
        issue.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<TransactionPosted>();
    }

    /// <summary>R21: cost is released as a <c>Sell</c> releases it: 40,000.00 × 12,345.6789 ÷ 40,000.</summary>
    [Test]
    public void ACancellation_PaysTheMoney_AndReleasesTheCostOfItsUnits()
    {
        var cancellation = Cancellation();

        (cancellation.Type, cancellation.BookedAt).ShouldBe((TransactionType.UnitCancellation, Run));
        var cash = cancellation.CashLegs.ShouldHaveSingleItem();
        (cash.Role, cash.Amount, cash.Currency).ShouldBe((CashLegRole.Principal, 13_395.06m, "NZD"));
        var units = cancellation.SecurityLegs.ShouldHaveSingleItem();
        (units.Quantity, units.CostAmount, units.CostCurrency).ShouldBe((-12_345.6789m, -12_345.6789m, "NZD"));
        cancellation.UnitDealingDetail.ShouldNotBeNull().Units.ShouldBe(12_345.6789m);
        HoldingWalk.IsReleasing(TransactionType.UnitCancellation).ShouldBeTrue();
        HoldingWalk.IsReleasing(TransactionType.UnitIssue).ShouldBeFalse();
    }

    /// <summary>R16: units worth nothing leave the account with no cash leg.</summary>
    [Test]
    public void ACancellationOfUnitsWorthNothing_HasNoCashLeg()
    {
        var cancellation = Cancellation(amount: 0m);

        cancellation.CashLegs.ShouldBeEmpty();
        cancellation.SecurityLegs.ShouldHaveSingleItem().Quantity.ShouldBe(-12_345.6789m);
    }

    [Test]
    public void ADealThatDoesNotFit_IsRefused()
    {
        Should.Throw<DomainException>(() => Issue(amount: 0m));
        Should.Throw<DomainException>(() => Issue(cash: 9_999.99m)).Message.ShouldBe("Cash balance cannot become negative.");
        Should.Throw<DomainException>(() => Issue(dealing: Applied with { Units = 0m }));
        Should.Throw<DomainException>(() => Issue(dealing: Applied with { UnitPrice = 0m }));
        Should.Throw<DomainException>(() => Issue(source: TransactionSource.Manual));
        Should.Throw<DomainException>(() => Cancellation(amount: -0.01m));
        Should.Throw<DomainException>(() => Cancellation(held: 12_345.6788m));
        Should.Throw<DomainException>(() => Cancellation(source: TransactionSource.DealingSettlement(Instruction)));
    }

    /// <summary>R21: a wrong deal is corrected by its fund (roadmap MF7), never by a reverse.</summary>
    [Test]
    public void ADeal_IsNotReversed()
    {
        var cash = new Dictionary<int, decimal> { [Account] = 100_000m };
        foreach (var transaction in new[] { Issue(), Cancellation() })
        {
            Should.Throw<DomainException>(() => transaction.Reverse(TransactionSource.Manual, Run, cash))
                .Message.ShouldBe("An issue or a cancellation of units is corrected by its fund.");
            transaction.ReversedByTransactionId.ShouldBeNull();
        }
    }

    /// <summary>R21: a replay of the ledger restates the released cost of a cancellation as that of a <c>Sell</c>.</summary>
    [Test]
    public void TheReleasedCostOfACancellation_CanBeRestated()
    {
        var cancellation = Cancellation();

        cancellation.RestateReleasedCost(Account, Unit, -12_000m);

        cancellation.SecurityLegs.Single().CostAmount.ShouldBe(-12_000m);
        Should.Throw<DomainException>(() => Issue().RestateReleasedCost(Account, Unit, -1m));
    }

    /// <summary>R21 with tax-year-events R9, R10: an acquisition for the amount, and a disposal for the money.</summary>
    [Test]
    public void ToTheTaxYear_AnIssueIsAnAcquisition_AndACancellationADisposal()
    {
        var events = TaxLedger.Build(
        [
            Fact(1, TransactionType.UnitIssue, 9_245.5621m, 10_000m, cash: -10_000m),
            Fact(2, TransactionType.UnitCancellation, -4_613.3974m, -4_989.8772m, cash: 5_000m),
            Fact(3, TransactionType.UnitCancellation, -0.0001m, -0.0001m, cash: null)
        ]);

        events.Select(row => (row.Kind, row.LedgerType, row.Quantity, row.Trade)).ShouldBe(
        [
            (TaxEventKind.Acquisition, TransactionType.UnitIssue, 9_245.5621m, new TaxTradeFigures("NZD", 10_000m, 0m)),
            (TaxEventKind.Disposal, TransactionType.UnitCancellation, -4_613.3974m, new TaxTradeFigures("NZD", 5_000m, 0m)),
            (TaxEventKind.Disposal, TransactionType.UnitCancellation, -0.0001m, new TaxTradeFigures("NZD", 0m, 0m))
        ]);
    }

    private static LedgerFact Fact(int id, TransactionType type, decimal units, decimal cost, decimal? cash) =>
        new(
            id, Guid.NewGuid(), Run.AddHours(id), type, false,
            cash is { } amount ? [new LedgerCashLeg(Account, CustodyMode.Custodial, CashLegRole.Principal, amount, "NZD")] : [],
            [new LedgerSecurityLeg(id, Account, CustodyMode.Custodial, Unit, units, cost, "NZD")]);
}
