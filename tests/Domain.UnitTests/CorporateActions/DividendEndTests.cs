using MyWealthV2.Domain.CorporateActions;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.CorporateActions;

/// <summary>Dividends R67 to R70: two people end a dividend that went ex and that will not be paid as it is recorded.</summary>
public class DividendEndTests
{
    private const int Proposer = 5;
    private const int Approver = 6;
    private static readonly DateTimeOffset At = new(2026, 12, 10, 3, 41, 0, TimeSpan.Zero);

    /// <summary>A dividend that went ex, with the entitlement of a Customer and that of a fund.</summary>
    private sealed record World(CorporateAction Action, CorporateActionEntitlement Customer, CorporateActionEntitlement Fund)
    {
        public DividendPool[] Pools => [new(Customer, OfAFund: false), new(Fund, OfAFund: true)];

        public void Propose(string reason = "The company cancelled it") => Action.ProposeEnd(Pools, Proposer, reason, At);

        public void End(int by = Approver) => Action.End(Pools, by, At.AddHours(1));

        public static World Create(decimal? price = null)
        {
            var terms = DividendTerms.Create(1.00m, DividendTaxSource.Foreign, null, 15m, price);
            var action = CorporateAction.AnnounceDividend(1, 10, "simulator", "w-CA3", 1, terms, new DateOnly(2026, 12, 8), null, null);
            action.MakeEffective(At.AddDays(-2));
            action.SetElection(price is null ? null : 78m, price is null ? null : 3);
            return new World(action, Entitled(7, 100m), Entitled(8, 1_000m));

            CorporateActionEntitlement Entitled(int accountId, decimal quantity) => CorporateActionEntitlement.CreateDividend(
                1, 1, accountId, quantity, terms.SourceAmounts(quantity, 2), false, null, At.AddDays(-2));
        }
    }

    private static void ShouldRefuse(Action change, string message) =>
        Should.Throw<CorporateActionStatusException>(change).Message.ShouldBe(message);

    [Test]
    public void AProposal_KeepsTheReasonAndThePerson_AndEndsNothing()
    {
        var world = World.Create();

        world.Propose("  The company cancelled it ");

        (world.Action.EndReason, world.Action.EndProposedByUserId, world.Action.EndProposedAt)
            .ShouldBe(("The company cancelled it", (int?)Proposer, (DateTimeOffset?)At));
        (world.Action.EndedByUserId, world.Action.EndedAt, world.Action.Status).ShouldBe((null, null, CorporateActionStatus.Effective));
        world.Pools.ShouldAllBe(pool => pool.Entitlement.Status == EntitlementStatus.Pending);
    }

    [TestCase("")]
    [TestCase("  ")]
    [TestCase(null)]
    public void AProposal_NeedsAReason(string? reason) =>
        Should.Throw<DomainException>(() => World.Create().Propose(reason!)).Message.ShouldBe("A reason is 1 to 200 characters.");

    [Test]
    public void AProposal_IsForADividendThatWaitsForAPayment_AndThereIsOneAtATime()
    {
        var world = World.Create();
        world.Propose();
        ShouldRefuse(() => world.Propose(), "Somebody already proposed to end this dividend.");

        var announced = CorporateAction.EnterDividend(
            1, 10, DividendTerms.Create(1m, DividendTaxSource.Foreign, null, 15m, null), new DateOnly(2026, 12, 8), null, null, null);
        ShouldRefuse(() => announced.ProposeEnd([], Proposer, "Wrong", At), "This dividend is Announced and cannot be ended.");

        var split = CorporateAction.Enter(
            1, 10, CorporateActionKind.Split, new CorporateActionRatio(2, 1), new DateOnly(2026, 12, 8), null, null, null);
        split.MakeEffective(At);
        ShouldRefuse(() => split.ProposeEnd([], Proposer, "Wrong", At), "Only a dividend can be ended.");

        var received = World.Create();
        received.Action.TakeReceipt(41, 85m);
        received.Fund.TakeReceipt(42, 850m);
        ShouldRefuse(() => received.Propose(), "No account waits for the payment of this dividend.");
    }

    [Test]
    public void AProposal_ThatIsWithdrawn_LeavesNothing()
    {
        var world = World.Create();
        ShouldRefuse(world.Action.WithdrawEnd, "Nobody proposed to end this dividend.");
        world.Propose();

        world.Action.WithdrawEnd();

        (world.Action.EndReason, world.Action.EndProposedByUserId, world.Action.EndProposedAt).ShouldBe((null, null, null));
        ShouldRefuse(() => world.End(), "Nobody proposed to end this dividend.");
        world.Propose("Again");
    }

    [Test]
    public void TheEnd_IsApprovedByASecondPerson()
    {
        var world = World.Create();
        world.Propose();

        ShouldRefuse(() => world.End(Proposer), "The end of a dividend is approved by a second person.");
        world.Action.Status.ShouldBe(CorporateActionStatus.Effective);
    }

