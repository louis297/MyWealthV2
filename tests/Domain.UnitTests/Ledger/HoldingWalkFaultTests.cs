using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Ledger;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.Ledger.LedgerExamples;

namespace MyWealthV2.Domain.UnitTests.Ledger;

/// <summary>Ledger-check R11, R12: the four faults, their order, and what follows a fault.</summary>
public class HoldingWalkFaultTests
{
    private static HoldingWalkResult Walk(params HoldingLeg[] legs) => Should.NotThrow(() => HoldingWalk.Walk(legs));

    [Test]
    public void Example3_ReleaseFromNothingAtTheFirstStep_ThenTheQuantityOnly()
    {
        var walk = Walk([.. Example3]);

        walk.Fault.ShouldNotBeNull();
        walk.Fault.Kind.ShouldBe(HoldingWalkFaultKind.ReleaseFromNothing);
        walk.Fault.Sequence.ShouldBe(1);
        walk.Fault.Leg.TransactionId.ShouldBe(2);
        walk.Steps.Select(step => step.Leg.TransactionId).ShouldBe([2, 1]);
        walk.Steps.Select(step => step.QuantityAfter).ShouldBe([-20m, 30m]);
        walk.Steps.ShouldAllBe(step => step.CostAfter == null && step.ExpectedCost == null && !step.Differs);
        walk.Steps[0].Releases.ShouldBeTrue();
        walk.Quantity.ShouldBe(30m);
        walk.Quantity.ShouldBe(Example3.Sum(leg => leg.Quantity));
        walk.Cost.ShouldBeNull();
        walk.DifferingLegs.ShouldBe(0);
    }

    [Test]
    public void AReleaseOfMoreThanIsHeld_IsNegativeQuantity()
    {
        var walk = Walk(
            Leg(1, At(1, 1), TransactionType.Buy, 10m, 100m),
            Leg(2, At(1, 2), TransactionType.Sell, -15m, -100m));

        AssertFault(walk, HoldingWalkFaultKind.NegativeQuantity, 2);
        walk.Steps[0].CostAfter.ShouldBe(100m);
        walk.Steps[1].QuantityAfter.ShouldBe(-5m);
        walk.Steps[1].CostAfter.ShouldBeNull();
        walk.Steps[1].ExpectedCost.ShouldBeNull();
        walk.Steps[1].Differs.ShouldBeFalse();
    }

    [Test]
    public void AReverseSplitThatTakesMoreThanIsHeld_IsNegativeQuantity()
    {
        var walk = Walk(
            Leg(1, At(1, 1), TransactionType.Buy, 10m, 100m),
            Leg(2, At(1, 2), TransactionType.Split, -20m, 0m));

        AssertFault(walk, HoldingWalkFaultKind.NegativeQuantity, 2);
    }

    [Test]
    public void AnAdjustmentThatTakesMoreCostThanTheWalkHolds_IsNegativeCost()
    {
        var walk = Walk(
            Leg(1, At(1, 1), TransactionType.Buy, 10m, 100m),
            Leg(2, At(1, 2), TransactionType.Adjustment, 0m, -150m));

        AssertFault(walk, HoldingWalkFaultKind.NegativeCost, 2);
    }

    [Test]
    public void AnAdjustmentThatTakesTheLastSharesAndLeavesCost_IsCostWithoutQuantity()
    {
        var walk = Walk(
            Leg(1, At(1, 1), TransactionType.Buy, 10m, 100m),
            Leg(2, At(1, 2), TransactionType.Adjustment, -10m, -50m));

        AssertFault(walk, HoldingWalkFaultKind.CostWithoutQuantity, 2);
        walk.Quantity.ShouldBe(0m);
    }

    [Test]
    public void NegativeQuantity_IsTestedBeforeNegativeCost()
    {
        var walk = Walk(
            Leg(1, At(1, 1), TransactionType.Buy, 10m, 100m),
            Leg(2, At(1, 2), TransactionType.Adjustment, -20m, -200m));

        AssertFault(walk, HoldingWalkFaultKind.NegativeQuantity, 2);
    }

    [Test]
    public void NegativeCost_IsTestedBeforeCostWithoutQuantity()
    {
        var walk = Walk(
            Leg(1, At(1, 1), TransactionType.Buy, 10m, 100m),
            Leg(2, At(1, 2), TransactionType.Adjustment, -10m, -150m));

        AssertFault(walk, HoldingWalkFaultKind.NegativeCost, 2);
    }

    [Test]
    public void OnlyTheFirstFault_IsCarried()
    {
        var walk = Walk(
            Leg(1, At(1, 1), TransactionType.Buy, 10m, 100m),
            Leg(2, At(1, 2), TransactionType.Adjustment, 0m, -150m),
            Leg(3, At(1, 3), TransactionType.Sell, -30m, -10m),
            Leg(4, At(1, 4), TransactionType.Adjustment, 20m, 0m));

        AssertFault(walk, HoldingWalkFaultKind.NegativeCost, 2);
        walk.Steps.Select(step => step.QuantityAfter).ShouldBe([10m, 10m, -20m, 0m]);
    }

    [Test]
    public void TheWalk_DoesNotStartAgainWhenTheQuantityComesBackTo0()
    {
        var walk = Walk(
            Leg(1, At(1, 1), TransactionType.StockOut, -20m, -200m),
            Leg(2, At(1, 2), TransactionType.StockIn, 20m, 200m),
            Leg(3, At(1, 3), TransactionType.Buy, 10m, 100m),
            Leg(4, At(1, 4), TransactionType.Sell, -5m, -50m));

        AssertFault(walk, HoldingWalkFaultKind.ReleaseFromNothing, 1);
        walk.Steps[1].QuantityAfter.ShouldBe(0m);
        walk.Steps.ShouldAllBe(step => step.CostAfter == null && step.ExpectedCost == null && !step.Differs);
        walk.Quantity.ShouldBe(5m);
    }

    private static void AssertFault(HoldingWalkResult walk, HoldingWalkFaultKind kind, int sequence)
    {
        walk.Fault.ShouldNotBeNull();
        walk.Fault.Kind.ShouldBe(kind);
        walk.Fault.Sequence.ShouldBe(sequence);
        walk.Fault.Leg.ShouldBe(walk.Steps[sequence - 1].Leg);
        walk.Cost.ShouldBeNull();
        walk.Steps.Skip(sequence - 1).ShouldAllBe(step => step.CostAfter == null && step.ExpectedCost == null && !step.Differs);
    }
}
