using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Ledger;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.Ledger.LedgerExamples;

namespace MyWealthV2.Domain.UnitTests.Ledger;

/// <summary>Ledger-replay R7–R14: the four outcomes, the restatements, the figures before and after (examples 1 to 5), and the
/// plans of the reverse-in-any-order examples.</summary>
public class HoldingRebuildTests
{
    [Test]
    public void Example1_Rebuilt_RestatesS3()
    {
        var plan = HoldingRebuild.Plan(Example1, new HoldingFigure(10m, 600m));

        plan.Outcome.ShouldBe(HoldingRebuildOutcome.Rebuilt);
        Restatements(plan).ShouldBe([(3, -1500m, -2000m)]);
        plan.Before.ShouldBe(new HoldingFigure(10m, 600m));
        plan.After.ShouldBe(new HoldingFigure(10m, 100m));
        plan.ProjectionBefore.ShouldBe(new HoldingFigure(10m, 600m));
    }

    [Test]
    public void Example2_Rebuilt_RestatesB2AndB7()
    {
        var plan = HoldingRebuild.Plan(Example2, new HoldingFigure(230m, 1581.25m));

        plan.Outcome.ShouldBe(HoldingRebuildOutcome.Rebuilt);
        Restatements(plan).ShouldBe([(2, -400m, -520m), (7, -618.75m, -585m)]);
        plan.Before.ShouldBe(new HoldingFigure(230m, 1581.25m));
        plan.After.ShouldBe(new HoldingFigure(230m, 1495m));
    }

    [Test]
    public void Example3_Fault_WithTheFaultAndNothingToRestate()
    {
        var plan = HoldingRebuild.Plan(Example3, new HoldingFigure(30m, 300m));

        plan.Outcome.ShouldBe(HoldingRebuildOutcome.Fault);
        plan.Check.Walk.Fault!.Kind.ShouldBe(HoldingWalkFaultKind.ReleaseFromNothing);
        plan.Check.Walk.Fault.Leg.TransactionId.ShouldBe(2);
        plan.Restatements.ShouldBeEmpty();
        plan.After.ShouldBeNull();
        plan.Before.ShouldBe(new HoldingFigure(30m, 300m));
    }

    [Test]
    public void Example4_Rebuilt_FromACostBelow0_WithNoRowBeforeOrAfter()
    {
        var plan = HoldingRebuild.Plan(Example4, null);

        plan.Outcome.ShouldBe(HoldingRebuildOutcome.Rebuilt);
        Restatements(plan).ShouldBe([(3, -550m, -100m)]);
        plan.Before.ShouldBe(new HoldingFigure(0m, -450m));
        plan.After.ShouldBe(new HoldingFigure(0m, 0m));
        plan.ProjectionBefore.ShouldBeNull();
    }

    [Test]
    public void Example5_Rebuilt_RestatesB7Again()
    {
        var plan = HoldingRebuild.Plan(Example5, new HoldingFigure(330m, 2695m));

        plan.Outcome.ShouldBe(HoldingRebuildOutcome.Rebuilt);
        Restatements(plan).ShouldBe([(7, -585m, -702.8571m)]);
        plan.Before.ShouldBe(new HoldingFigure(330m, 2695m));
        plan.After.ShouldBe(new HoldingFigure(330m, 2577.1429m));
    }

    [Test]
    public void TheExamples_RestateOnlyReleasingLegsThatAreNotLeftOut()
    {
        var plans = new[]
        {
            HoldingRebuild.Plan(Example1, new HoldingFigure(10m, 600m)),
            HoldingRebuild.Plan(Example2, new HoldingFigure(230m, 1581.25m)),
            HoldingRebuild.Plan(Example4, null),
            HoldingRebuild.Plan(Example5, new HoldingFigure(330m, 2695m))
        };

        foreach (var restatement in plans.SelectMany(plan => plan.Restatements))
        {
            restatement.Leg.Type.ShouldBeOneOf(TransactionType.Sell, TransactionType.StockOut);
            restatement.Leg.Reversed.ShouldBeFalse();
            restatement.CostAfter.ShouldBeLessThanOrEqualTo(0m);
            restatement.CostAfter.ShouldNotBe(restatement.CostBefore);
            restatement.CostBefore.ShouldBe(restatement.Leg.Cost);
        }
    }