    /// <summary>R69: nothing came from it, so the dividend is Cancelled, and a right one may be entered for the same ex-date.</summary>
    [Test]
    public void TheEnd_OfADividendThatNobodyWasPaid_CancelsIt()
    {
        var world = World.Create();
        world.Propose();

        world.End();

        foreach (var pool in world.Pools)
        {
            (pool.Entitlement.Status, pool.Entitlement.Reason, pool.Entitlement.PostedAt)
                .ShouldBe((EntitlementStatus.NotApplied, EntitlementReason.Ended, (DateTimeOffset?)At.AddHours(1)));
        }

        (world.Action.EndedByUserId, world.Action.EndedAt).ShouldBe(((int?)Approver, (DateTimeOffset?)At.AddHours(1)));
        (world.Action.Status, world.Action.CancelledAt, world.Action.CancelledByUserId, world.Action.CancelNote)
            .ShouldBe((CorporateActionStatus.Cancelled, (DateTimeOffset?)At.AddHours(1), (int?)Approver, "The company cancelled it"));
        (world.Action.EffectiveAt, world.Action.AppliedAt).ShouldBe(((DateTimeOffset?)At.AddDays(-2), null));
        ShouldRefuse(world.Action.WithdrawEnd, "This dividend is Cancelled and cannot be ended.");
    }

    /// <summary>R68, R69: a pool that has its receipt is paid; the dividend is Applied once that is posted.</summary>
    [TestCase(true)]
    [TestCase(false)]
    public void TheEnd_LeavesThePoolThatHasItsReceipt(bool fundReceived)
    {
        var world = World.Create();
        world.Propose();
        if (fundReceived)
        {
            world.Fund.TakeReceipt(42, 850m);
        }
        else
        {
            world.Action.TakeReceipt(41, 85m);
        }

        world.End();

        var (paid, ended) = fundReceived ? (world.Fund, world.Customer) : (world.Customer, world.Fund);
        (paid.Status, ended.Status, ended.Reason).ShouldBe((EntitlementStatus.Pending, EntitlementStatus.NotApplied, EntitlementReason.Ended));
        (world.Action.Status, world.Action.CancelledAt).ShouldBe((CorporateActionStatus.Effective, null));
        ShouldRefuse(() => world.Propose(), "This dividend is already ended.");
        world.Action.MarkApplied(At.AddHours(2));
        world.Action.EndedAt.ShouldNotBeNull();
        world.Action.EndReason.ShouldNotBeNull();
    }

    [Test]
    public void TheEnd_AfterAPoolWasPosted_MakesTheDividendApplied()
    {
        var world = World.Create();
        world.Fund.TakeReceipt(42, 850m);
        world.Fund.MarkDividendPosted(99, 850m, "USD", At);
        world.Propose();

        world.End();

        (world.Customer.Reason, world.Fund.Status).ShouldBe((EntitlementReason.Ended, EntitlementStatus.Posted));
        (world.Action.Status, world.Action.AppliedAt, world.Action.CancelledAt)
            .ShouldBe((CorporateActionStatus.Applied, (DateTimeOffset?)At.AddHours(1), null));
    }

    /// <summary>The receipts came between the proposal and the approval.</summary>
    [Test]
    public void TheEnd_IsRefused_WhenNothingWaitsAnyMore_AndTheProposalGoesWhenTheDividendIsApplied()
    {
        var world = World.Create();
        world.Propose();
        world.Action.TakeReceipt(41, 85m);
        world.Fund.TakeReceipt(42, 850m);

        ShouldRefuse(() => world.End(), "No account waits for the payment of this dividend.");

        world.Action.MarkApplied(At.AddHours(2));
        (world.Action.EndReason, world.Action.EndProposedByUserId, world.Action.EndProposedAt).ShouldBe((null, null, null));
    }

    /// <summary>R68: the election of the Customers is not used any more, sent or not; an end that leaves the Customers paid leaves it.</summary>
    [TestCase(false, false, ReinvestmentElectionStatus.Lapsed)]
    [TestCase(true, false, ReinvestmentElectionStatus.Lapsed)]
    [TestCase(true, true, ReinvestmentElectionStatus.Accepted)]
    public void TheEnd_LapsesTheElection_OfCustomersWhoAreNotPaid(bool accepted, bool shares, ReinvestmentElectionStatus expected)
    {
        var world = World.Create(price: 25m);
        if (accepted)
        {
            world.Action.AcceptElection();
        }

        if (shares)
        {
            world.Action.TakeShares(51, 2.68m);
        }

        world.Propose();
        world.End();

        world.Action.ElectionStatus.ShouldBe(expected);
        world.Customer.Status.ShouldBe(shares ? EntitlementStatus.Pending : EntitlementStatus.NotApplied);
    }

    [Test]
    public void TheExpectedAmount_LeavesOutWhatWasEnded()
    {
        var world = World.Create();
        world.Propose();
        DividendPayment.ExpectedAmount([world.Customer], 0m).ShouldBe(85m);

        world.End();

        DividendPayment.ExpectedAmount([world.Customer], 0m).ShouldBe(0m);
    }

    [Test]
    public void AnEntitlement_IsEndedOnce_AndNotWithAReceipt()
    {
        var world = World.Create();
        world.Fund.TakeReceipt(42, 850m);
        Should.Throw<DomainException>(() => world.Fund.End(At));
        world.Customer.End(At);
        Should.Throw<DomainException>(() => world.Customer.End(At));
        Should.Throw<DomainException>(() => CorporateActionEntitlement.Create(1, 1, 7).End(At));
    }
}
