using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Ledger;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.Ledger.LedgerExamples;

namespace MyWealthV2.Domain.UnitTests.Ledger;

/// <summary>Ledger-check R18–R20: the three figures, the status, the cost difference and the projection.</summary>
public class HoldingCheckTests
{
    [Test]
    public void Example1_CostDiffersBy500_WithOneLeg()
    {
        var check = HoldingCheck.Compute(Example1, new HoldingFigure(10m, 600m));

        check.Legs.ShouldBe(new HoldingFigure(10m, 600m));
        check.Projection.ShouldBe(new HoldingFigure(10m, 600m));
        check.Walk.Quantity.ShouldBe(10m);
        check.Walk.Cost.ShouldBe(100m);
        check.Status.ShouldBe(HoldingCheckStatus.CostDiffers);
        check.CostDifference.ShouldBe(500m);
        check.DifferingLegs.ShouldBe(1);
        check.ProjectionAgrees.ShouldBeTrue();
    }

    [Test]
    public void Example2_CostDiffersBy86_25_WithTwoLegs()
    {
        var check = HoldingCheck.Compute(Example2, new HoldingFigure(230m, 1581.25m));

        check.Legs.ShouldBe(new HoldingFigure(230m, 1581.25m));
        check.Walk.Cost.ShouldBe(1495m);
        check.Status.ShouldBe(HoldingCheckStatus.CostDiffers);
        check.CostDifference.ShouldBe(86.25m);
        check.DifferingLegs.ShouldBe(2);
        check.ProjectionAgrees.ShouldBeTrue();
    }

    [Test]
    public void Example3_IsAFault_WithNoCostAndNoDifference()
    {
        var check = HoldingCheck.Compute(Example3, new HoldingFigure(30m, 300m));

        check.Legs.ShouldBe(new HoldingFigure(30m, 300m));
        check.Walk.Quantity.ShouldBe(30m);
        check.Walk.Cost.ShouldBeNull();
        check.Walk.Fault!.Kind.ShouldBe(HoldingWalkFaultKind.ReleaseFromNothing);
        check.Status.ShouldBe(HoldingCheckStatus.Fault);
        check.CostDifference.ShouldBeNull();
        check.DifferingLegs.ShouldBe(0);
        check.ProjectionAgrees.ShouldBeTrue();
    }

    [Test]
    public void TwoLegsWrongByOppositeAmounts_CostDiffersWithADifferenceOf0()
    {
        var legs = new[]
        {
            Leg(1, At(1, 1), TransactionType.Buy, 100m, 1000m),
            Leg(2, At(1, 2), TransactionType.Sell, -10m, -90m),
            Leg(3, At(1, 3), TransactionType.Sell, -10m, -110m)
        };

        var check = HoldingCheck.Compute(legs, new HoldingFigure(80m, 800m));

        check.Walk.Steps.Select(step => step.ExpectedCost).ShouldBe([1000m, -100m, -100m]);
        check.Status.ShouldBe(HoldingCheckStatus.CostDiffers);
        check.CostDifference.ShouldBe(0m);
        check.DifferingLegs.ShouldBe(2);
    }

    [Test]
    public void AHoldingThatAgrees_IsAgrees()
    {
        var legs = new[]
        {
            Leg(1, At(1, 1), TransactionType.Buy, 3m, 1000m),
            Leg(2, At(1, 2), TransactionType.Sell, -1m, -333.3333m)
        };

        var check = HoldingCheck.Compute(legs, new HoldingFigure(2m, 666.6667m));

        check.Status.ShouldBe(HoldingCheckStatus.Agrees);
        check.CostDifference.ShouldBe(0m);
        check.DifferingLegs.ShouldBe(0);
        check.ProjectionAgrees.ShouldBeTrue();
        check.Walk.Steps.Count.ShouldBe(2);
    }

    [Test]
    public void ARowThatIsNotTheSumOfTheLegs_DoesNotAgree_AndTheStatusIsApart()
    {
        var legs = new[] { Leg(1, At(1, 1), TransactionType.Buy, 3m, 1000m) };

        HoldingCheck.Compute(legs, new HoldingFigure(3m, 999m)).ProjectionAgrees.ShouldBeFalse();
        HoldingCheck.Compute(legs, new HoldingFigure(4m, 1000m)).ProjectionAgrees.ShouldBeFalse();
        HoldingCheck.Compute(legs, new HoldingFigure(4m, 1000m)).Status.ShouldBe(HoldingCheckStatus.Agrees);
    }

    [Test]
    public void ARowBesideAQuantityOf0_DoesNotAgree()
    {
        var legs = new[]
        {
            Leg(1, At(1, 1), TransactionType.Buy, 3m, 1000m),
            Leg(2, At(1, 2), TransactionType.Sell, -3m, -1000m)
        };

        HoldingCheck.Compute(legs, new HoldingFigure(3m, 1000m)).ProjectionAgrees.ShouldBeFalse();
    }

    [Test]
    public void AQuantityWithNoRow_DoesNotAgree()
    {
        var check = HoldingCheck.Compute([Leg(1, At(1, 1), TransactionType.Buy, 3m, 1000m)], null);

        check.Projection.ShouldBeNull();
        check.ProjectionAgrees.ShouldBeFalse();
    }

    [Test]
    public void NoRowAtQuantity0WithCostLeftInTheLegs_Agrees()
    {
        // Example 1 after S4: no row, and 500 of cost stayed in the legs.
        var check = HoldingCheck.Compute(Example1.Take(4).ToList(), null);

        check.Legs.ShouldBe(new HoldingFigure(0m, 500m));
        check.ProjectionAgrees.ShouldBeTrue();
        check.Status.ShouldBe(HoldingCheckStatus.CostDiffers);
        check.CostDifference.ShouldBe(500m);
    }
}