    [Test]
    public void AReversedSellWithACostTheWalkWouldNotGive_IsNotRestated()
    {
        var legs = new[]
        {
            Leg(1, At(1, 1), TransactionType.Buy, 100m, 1000m),
            Leg(2, At(1, 2), TransactionType.Sell, -50m, -300m, reversed: true),
            Leg(3, At(1, 3), TransactionType.Reversal, 50m, 300m),
            Leg(4, At(1, 4), TransactionType.Buy, 10m, 100m)
        };

        var plan = HoldingRebuild.Plan(legs, new HoldingFigure(110m, 1100m));

        plan.Outcome.ShouldBe(HoldingRebuildOutcome.Unchanged);
        plan.Restatements.ShouldBeEmpty();
        plan.After.ShouldBeNull();
    }

    [Test]
    public void AHoldingWrittenInOrder_IsUnchanged()
    {
        var legs = new[]
        {
            Leg(1, At(1, 1), TransactionType.Buy, 100m, 1000m),
            Leg(2, At(1, 2), TransactionType.Sell, -40m, -400m),
            Leg(3, At(1, 3), TransactionType.StockIn, 10m, 50m)
        };

        var plan = HoldingRebuild.Plan(legs, new HoldingFigure(70m, 650m));

        plan.Outcome.ShouldBe(HoldingRebuildOutcome.Unchanged);
        plan.Restatements.ShouldBeEmpty();
        plan.Before.ShouldBe(new HoldingFigure(70m, 650m));
        plan.After.ShouldBeNull();
    }

    [Test]
    public void TheRowAlone_IsRebuiltWithNoRestatement()
    {
        var legs = new[]
        {
            Leg(1, At(1, 1), TransactionType.Buy, 100m, 1000m),
            Leg(2, At(1, 2), TransactionType.Sell, -40m, -400m)
        };

        var plan = HoldingRebuild.Plan(legs, new HoldingFigure(60m, 700m));

        plan.Outcome.ShouldBe(HoldingRebuildOutcome.Rebuilt);
        plan.Restatements.ShouldBeEmpty();
        plan.Before.ShouldBe(new HoldingFigure(60m, 600m));
        plan.After.ShouldBe(new HoldingFigure(60m, 600m));
        plan.ProjectionBefore.ShouldBe(new HoldingFigure(60m, 700m));
    }

    [Test]
    public void TheRowAlone_ARowWithNoLegQuantity_IsRebuiltToNoRow()
    {
        var legs = new[]
        {
            Leg(1, At(1, 1), TransactionType.Buy, 100m, 1000m),
            Leg(2, At(1, 2), TransactionType.Sell, -100m, -1000m)
        };

        var plan = HoldingRebuild.Plan(legs, new HoldingFigure(100m, 1000m));

        plan.Outcome.ShouldBe(HoldingRebuildOutcome.Rebuilt);
        plan.Restatements.ShouldBeEmpty();
        plan.After.ShouldBe(new HoldingFigure(0m, 0m));
    }

    [Test]
    public void LegsLeftOutThatDoNotSumTo0InCost_AreUnbalanced()
    {
        var legs = new[]
        {
            Leg(1, At(1, 1), TransactionType.StockIn, 100m, 1000m, reversed: true),
            Leg(2, At(1, 2), TransactionType.StockIn, 100m, 500m),
            Leg(3, At(1, 3), TransactionType.StockOut, -50m, -400m),
            Leg(4, At(1, 4), TransactionType.Reversal, -100m, -900m)
        };

        var plan = HoldingRebuild.Plan(legs, new HoldingFigure(50m, 200m));

        plan.Outcome.ShouldBe(HoldingRebuildOutcome.Unbalanced);
        plan.Restatements.ShouldBeEmpty();
        plan.After.ShouldBeNull();
    }

