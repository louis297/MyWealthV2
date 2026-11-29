using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Ledger;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.Ledger.LedgerExamples;

namespace MyWealthV2.Domain.UnitTests.Ledger;

/// <summary>Backdated-entries R4, R5, R12, R16, R17: the position of a holding at the place of an entry.</summary>
public class HoldingPositionTests
{
    [Test]
    public void Example2_U5_TheHoldingAtItsPlaceIs100At1000()
    {
        var legs = BackdatedExample2.Where(leg => leg.TransactionId != 5).ToList();

        var position = HoldingWalk.PositionAt(legs, At(4, 5));

        position.ShouldBe(new HoldingPosition(100m, 1000m, null, null, true));
    }

    [Test]
    public void Example3_AStockOutBooked30April_FindsNothingHeld()
    {
        var legs = new[]
        {
            Leg(2, At(5, 2), TransactionType.Buy, 100m, 1000m),
            Leg(3, At(5, 10), TransactionType.Sell, -100m, -1000m),
            Leg(4, At(5, 20), TransactionType.Buy, 100m, 1100m)
        };

        var position = HoldingWalk.PositionAt(legs, At(4, 30));

        position.ShouldBe(new HoldingPosition(0m, 0m, null, null, true));
    }

    [Test]
    public void Example5_W4_TheHoldingAtItsPlaceIs100()
    {
        var legs = BackdatedExample5.Where(leg => leg.TransactionId != 4).ToList();

        var position = HoldingWalk.PositionAt(legs, At(6, 10));

        position.Quantity.ShouldBe(100m);
        position.Cost.ShouldBe(1000m);
        position.Backdated.ShouldBeTrue();
        position.LaterStatedQuantity.ShouldBeNull();
    }

    [Test]
    public void ALegOfTheSameInstant_FallsBeforeThePlace_AndALaterOneAfterIt()
    {
        var legs = new[]
        {
            Leg(1, At(1, 1), TransactionType.StockIn, 100m, 1000m),
            Leg(2, At(1, 5), TransactionType.StockIn, 50m, 1000m),
            Leg(3, At(1, 5, 2), TransactionType.StockIn, 10m, 100m)
        };

        var position = HoldingWalk.PositionAt(legs, At(1, 5));

        position.Quantity.ShouldBe(150m);
        position.Cost.ShouldBe(2000m);
        position.Backdated.ShouldBeTrue();
        HoldingWalk.PositionAt(legs.Take(2), At(1, 5)).Backdated.ShouldBeFalse();
    }

    [Test]
    public void AReversedPairAfterThePlace_DoesNotMakeItBackdated()
    {
        var legs = new[]
        {
            Leg(1, At(1, 1), TransactionType.StockIn, 100m, 1000m),
            Leg(2, At(1, 5), TransactionType.StockIn, 50m, 500m, reversed: true),
            Leg(3, At(1, 6), TransactionType.Reversal, -50m, -500m)
        };

        var position = HoldingWalk.PositionAt(legs, At(1, 3));

        position.ShouldBe(new HoldingPosition(100m, 1000m, null, null, false));
    }

    [TestCase(TransactionType.Split)]
    [TestCase(TransactionType.Bonus)]
    [TestCase(TransactionType.Scrip)]
    public void ALaterSplitBonusOrScrip_IsNamed(TransactionType type)
    {
        var legs = new[]
        {
            Leg(1, At(1, 1), TransactionType.StockIn, 100m, 1000m),
            Leg(2, At(1, 10), type, 100m, 0m),
            Leg(3, At(1, 20), TransactionType.Split, 200m, 0m)
        };

        var position = HoldingWalk.PositionAt(legs, At(1, 5));

        position.LaterStatedQuantity.ShouldBe(legs[1]);
    }

    [Test]
    public void ASplitOfTheSameInstant_OrReversed_IsNotNamed()
    {
        var legs = new[]
        {
            Leg(1, At(1, 1), TransactionType.StockIn, 100m, 1000m),
            Leg(2, At(1, 10), TransactionType.Split, 100m, 0m),
            Leg(3, At(1, 12), TransactionType.Split, 200m, 0m, reversed: true),
            Leg(4, At(1, 13), TransactionType.Reversal, -200m, 0m)
        };

        var position = HoldingWalk.PositionAt(legs, At(1, 10));

        position.Quantity.ShouldBe(200m);
        position.LaterStatedQuantity.ShouldBeNull();
        position.Backdated.ShouldBeFalse();
    }

    [Test]
    public void Example4_AFaultBeforeThePlace_HasNoCost_AndNoneBeforeIt()
    {
        var legs = BackdatedExample4.Where(leg => leg.TransactionId != 3).ToList();

        var after = HoldingWalk.PositionAt(legs, At(11, 29));
        var before = HoldingWalk.PositionAt(legs, At(5, 31));

        after.Cost.ShouldBeNull();
        after.FaultBefore.ShouldNotBeNull();
        after.FaultBefore.Kind.ShouldBe(HoldingWalkFaultKind.ReleaseFromNothing);
        after.FaultBefore.Leg.TransactionId.ShouldBe(2);
        after.Quantity.ShouldBe(30m);
        before.ShouldBe(new HoldingPosition(0m, 0m, null, null, true));
    }

    [Test]
    public void ThePosition_IsTheWalk_WhenAStoredCostDiffers()
    {
        // Ledger-check example 2 before B5: B2 stores −400 and should carry −520.
        var legs = Example2.Where(leg => leg.TransactionId <= 4).ToList();

        var position = HoldingWalk.PositionAt(legs, At(3, 21));

        position.ShouldBe(new HoldingPosition(320m, 2080m, null, null, false));
    }

    [Test]
    public void NoLeg_GivesNothingHeld()
    {
        HoldingWalk.PositionAt([], At(1, 1)).ShouldBe(new HoldingPosition(0m, 0m, null, null, false));
    }

    [Test]
    public void ThePosition_ChangesNoInput()
    {
        var legs = BackdatedExample2.ToList();
        var copy = legs.ToList();

        HoldingWalk.PositionAt(legs, At(4, 5));

        legs.ShouldBe(copy);
    }
}
