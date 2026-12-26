using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Events;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.DealingFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund dealing R6 and R9 to R18 (docs/features/fund-dealing.md): an instruction as it is entered, cancelled, moved to
/// another pricing day, dealt and rejected, with the figures of §1.1.</summary>
public class DealingInstructionTests
{
    private readonly ManagedFund _fund = Fund();

    private DealingInstruction Application(decimal amount = 10_000m) =>
        DealingInstruction.EnterApplication(_fund, AccountOf(), amount, DayOf(Monday), null, Adviser, Entered);

    private DealingInstruction Redemption(RedemptionForm form = RedemptionForm.Units, decimal? requested = 12_345.6789m) =>
        DealingInstruction.EnterRedemption(_fund, AccountOf(), form, requested, DayOf(Tuesday), null, Adviser, Entered.AddMinutes(100));

    private DealingInstruction Dealt()
    {
        var instruction = Application();
        instruction.MarkDealt(new UnitDeal(9_245.5621m, 1.0816m, 10_000m, false), 501, 601, Run);
        return instruction;
    }

    [Test]
    public void AnApplication_WaitsForThePriceOfItsPricingDay()
    {
        var instruction = DealingInstruction.EnterApplication(
            _fund, AccountOf(), 10_000m, DayOf(Monday), "  From the bonus  ", Adviser, Entered);

        (instruction.TenantId, instruction.ManagedFundId, instruction.AccountId).ShouldBe((DealingFixtures.TenantId, FundId, 11));
        (instruction.Kind, instruction.Form, instruction.RequestedAmount, instruction.RequestedUnits)
            .ShouldBe((DealingInstructionKind.Application, null, 10_000m, null));
        (instruction.PricingDay, instruction.FirstPricingDay, instruction.CutOffAt)
            .ShouldBe((Monday, Monday, new DateTimeOffset(2027, 2, 15, 2, 0, 0, TimeSpan.Zero)));
        (instruction.Status, instruction.EnteredByUserId, instruction.EnteredAt, instruction.Memo)
            .ShouldBe((DealingInstructionStatus.Waiting, Adviser, Entered, "From the bonus"));
        (instruction.Units, instruction.Price, instruction.Amount, instruction.DealtAt, instruction.TransactionId, instruction.UnitRegisterLineId)
            .ShouldBe((null, null, null, null, null, null));
        instruction.PublicId.ShouldNotBe(Guid.Empty);
        instruction.DomainEvents.ShouldBeEmpty();
    }

    [TestCase(RedemptionForm.Units, 12_345.6789, null, 12_345.6789)]
    [TestCase(RedemptionForm.Amount, 5_000, 5_000, null)]
    [TestCase(RedemptionForm.All, null, null, null)]
    public void ARedemption_KeepsWhatItsFormAskedFor(RedemptionForm form, decimal? requested, decimal? amount, decimal? units)
    {
        var instruction = Redemption(form, requested);

        (instruction.Kind, instruction.Form, instruction.RequestedAmount, instruction.RequestedUnits)
            .ShouldBe((DealingInstructionKind.Redemption, form, amount, units));
    }

    [TestCase(RedemptionForm.Units, null)]
    [TestCase(RedemptionForm.Units, 0)]
    [TestCase(RedemptionForm.Amount, null)]
    [TestCase(RedemptionForm.Amount, -1)]
    [TestCase(RedemptionForm.All, 1)]
    public void ARedemption_WithoutWhatItsFormNeeds_IsRefused(RedemptionForm form, decimal? requested) =>
        Should.Throw<DomainException>(() => Redemption(form, requested));

    [Test]
    public void AnApplicationOfNothing_IsRefused() => Should.Throw<DomainException>(() => Application(0m));