    [Test]
    public void LegsLeftOutThatDoNotSumTo0InQuantity_AreUnbalanced()
    {
        var legs = new[]
        {
            Leg(1, At(1, 1), TransactionType.StockIn, 100m, 1000m, reversed: true),
            Leg(2, At(1, 2), TransactionType.StockIn, 100m, 500m),
            Leg(3, At(1, 3), TransactionType.Reversal, -90m, -1000m)
        };

        var plan = HoldingRebuild.Plan(legs, new HoldingFigure(110m, 500m));

        plan.Outcome.ShouldBe(HoldingRebuildOutcome.Unbalanced);
        plan.Restatements.ShouldBeEmpty();
        plan.After.ShouldBeNull();
    }

    [Test]
    public void AFault_WinsOverUnbalanced()
    {
        var legs = Example3
            .Concat([
                Leg(3, At(7, 1), TransactionType.StockIn, 10m, 100m, reversed: true),
                Leg(4, At(7, 2), TransactionType.Reversal, -10m, -90m)
            ])
            .ToList();

        var plan = HoldingRebuild.Plan(legs, new HoldingFigure(30m, 310m));

        plan.Outcome.ShouldBe(HoldingRebuildOutcome.Fault);
    }

    [Test]
    public void AFault_WithARowThatDoesNotAgree_IsAFault()
    {
        var plan = HoldingRebuild.Plan(Example3, new HoldingFigure(30m, 999m));

        plan.Outcome.ShouldBe(HoldingRebuildOutcome.Fault);
        plan.Check.ProjectionAgrees.ShouldBeFalse();
        plan.Restatements.ShouldBeEmpty();
        plan.After.ShouldBeNull();
    }

    [TestCaseSource(nameof(RebuiltExamples))]
    public void APlanMadeAgainAfterItsRestatements_IsUnchanged(IReadOnlyList<HoldingLeg> legs, HoldingFigure? projection)
    {
        var plan = HoldingRebuild.Plan(legs, projection);
        plan.Outcome.ShouldBe(HoldingRebuildOutcome.Rebuilt);

        var after = plan.After!;
        var again = HoldingRebuild.Plan(Restated(legs, plan.Restatements), after.Quantity == 0m ? null : after);

        again.Outcome.ShouldBe(HoldingRebuildOutcome.Unchanged);
        again.Before.ShouldBe(after);
    }

    [TestCaseSource(nameof(RebuiltExamples))]
    public void AfterCost_IsBeforeCostPlusTheChanges_AndTheWalk(IReadOnlyList<HoldingLeg> legs, HoldingFigure? projection)
    {
        var plan = HoldingRebuild.Plan(legs, projection);

        var after = plan.After.ShouldNotBeNull();
        after.Cost.ShouldBe(plan.Before.Cost + plan.Restatements.Sum(row => row.CostAfter - row.CostBefore));
        after.Cost.ShouldBe(plan.Check.Walk.Cost!.Value);
        after.Quantity.ShouldBe(plan.Before.Quantity);
        after.Cost.ShouldBeGreaterThanOrEqualTo(0m);
    }

    [Test]
    public void APlan_ChangesNoInput()
    {
        var legs = Example2.ToList();
        var copy = legs.ToList();

        HoldingRebuild.Plan(legs, new HoldingFigure(230m, 1581.25m));

        legs.ShouldBe(copy);
    }

    // Reverse-in-any-order §1.1: the plans of the ledger replay a reverse ends with, made from the legs with the pair in
    // place and the row taken as the sum of the legs, as a reverse plans it (R18–R20).

    [Test]
    public void ReverseExample1_TheReverseOfP1_RestatesP3To2000_AndLeaves0At0()
    {
        var plan = ReversePlan(Reversed(ReverseExample1(), 1, 4));

        plan.Outcome.ShouldBe(HoldingRebuildOutcome.Rebuilt);
        Restatements(plan).ShouldBe([(3, -1500m, -2000m)]);
        plan.Before.ShouldBe(new HoldingFigure(0m, 500m));
        plan.After.ShouldBe(new HoldingFigure(0m, 0m));
    }

