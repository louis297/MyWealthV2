using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Ledger;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.Ledger.LedgerExamples;

namespace MyWealthV2.Domain.UnitTests.Ledger;

/// <summary>Ledger-check R3–R10, R13: the order, what is left out, fact legs and releasing legs.</summary>
public class HoldingWalkTests
{
    private static (int Id, decimal QuantityAfter, decimal? CostAfter, decimal? Expected, decimal Stored, bool Differs)[] Rows(
        HoldingWalkResult walk) =>
        walk.Steps.Select(step => (step.Leg.TransactionId, step.QuantityAfter, step.CostAfter, step.ExpectedCost, step.Leg.Cost,
            step.Differs)).ToArray();

    [Test]
    public void Example1_LeavesTheReversedPairOut_AndTheStockOutShouldCarryTheWholeCost()
    {
        var walk = HoldingWalk.Walk(Example1);

        Rows(walk).ShouldBe(
        [
            (2, 100m, 2000m, 2000m, 2000m, false),
            (3, 0m, 0m, -2000m, -1500m, true),
            (5, 10m, 100m, 100m, 100m, false)
        ]);
        walk.Steps.Select(step => step.Sequence).ShouldBe([1, 2, 3]);
        walk.Steps.Select(step => step.Releases).ShouldBe([false, true, false]);
        walk.Quantity.ShouldBe(10m);
        walk.Cost.ShouldBe(100m);
        walk.LeftOut.ShouldBe(2);
        walk.DifferingLegs.ShouldBe(1);
        walk.Fault.ShouldBeNull();
    }

    [Test]
    public void Example2_WalksByTheDates_AndTwoSalesDiffer()
    {
        var walk = HoldingWalk.Walk(Example2);

        Rows(walk).ShouldBe(
        [
            (1, 100m, 1000m, 1000m, 1000m, false),
            (3, 200m, 2600m, 1600m, 1600m, false),
            (2, 160m, 2080m, -520m, -400m, true),
            (4, 320m, 2080m, 0m, 0m, false),
            (7, 230m, 1495m, -585m, -618.75m, true)
        ]);
        walk.Quantity.ShouldBe(230m);
        walk.Cost.ShouldBe(1495m);
        walk.LeftOut.ShouldBe(2);
        walk.DifferingLegs.ShouldBe(2);
        walk.Fault.ShouldBeNull();
    }

    [Test]
    public void TheLegsAreSortedByBookedAtThenId_WhateverTheOrderOfTheInput()
    {
        var reversed = Example2.Reverse().ToList();
        var shuffled = Example2.OrderBy(leg => leg.TransactionId % 3).ThenByDescending(leg => leg.TransactionId).ToList();

        HoldingWalk.Walk(reversed).ShouldBe(HoldingWalk.Walk(Example2), new WalkComparer());
        HoldingWalk.Walk(shuffled).ShouldBe(HoldingWalk.Walk(Example2), new WalkComparer());
        HoldingWalk.Walk(shuffled).Steps.Select(step => step.Leg.TransactionId).ShouldBe([1, 3, 2, 4, 7]);
    }

    [Test]
    public void TwoLegsOfOneInstant_GoByTheId()
    {
        var instant = At(4, 1);
        var legs = new[]
        {
            Leg(9, instant, TransactionType.Sell, -10m, -100m),
            Leg(8, instant, TransactionType.Buy, 10m, 100m)
        };

        var walk = HoldingWalk.Walk(legs);

        walk.Steps.Select(step => step.Leg.TransactionId).ShouldBe([8, 9]);
        walk.Fault.ShouldBeNull();
        walk.Quantity.ShouldBe(0m);
        walk.Cost.ShouldBe(0m);
    }

    [Test]
    public void AReversedTransactionAndItsReversal_AreLeftOutWhereverTheyFall_AndCounted()
    {
        // The pair surrounds a sale, and the Reversal falls after a later purchase.
        var legs = new[]
        {
            Leg(1, At(5, 1), TransactionType.Buy, 100m, 1000m),
            Leg(2, At(5, 2), TransactionType.Buy, 50m, 900m, reversed: true),
            Leg(3, At(5, 3), TransactionType.Sell, -10m, -100m),
            Leg(5, At(5, 4), TransactionType.Buy, 10m, 120m),
            Leg(4, At(5, 9), TransactionType.Reversal, -50m, -900m)
        };

        var walk = HoldingWalk.Walk(legs);

        walk.Steps.Select(step => step.Leg.TransactionId).ShouldBe([1, 3, 5]);
        walk.LeftOut.ShouldBe(2);
        walk.Quantity.ShouldBe(legs.Sum(leg => leg.Quantity));
        walk.Steps[1].ExpectedCost.ShouldBe(-100m);
        walk.Steps[1].Differs.ShouldBeFalse();
        HoldingWalk.IsLeftOut(legs[1]).ShouldBeTrue();
        HoldingWalk.IsLeftOut(legs[4]).ShouldBeTrue();
        HoldingWalk.IsLeftOut(legs[0]).ShouldBeFalse();
    }

    [Test]
    public void OnlyASell_AStockOut_AndACancellationOfUnits_Release()
    {
        foreach (var type in Enum.GetValues<TransactionType>())
        {
            HoldingWalk.IsReleasing(type).ShouldBe(type is TransactionType.Sell or TransactionType.StockOut or TransactionType.UnitCancellation, type.ToString());
        }
    }

