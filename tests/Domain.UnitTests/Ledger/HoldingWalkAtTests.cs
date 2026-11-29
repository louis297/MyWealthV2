using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.Ledger;
using MyWealthV2.Domain.Valuations;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.Ledger.LedgerExamples;

namespace MyWealthV2.Domain.UnitTests.Ledger;

/// <summary>Cost-on-a-past-day R3–R8: the holding walk cut at the end of a valuation day.</summary>
public class HoldingWalkAtTests
{
    private static DateTimeOffset EndOf(int month, int day) => LedgerDay.End(new DateOnly(2026, month, day));

    [TestCase(3, 9, 200, 2600)]
    [TestCase(3, 12, 160, 2080)]
    [TestCase(3, 17, 320, 2080)]
    [TestCase(3, 20, 350, 2380)]
    [TestCase(3, 25, 260, 1768)]
    [TestCase(3, 30, 230, 1495)]
    public void Example1_EachDay_WhateverCostA6Stores(int month, int day, decimal quantity, decimal cost)
    {
        foreach (var a6Cost in new[] { -585m, -612m })
        {
            var result = HoldingWalk.WalkAt(CostExample1(a6Cost), EndOf(month, day));

            (result.Quantity, result.Cost, result.Fault).ShouldBe((quantity, (decimal?)cost, (HoldingWalkFault?)null), $"A6 {a6Cost}");
        }
    }

    [Test]
    public void Example1_On25March_A5CountsAndA6ReleasesItsOwnAverage()
    {
        var result = HoldingWalk.WalkAt(CostExample1(), EndOf(3, 25));

        result.LeftOut.ShouldBe(0);
        var a6 = result.Steps.Single(step => step.Leg.TransactionId == 6);
        (a6.Releases, a6.ExpectedCost, a6.CostAfter).ShouldBe((true, (decimal?)-612m, (decimal?)1768m));
    }

    [Test]
    public void Example1_On30March_ThePairIsLeftOut_AndTheWalkIsThatOfNow()
    {
        var legs = CostExample1();

        var result = HoldingWalk.WalkAt(legs, EndOf(3, 30));

        result.LeftOut.ShouldBe(2);
        result.Steps.Select(step => step.Leg.TransactionId).ShouldBe([1, 2, 3, 4, 6]);
        var now = HoldingWalk.Walk(legs);
        (result.Quantity, result.Cost).ShouldBe((now.Quantity, now.Cost));
    }

    [Test]
    public void Example3_On5August_F1IsWalked_AndF3Releases750_ThoughItStores1000()
    {
        var result = HoldingWalk.WalkAt(CostExample3, EndOf(8, 5));

        (result.Quantity, result.Cost, result.LeftOut).ShouldBe((150m, (decimal?)2250m, 0));
        result.Steps.Single(step => step.Leg.TransactionId == 3).ExpectedCost.ShouldBe(-750m);
    }

    [Test]
    public void Example3_On6August_TheBrokenFillAndItsReversalAreLeftOut()
    {
        var result = HoldingWalk.WalkAt(CostExample3, EndOf(8, 6));

        (result.Quantity, result.Cost, result.LeftOut).ShouldBe((50m, (decimal?)1000m, 2));
    }

    [TestCase(6, 5, -20)]
    [TestCase(6, 12, 30)]
    public void Example4_AStockOutBeforeItsStockIn_IsAReleaseFromNothing(int month, int day, decimal quantity)
    {
        var result = HoldingWalk.WalkAt(Example3, EndOf(month, day));

        result.Quantity.ShouldBe(quantity);
        result.Cost.ShouldBeNull();
        result.Fault.ShouldNotBeNull().Kind.ShouldBe(HoldingWalkFaultKind.ReleaseFromNothing);
        result.Fault.Leg.TransactionId.ShouldBe(2);
    }

    [Test]
    public void ACutAfterEveryLeg_GivesTheResultOfWalk()
    {
        foreach (var legs in new[] { CostExample1(), CostExample1(-612m), CostExample3 })
        {
            var cut = HoldingWalk.WalkAt(legs, EndOf(12, 31));
            var walk = HoldingWalk.Walk(legs);

            cut.Steps.ShouldBe(walk.Steps);
            (cut.Quantity, cut.Cost, cut.LeftOut, cut.Fault).ShouldBe((walk.Quantity, walk.Cost, walk.LeftOut, walk.Fault));
        }
    }

    [Test]
    public void ALegBookedExactlyAtTheCut_IsNotInIt()
    {
        var legs = new[]
        {
            Leg(1, At(1, 5), TransactionType.StockIn, 100m, 1000m),
            Leg(2, new DateTimeOffset(2026, 1, 10, 0, 0, 0, TimeSpan.Zero), TransactionType.StockIn, 50m, 900m)
        };

        var result = HoldingWalk.WalkAt(legs, EndOf(1, 9));

        (result.Quantity, result.Cost).ShouldBe((100m, (decimal?)1000m));
        result.Steps.Count.ShouldBe(1);
    }