    [Test]
    public void ReverseExample1_WithACostOf100OnP2_LegsThatSumTo0AtMinus450_AreRebuiltTo0At0()
    {
        var plan = ReversePlan(Reversed(ReverseExample1(p2Cost: 100m), 1, 4));

        plan.Outcome.ShouldBe(HoldingRebuildOutcome.Rebuilt);
        Restatements(plan).ShouldBe([(3, -550m, -100m)]);
        plan.Before.ShouldBe(new HoldingFigure(0m, -450m));
        plan.After.ShouldBe(new HoldingFigure(0m, 0m));
    }

    [Test]
    public void ReverseExample2_TheReverseOfA2_RestatesA4AndA5()
    {
        var plan = ReversePlan(Reversed(ReverseExample2, 2, 6));

        plan.Outcome.ShouldBe(HoldingRebuildOutcome.Rebuilt);
        Restatements(plan).ShouldBe([(4, -520m, -640m), (5, -390m, -480m)]);
        plan.Before.ShouldBe(new HoldingFigure(30m, 690m));
        plan.After.ShouldBe(new HoldingFigure(30m, 480m));
    }

    [Test]
    public void ReverseExample2_TheReverseOfA4_IsUnchanged()
    {
        var plan = ReversePlan(Reversed(ReverseExample2, 4, 6));

        plan.Outcome.ShouldBe(HoldingRebuildOutcome.Unchanged);
        plan.Before.ShouldBe(new HoldingFigure(170m, 2210m));
    }

    [Test]
    public void ReverseExample4_TheReverseOfW3_RestatesW4To150()
    {
        var plan = ReversePlan(Reversed(ReverseExample4(), 3, 5));

        Restatements(plan).ShouldBe([(4, -228m, -150m)]);
        plan.Before.ShouldBe(new HoldingFigure(170m, 772m));
        plan.After.ShouldBe(new HoldingFigure(170m, 850m));
    }

    [Test]
    public void ReverseExample4_TheReverseOfW2_ThenOfW1_RestatesW4To380_ThenTo540()
    {
        var afterW2 = Reversed(ReverseExample4(), 2, 5);
        var first = ReversePlan(afterW2);
        var afterW1 = Reversed(Restated(afterW2, first.Restatements), 1, 6);
        var second = ReversePlan(afterW1);

        Restatements(first).ShouldBe([(4, -228m, -380m)]);
        first.After.ShouldBe(new HoldingFigure(120m, 1520m));
        Restatements(second).ShouldBe([(4, -380m, -540m)]);
        second.After.ShouldBe(new HoldingFigure(20m, 360m));
    }

    [Test]
    public void ReverseExample6_TheBreakOfF1_RestatesF3To1000()
    {
        var legs = Reversed(ReverseExample6, 1, 4);
        var plan = HoldingRebuild.Plan(legs, Sum(legs)) with { ProjectionBefore = new HoldingFigure(150m, 2250m) };

        Restatements(plan).ShouldBe([(3, -750m, -1000m)]);
        plan.Before.ShouldBe(new HoldingFigure(50m, 1250m));
        plan.After.ShouldBe(new HoldingFigure(50m, 1000m));
        HoldingRebuild.Plan(Restated(legs, plan.Restatements), plan.After).Outcome.ShouldBe(HoldingRebuildOutcome.Unchanged);
    }

    private static HoldingRebuildPlan ReversePlan(IReadOnlyList<HoldingLeg> legs) => HoldingRebuild.Plan(legs, Sum(legs));

    private static HoldingFigure Sum(IReadOnlyList<HoldingLeg> legs) =>
        new(legs.Sum(leg => leg.Quantity), legs.Sum(leg => leg.Cost));

    private static IEnumerable<TestCaseData> RebuiltExamples()
    {
        yield return new TestCaseData(Example1, new HoldingFigure(10m, 600m)).SetName("Example1");
        yield return new TestCaseData(Example2, new HoldingFigure(230m, 1581.25m)).SetName("Example2");
        yield return new TestCaseData(Example4, null).SetName("Example4");
        yield return new TestCaseData(Example5, new HoldingFigure(330m, 2695m)).SetName("Example5");
    }

    private static (int TransactionId, decimal CostBefore, decimal CostAfter)[] Restatements(HoldingRebuildPlan plan) =>
        plan.Restatements.Select(row => (row.Leg.TransactionId, row.CostBefore, row.CostAfter)).ToArray();
}