    [Test]
    public void EveryFactLegOfTheTable_CarriesItsStoredCost_AndNeverDiffers()
    {
        var legs = new[]
        {
            Leg(1, At(7, 1), TransactionType.OpeningHoldings, 100m, 1000m),
            Leg(2, At(7, 2), TransactionType.StockIn, 10m, 150m),
            Leg(3, At(7, 3), TransactionType.Buy, 10m, 125.5m),
            Leg(4, At(7, 4), TransactionType.Dividend, 2m, 30m),
            Leg(5, At(7, 5), TransactionType.Split, 122m, 0m),
            Leg(6, At(7, 6), TransactionType.Bonus, 12m, 0m),
            Leg(7, At(7, 7), TransactionType.Scrip, 3m, 0m),
            // An adjustment that lowers a holding is a fact in both its numbers (R6, adjustments R13).
            Leg(8, At(7, 8), TransactionType.Adjustment, -9m, -7.25m)
        };

        var walk = HoldingWalk.Walk(legs);

        walk.Steps.ShouldAllBe(step => !step.Releases && !step.Differs && step.ExpectedCost == step.Leg.Cost);
        walk.Quantity.ShouldBe(250m);
        walk.Cost.ShouldBe(1298.25m);
        walk.Fault.ShouldBeNull();
    }

    [Test]
    public void AHoldingWrittenInTheOrderOfItsDates_HasNoDifferingLeg()
    {
        var legs = Posted(
            (TransactionType.Buy, 100m, 1000m),
            (TransactionType.Sell, -33m, 0m),
            (TransactionType.Buy, 50m, 777.77m),
            (TransactionType.Split, 117m, 0m),
            (TransactionType.StockOut, -7m, 0m),
            (TransactionType.Sell, -100m, 0m),
            (TransactionType.StockIn, 1m, 3.3333m),
            (TransactionType.Sell, -128m, 0m));

        var walk = HoldingWalk.Walk(legs);

        walk.DifferingLegs.ShouldBe(0);
        walk.Quantity.ShouldBe(0m);
        walk.Cost.ShouldBe(0m);
        walk.Cost.ShouldBe(legs.Sum(leg => leg.Cost));
    }

    [Test]
    public void AReleaseOfEverything_Leaves0And0()
    {
        var walk = HoldingWalk.Walk(
        [
            Leg(1, At(8, 1), TransactionType.Buy, 3m, 1000m),
            Leg(2, At(8, 2), TransactionType.Sell, -1m, -333.3333m),
            Leg(3, At(8, 3), TransactionType.Sell, -2m, -666.6667m)
        ]);

        walk.Steps.Select(step => step.ExpectedCost).ShouldBe([1000m, -333.3333m, -666.6667m]);
        walk.Quantity.ShouldBe(0m);
        walk.Cost.ShouldBe(0m);
        walk.DifferingLegs.ShouldBe(0);
    }

    [Test]
    public void TheQuantityAtTheEnd_EqualsTheSumOfEveryLeg()
    {
        foreach (var legs in new[] { Example1, Example2 })
        {
            HoldingWalk.Walk(legs).Quantity.ShouldBe(legs.Sum(leg => leg.Quantity));
        }
    }

    [Test]
    public void AnEmptyInput_EndsAt0And0()
    {
        var walk = HoldingWalk.Walk([]);

        walk.Steps.ShouldBeEmpty();
        walk.Quantity.ShouldBe(0m);
        walk.Cost.ShouldBe(0m);
        walk.LeftOut.ShouldBe(0);
        walk.Fault.ShouldBeNull();
    }

    [Test]
    public void AWalk_ChangesNoInput_AndTwoWalksAgree()
    {
        var legs = Example2.ToList();
        var copy = legs.ToList();

        var first = HoldingWalk.Walk(legs);
        var second = HoldingWalk.Walk(legs);

        legs.ShouldBe(copy);
        second.ShouldBe(first, new WalkComparer());
    }

    /// <summary>
    /// Legs as posting writes them when the order of writing is the order of the dates: a release takes
    /// <see cref="AverageCost.Release"/> of the running sum, as <c>Transaction.PostSell</c> does from the row.
    /// </summary>
    private static List<HoldingLeg> Posted(params (TransactionType Type, decimal Quantity, decimal Cost)[] entries)
    {
        var legs = new List<HoldingLeg>();
        decimal quantity = 0m, cost = 0m;
        foreach (var (type, change, given) in entries)
        {
            var stored = IsSale(type)
                ? -AverageCost.Release(cost, -change, quantity, 4)
                : given;
            quantity += change;
            cost += stored;
            legs.Add(Leg(legs.Count + 1, At(9, legs.Count + 1), type, change, stored));
        }

        return legs;
    }

    private static bool IsSale(TransactionType type) =>
        type is TransactionType.Sell or TransactionType.StockOut;

    private sealed class WalkComparer : IEqualityComparer<HoldingWalkResult>
    {
        public bool Equals(HoldingWalkResult? x, HoldingWalkResult? y) =>
            x is not null && y is not null
                          && x.Steps.SequenceEqual(y.Steps)
                          && x.Quantity == y.Quantity && x.Cost == y.Cost && x.LeftOut == y.LeftOut && x.Fault == y.Fault;

        public int GetHashCode(HoldingWalkResult obj) => obj.Steps.Count;
    }
}