    [Test]
    public void AReversedSellWhoseReversalIsAfterTheCut_ReleasesAtItsOwnStep()
    {
        var legs = new[]
        {
            Leg(1, At(1, 2), TransactionType.StockIn, 100m, 1000m),
            Leg(2, At(1, 3), TransactionType.StockIn, 100m, 2000m),
            Leg(3, At(1, 4), TransactionType.Sell, -50m, -999m, reversed: true, pair: At(1, 10)),
            Leg(4, At(1, 10), TransactionType.Reversal, 50m, 999m, pair: At(1, 4))
        };

        var result = HoldingWalk.WalkAt(legs, EndOf(1, 5));

        (result.Quantity, result.Cost, result.LeftOut).ShouldBe((150m, (decimal?)2250m, 0));
        var sell = result.Steps.Single(step => step.Leg.TransactionId == 3);
        (sell.Releases, sell.ExpectedCost).ShouldBe((true, (decimal?)-750m));
    }

    [Test]
    public void AReversalInTheCutWhoseOriginalIsAfterIt_IsWalkedAsAFactLeg()
    {
        var original = new DateTimeOffset(2026, 1, 2, 0, 3, 0, TimeSpan.Zero);
        var reversal = new DateTimeOffset(2026, 1, 1, 23, 59, 0, TimeSpan.Zero);
        var legs = new[]
        {
            Leg(1, At(1, 1), TransactionType.StockIn, 100m, 1000m),
            Leg(2, original, TransactionType.StockIn, 30m, 300m, reversed: true, pair: reversal),
            Leg(3, reversal, TransactionType.Reversal, -30m, -300m, pair: original)
        };

        var result = HoldingWalk.WalkAt(legs, EndOf(1, 1));

        (result.Quantity, result.Cost, result.LeftOut).ShouldBe((70m, (decimal?)700m, 0));
        result.Quantity.ShouldBe(legs.Where(leg => leg.BookedAt < EndOf(1, 1)).Sum(leg => leg.Quantity));
        result.Steps.Single(step => step.Leg.TransactionId == 3).Releases.ShouldBeFalse();
        HoldingWalk.WalkAt(legs, EndOf(1, 2)).ShouldSatisfyAllConditions(
            later => later.Quantity.ShouldBe(100m),
            later => later.Cost.ShouldBe(1000m),
            later => later.LeftOut.ShouldBe(2));
    }

    [Test]
    public void APairIsLeftOut_WhenBothAreInTheCut_WhateverFallsBetweenThem()
    {
        var legs = new[]
        {
            Leg(1, At(1, 2), TransactionType.StockIn, 100m, 1000m, reversed: true, pair: At(1, 8)),
            Leg(2, At(1, 3), TransactionType.StockIn, 100m, 3000m),
            Leg(3, At(1, 5), TransactionType.StockOut, -40m, -800m),
            Leg(4, At(1, 6), TransactionType.Split, 60m, 0m),
            Leg(5, At(1, 8), TransactionType.Reversal, -100m, -1000m, pair: At(1, 2))
        };

        var result = HoldingWalk.WalkAt(legs, EndOf(1, 9));

        result.LeftOut.ShouldBe(2);
        result.Steps.Select(step => step.Leg.TransactionId).ShouldBe([2, 3, 4]);
        (result.Quantity, result.Cost).ShouldBe((120m, (decimal?)1800m));
    }

    [Test]
    public void TheQuantityAtTheEnd_IsTheSumOfTheLegsInTheCut()
    {
        foreach (var day in new[] { 9, 12, 17, 20, 25, 30 })
        {
            var legs = CostExample1();

            HoldingWalk.WalkAt(legs, EndOf(3, day)).Quantity
                .ShouldBe(legs.Where(leg => leg.BookedAt < EndOf(3, day)).Sum(leg => leg.Quantity), $"March {day}");
        }
    }

    [Test]
    public void AReversedLegWithoutPairBookedAt_IsRefused()
    {
        var legs = new[]
        {
            Leg(1, At(1, 2), TransactionType.StockIn, 100m, 1000m, reversed: true),
            Leg(2, At(1, 3), TransactionType.Reversal, -100m, -1000m)
        };

        Should.Throw<DomainException>(() => HoldingWalk.WalkAt(legs, EndOf(1, 9)));
    }

    [Test]
    public void TheInput_IsNotChanged()
    {
        var legs = CostExample1().ToList();
        var copy = legs.ToList();

        HoldingWalk.WalkAt(legs, EndOf(3, 25));

        legs.ShouldBe(copy);
    }
}