    /// <summary>§5: a Custodial account of a Customer of the fund's Tenant, in the fund's base currency.</summary>
    [Test]
    public void AnInstruction_NamesAnAccountThatCanHoldTheUnits()
    {
        Account[] refused =
        [
            AccountOf(custody: CustodyMode.External),
            AccountOf(tenantId: 8),
            AccountOf(currency: Currency.Create("USD", "US Dollar", 2)),
            FundAccount()
        ];

        foreach (var account in refused)
        {
            Should.Throw<DomainException>(() => DealingInstruction.EnterApplication(_fund, account, 1m, DayOf(Monday), null, Adviser, Entered));
        }

        Should.Throw<ManagedFundStatusException>(
            () => DealingInstruction.EnterApplication(Fund(withUnit: false), AccountOf(), 1m, DayOf(Monday), null, Adviser, Entered));
    }

    [Test]
    public void AMemo_IsAtMost200Characters()
    {
        DealingInstruction.EnterApplication(_fund, AccountOf(), 1m, DayOf(Monday), " ", Adviser, Entered).Memo.ShouldBeNull();
        Should.Throw<DomainException>(
            () => DealingInstruction.EnterApplication(_fund, AccountOf(), 1m, DayOf(Monday), new string('x', 201), Adviser, Entered));
    }

    [Test]
    public void AnInstruction_IsCancelled_UntilItsCutOff()
    {
        var instruction = Application();
        var before = instruction.CutOffAt.AddTicks(-1);

        instruction.CanCancel(before).ShouldBeTrue();
        instruction.Cancel(32, before);

        (instruction.Status, instruction.CancelledByUserId, instruction.CancelledAt).ShouldBe((DealingInstructionStatus.Cancelled, 32, before));
        instruction.CanCancel(before).ShouldBeFalse();
    }

    [Test]
    public void AnInstruction_IsNotCancelled_FromItsCutOffOn()
    {
        var instruction = Application();

        instruction.CanCancel(instruction.CutOffAt).ShouldBeFalse();
        Should.Throw<DealingInstructionStatusException>(() => instruction.Cancel(32, instruction.CutOffAt))
            .Message.ShouldBe("The cut-off of this instruction has passed, so it cannot be cancelled.");
        (instruction.Status, instruction.CancelledAt).ShouldBe((DealingInstructionStatus.Waiting, null));
    }

    /// <summary>R18: the day it moves to does not open the time to cancel again.</summary>
    [Test]
    public void AnInstructionThatMoves_KeepsItsFirstDay_AndItsCutOff()
    {
        var instruction = Application();
        var cutOff = instruction.CutOffAt;

        instruction.MoveTo(Tuesday);

        (instruction.PricingDay, instruction.FirstPricingDay, instruction.CutOffAt, instruction.Status)
            .ShouldBe((Tuesday, Monday, cutOff, DealingInstructionStatus.Waiting));
        instruction.CanCancel(cutOff).ShouldBeFalse();
        Should.Throw<DomainException>(() => instruction.MoveTo(Tuesday));
        Should.Throw<DomainException>(() => instruction.MoveTo(Monday));
    }

    [Test]
    public void AnApplication_IsWorkedOut_AtThePriceOfItsDay() =>
        Application().WorkOut(Price(_fund, Monday, 1.0816m), Settings(_fund), held: 0m, moneyDecimals: 2)
            .ShouldBe(new UnitDeal(9_245.5621m, 1.0816m, 10_000m, false));

    [Test]
    public void ARedemption_IsWorkedOut_FromWhatTheAccountHolds()
    {
        var price = Price(_fund, Tuesday, 1.0850m);

        Redemption().WorkOut(price, Settings(_fund), 40_000m, 2).ShouldBe(new UnitDeal(12_345.6789m, 1.0850m, 13_395.06m, false));
        Redemption(RedemptionForm.All, null).WorkOut(price, Settings(_fund), 100m, 2).ShouldBe(new UnitDeal(100m, 1.0850m, 108.50m, true));
        Redemption(RedemptionForm.Units, 95m).WorkOut(price, Settings(_fund, minimumHolding: 10m), 100m, 2)
            .ShouldBe(new UnitDeal(100m, 1.0850m, 108.50m, true));
    }

    /// <summary>R17: an amount that buys no unit, and an account that holds none.</summary>
    [Test]
    public void AnInstruction_WithNoUnitToMove_IsNotWorkedOut()
    {
        Application(0.01m).WorkOut(Price(_fund, Monday, 200m), Settings(_fund), 0m, 2).ShouldBeNull();
        Redemption().WorkOut(Price(_fund, Tuesday, 1.0850m), Settings(_fund), 0m, 2).ShouldBeNull();
    }

