using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.Ledger;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.Ledger.LedgerExamples;

namespace MyWealthV2.Domain.UnitTests.Ledger;

/// <summary>Reverse-in-any-order R8–R10: the reverse check of one holding (examples 1, 3 and 4).</summary>
public class HoldingReverseCheckTests
{
    [Test]
    public void Example1_TheReverseOfP1_HasNoFault()
    {
        var check = HoldingReverse.Check(ReverseExample1(), 1);

        check.ShouldBe(new HoldingReverseCheck(null, null, false, true));
        check.Allowed.ShouldBeTrue();
    }

    [Test]
    public void Example3_TheReverseOfV2_FindsV3ReleasingFromNothing_ThatWasNotThereBefore()
    {
        var check = HoldingReverse.Check(ReverseExample3, 2);

        check.Fault.ShouldNotBeNull();
        check.Fault.Kind.ShouldBe(HoldingWalkFaultKind.ReleaseFromNothing);
        check.Fault.Leg.TransactionId.ShouldBe(3);
        check.FaultAlready.ShouldBeFalse();
        check.Balanced.ShouldBeTrue();
        check.Allowed.ShouldBeFalse();
    }

    [Test]
    public void Example3_TheReverseOfV4_HasNoFault()
    {
        var check = HoldingReverse.Check(ReverseExample3, 4);

        check.ShouldBe(new HoldingReverseCheck(null, null, false, true));
        check.Allowed.ShouldBeTrue();
    }

    [TestCase(TransactionType.Split)]
    [TestCase(TransactionType.Bonus)]
    [TestCase(TransactionType.Scrip)]
    public void Example4_TheReverseOfW1_FindsTheLaterStatedQuantityW2(TransactionType stated)
    {
        var check = HoldingReverse.Check(ReverseExample4(stated), 1);

        check.LaterStatedQuantity.ShouldNotBeNull();
        check.LaterStatedQuantity.TransactionId.ShouldBe(2);
        check.Fault.ShouldBeNull();
        check.Allowed.ShouldBeFalse();
    }

    [TestCase(3)]
    [TestCase(2)]
    public void Example4_TheReverseOfW3OrOfW2_FindsNoLaterStatedQuantity(int transactionId)
    {
        var check = HoldingReverse.Check(ReverseExample4(), transactionId);

        check.ShouldBe(new HoldingReverseCheck(null, null, false, true));
        check.Allowed.ShouldBeTrue();
    }

    [Test]
    public void Example4_AfterW2IsReversed_W1HasNoLaterStatedQuantity()
    {
        var legs = Reversed(ReverseExample4(), 2, 5);

        var check = HoldingReverse.Check(legs, 1);

        check.ShouldBe(new HoldingReverseCheck(null, null, false, true));
    }

    [Test]
    public void ASplitWrittenBeforeTheOriginal_AndBookedAfterIt_IsNotCounted()
    {
        var legs = new[]
        {
            Leg(1, At(6, 2), TransactionType.StockIn, 100m, 1000m),
            Leg(2, At(6, 10), TransactionType.Split, 100m, 0m),
            Leg(3, At(6, 5), TransactionType.StockIn, 50m, 500m)
        };

        var check = HoldingReverse.Check(legs, 3);

        check.LaterStatedQuantity.ShouldBeNull();
        check.Allowed.ShouldBeTrue();
    }

    [Test]
    public void AHoldingWithAFault_AnOriginalAfterTheFault_GivesTheSameFault_ThatWasThereBefore()
    {
        var legs = Example3.Append(Leg(3, At(6, 15), TransactionType.StockIn, 10m, 100m)).ToList();

        var check = HoldingReverse.Check(legs, 3);

        check.Fault.ShouldNotBeNull();
        check.Fault.Kind.ShouldBe(HoldingWalkFaultKind.ReleaseFromNothing);
        check.Fault.Leg.TransactionId.ShouldBe(2);
        check.FaultAlready.ShouldBeTrue();
        check.Allowed.ShouldBeFalse();
    }

    [Test]
    public void AHoldingWithAFault_TheReverseOfTheLegThatBreaksTheWalk_GivesNoFault()
    {
        var check = HoldingReverse.Check(Example3, 2);

        check.ShouldBe(new HoldingReverseCheck(null, null, false, true));
        check.Allowed.ShouldBeTrue();
    }

    [TestCase(-100, -900, TestName = "APairThatDoesNotCancelInCost_IsNotBalanced")]
    [TestCase(-90, -1000, TestName = "APairThatDoesNotCancelInQuantity_IsNotBalanced")]
    public void APairThatDoesNotCancel_IsNotBalanced(decimal quantity, decimal cost)
    {
        var legs = new[]
        {
            Leg(1, At(2, 2), TransactionType.StockIn, 100m, 1000m, reversed: true),
            Leg(2, At(2, 5), TransactionType.Reversal, quantity, cost),
            Leg(3, At(2, 6), TransactionType.StockIn, 10m, 100m)
        };

        var check = HoldingReverse.Check(legs, 3);

        check.Balanced.ShouldBeFalse();
        check.Fault.ShouldBeNull();
        check.Allowed.ShouldBeFalse();
    }

    [TestCase(99, TestName = "ATransactionWithNoLegAmongTheLegs_IsRefused")]
    [TestCase(5, TestName = "AReversalAmongTheLegs_IsRefused")]
    [TestCase(2, TestName = "AReversedTransactionAmongTheLegs_IsRefused")]
    public void ATransactionWithNoWalkedLeg_IsRefused(int transactionId)
    {
        var legs = Reversed(ReverseExample4(), 2, 5);

        Should.Throw<DomainException>(() => HoldingReverse.Check(legs, transactionId));
    }

    [Test]
    public void TheInput_IsNotChanged()
    {
        var legs = ReverseExample3.ToList();
        var copy = legs.ToList();

        HoldingReverse.Check(legs, 2);

        legs.ShouldBe(copy);
    }
}