    /// <summary>R14: never at the price of another day or of another fund, and never at a price that is held.</summary>
    [Test]
    public void AnInstruction_IsWorkedOut_AtNoOtherPrice()
    {
        var instruction = Application();
        var other = Fund(id: 4);

        Should.Throw<DomainException>(() => instruction.WorkOut(Price(_fund, Tuesday, 1.0850m), Settings(_fund), 0m, 2));
        Should.Throw<DomainException>(() => instruction.WorkOut(Price(other, Monday, 1.0816m), Settings(_fund), 0m, 2));
        Should.Throw<DomainException>(() => instruction.WorkOut(Price(_fund, Monday, 1.0816m, held: true), Settings(_fund), 0m, 2));
    }

    [Test]
    public void ADealtInstruction_NamesWhatMovedTheUnits_AndRaisesItsEvent()
    {
        var instruction = Dealt();

        (instruction.Status, instruction.Units, instruction.Price, instruction.Amount, instruction.AllUnits, instruction.DealtAt)
            .ShouldBe((DealingInstructionStatus.Dealt, 9_245.5621m, 1.0816m, 10_000m, false, Run));
        (instruction.TransactionId, instruction.UnitRegisterLineId, instruction.DealingSettlementId).ShouldBe((501, 601L, null));
        var raised = instruction.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<DealingInstructionDealt>();
        (raised.TenantId, raised.DealingInstructionId, raised.OccurredAt).ShouldBe((DealingFixtures.TenantId, instruction.PublicId, Run));
    }

    /// <summary>R23: its money is part of one settlement; units worth nothing have none.</summary>
    [Test]
    public void ASettlement_IsAttachedOnce_ToADealWithMoney()
    {
        var instruction = Dealt();
        instruction.AttachSettlement(701);
        instruction.DealingSettlementId.ShouldBe(701);
        Should.Throw<DomainException>(() => instruction.AttachSettlement(702));

        Should.Throw<DomainException>(() => Application().AttachSettlement(701));
        var worthNothing = Redemption(RedemptionForm.All, null);
        worthNothing.MarkDealt(new UnitDeal(0.0001m, 1.0850m, 0m, true), 502, 602, Run);
        Should.Throw<DomainException>(() => worthNothing.AttachSettlement(701));
    }

    [Test]
    public void ARejectedInstruction_HasItsReason_AndMovesNothing()
    {
        var instruction = Application();

        instruction.Reject(DealingRejectedReason.NoUnits);

        (instruction.Status, instruction.RejectedReason, instruction.Units, instruction.DealtAt)
            .ShouldBe((DealingInstructionStatus.Rejected, DealingRejectedReason.NoUnits, null, null));
        instruction.DomainEvents.ShouldBeEmpty();
    }

    /// <summary>R12: only a waiting instruction changes.</summary>
    [Test]
    public void AnInstructionThatEnded_NeverChanges()
    {
        var cancelled = Application();
        cancelled.Cancel(32, Entered);
        var rejected = Application();
        rejected.Reject(DealingRejectedReason.NoUnits);

        foreach (var instruction in new[] { Dealt(), cancelled, rejected })
        {
            var status = instruction.Status;
            Should.Throw<DealingInstructionStatusException>(() => instruction.Cancel(32, Entered))
                .Message.ShouldBe($"This instruction is {status} and cannot be cancelled.");
            Should.Throw<DealingInstructionStatusException>(() => instruction.MoveTo(Tuesday));
            Should.Throw<DealingInstructionStatusException>(() => instruction.MarkDealt(new UnitDeal(1m, 1m, 1m, false), 1, 1, Run));
            Should.Throw<DealingInstructionStatusException>(() => instruction.Reject(DealingRejectedReason.NoUnits));
            Should.Throw<DealingInstructionStatusException>(
                () => instruction.WorkOut(Price(_fund, Monday, 1.0816m), Settings(_fund), 0m, 2));
            instruction.Status.ShouldBe(status);
        }
    }
}
