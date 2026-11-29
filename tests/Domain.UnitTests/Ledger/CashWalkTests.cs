using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Ledger;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.Ledger.LedgerExamples;

namespace MyWealthV2.Domain.UnitTests.Ledger;

/// <summary>Ledger-check R14–R16: one step per Transaction, as booked, the first step below 0.</summary>
public class CashWalkTests
{
    private static CashWalkLeg Cash(int id, DateTimeOffset bookedAt, TransactionType type, decimal amount) =>
        new(id, PublicId(id), bookedAt, type, amount);

    [Test]
    public void Example3_TheFirstStepBelow0IsK2_AndTheBalanceEndsAt600()
    {
        var legs = new[]
        {
            Cash(3, At(6, 10, 2), TransactionType.TransferIn, 1000.00m),
            Cash(4, At(6, 1, 2), TransactionType.TransferOut, -400.00m)
        };

        var walk = CashWalk.Walk(legs);

        walk.Steps.Select(step => (step.Sequence, step.TransactionId, step.Amount, step.BalanceAfter))
            .ShouldBe([(1, 4, -400.00m, -400.00m), (2, 3, 1000.00m, 600.00m)]);
        walk.Balance.ShouldBe(600.00m);
        walk.FirstBelowZero.ShouldNotBeNull();
        walk.FirstBelowZero.TransactionId.ShouldBe(4);
        walk.FirstBelowZero.TransactionPublicId.ShouldBe(PublicId(4));
        walk.FirstBelowZero.BookedAt.ShouldBe(At(6, 1, 2));
        walk.FirstBelowZero.Type.ShouldBe(TransactionType.TransferOut);
        walk.FirstBelowZero.BalanceAfter.ShouldBe(-400.00m);
    }

    [Test]
    public void TheLegsOfOneTransaction_AreOneStep()
    {
        // A Buy with its fee: 1,000.00 goes out with 10.00 of fee, and only the sum is a step.
        var legs = new[]
        {
            Cash(1, At(1, 1), TransactionType.TransferIn, 1005.00m),
            Cash(2, At(1, 2), TransactionType.Buy, -1000.00m),
            Cash(2, At(1, 2), TransactionType.Buy, -10.00m)
        };

        var walk = CashWalk.Walk(legs);

        walk.Steps.Select(step => (step.TransactionId, step.Amount, step.BalanceAfter))
            .ShouldBe([(1, 1005.00m, 1005.00m), (2, -1010.00m, -5.00m)]);
        walk.FirstBelowZero!.TransactionId.ShouldBe(2);
    }

    [Test]
    public void AReversedDepositThatWasSpentAndEarnedBack_GivesNoStepBelow0()
    {
        // R15: as booked the balance runs 1,000.00, 0.00, 1,100.00, 100.00.
        var legs = new[]
        {
            Cash(1, At(2, 1), TransactionType.TransferIn, 1000.00m),
            Cash(2, At(2, 2), TransactionType.Buy, -1000.00m),
            Cash(3, At(2, 3), TransactionType.Sell, 1100.00m),
            Cash(4, At(2, 4), TransactionType.Reversal, -1000.00m)
        };

        var walk = CashWalk.Walk(legs);

        walk.Steps.Select(step => step.BalanceAfter).ShouldBe([1000.00m, 0.00m, 1100.00m, 100.00m]);
        walk.FirstBelowZero.ShouldBeNull();
        walk.Balance.ShouldBe(100.00m);
    }

    [Test]
    public void AStepAtExactly0_IsNotBelow0()
    {
        var walk = CashWalk.Walk(
        [
            Cash(1, At(3, 1), TransactionType.TransferIn, 50m),
            Cash(2, At(3, 2), TransactionType.TransferOut, -50m)
        ]);

        walk.Steps.Count.ShouldBe(2);
        walk.Steps[1].BalanceAfter.ShouldBe(0m);
        walk.FirstBelowZero.ShouldBeNull();
    }

    [Test]
    public void TheBalanceAtTheEnd_IsTheSumOfTheAmounts_AndIsNotRounded()
    {
        var legs = new[]
        {
            Cash(5, At(4, 3), TransactionType.Interest, 0.00015m),
            Cash(1, At(4, 1), TransactionType.TransferIn, 10.12345m),
            Cash(2, At(4, 1), TransactionType.TransferOut, -3.3m),
            Cash(9, At(4, 2), TransactionType.Sell, 7.0001m)
        };

        var walk = CashWalk.Walk(legs);

        walk.Balance.ShouldBe(legs.Sum(leg => leg.Amount));
        walk.Balance.ShouldBe(13.8237m);
        walk.Steps.Select(step => step.TransactionId).ShouldBe([1, 2, 9, 5]);
        walk.Steps.Select(step => step.Sequence).ShouldBe([1, 2, 3, 4]);
    }

    [Test]
    public void NoSteps_Give0AndNone()
    {
        var walk = CashWalk.Walk([]);

        walk.Steps.ShouldBeEmpty();
        walk.Balance.ShouldBe(0m);
        walk.FirstBelowZero.ShouldBeNull();
    }

    /// <summary>Backdated-entries example 3: the cash of F3 with one entry, id 6, in its place.</summary>
    private static CashWalkLeg[] Example3With(DateTimeOffset bookedAt, decimal amount) =>
    [
        Cash(1, At(5, 1), TransactionType.TransferIn, 3000m),
        Cash(2, At(5, 2), TransactionType.Buy, -1000m),
        Cash(3, At(5, 10), TransactionType.Sell, 1200m),
        Cash(4, At(5, 20), TransactionType.Buy, -1100m),
        Cash(5, At(5, 25), TransactionType.TransferIn, 4000m),
        Cash(6, bookedAt, TransactionType.TransferOut, amount)
    ];

    [Test]
    public void FirstBelowZeroFrom_Example3_TheEntrysOwnStep()
    {
        var step = CashWalk.Walk(Example3With(At(5, 5), -2500m)).FirstBelowZeroFrom(6);

        step.ShouldNotBeNull();
        (step.TransactionId, step.BalanceAfter).ShouldBe((6, -500m));
    }

    [Test]
    public void FirstBelowZeroFrom_Example3_ALaterStep()
    {
        var step = CashWalk.Walk(Example3With(At(5, 15), -2500m)).FirstBelowZeroFrom(6);

        step.ShouldNotBeNull();
        (step.TransactionId, step.BookedAt, step.BalanceAfter).ShouldBe((4, At(5, 20), -400m));
    }

    [TestCase(5, 15, -700)]
    [TestCase(5, 26, -2500)]
    public void FirstBelowZeroFrom_Example3_TheAcceptedEntries_HaveNone(int month, int day, decimal amount)
    {
        CashWalk.Walk(Example3With(At(month, day), amount)).FirstBelowZeroFrom(6).ShouldBeNull();
    }

    [Test]
    public void FirstBelowZeroFrom_AStepBelow0BeforeTheTransaction_IsNotAnswered()
    {
        var legs = new[]
        {
            Cash(1, At(6, 10, 2), TransactionType.TransferIn, 1000m),
            Cash(2, At(6, 1, 2), TransactionType.TransferOut, -400m),
            Cash(3, At(6, 20), TransactionType.TransferOut, -100m)
        };

        var walk = CashWalk.Walk(legs);

        walk.FirstBelowZero!.TransactionId.ShouldBe(2);
        walk.FirstBelowZeroFrom(3).ShouldBeNull();
        walk.FirstBelowZeroFrom(2)!.TransactionId.ShouldBe(2);
    }

    [Test]
    public void FirstBelowZeroFrom_AStepAtExactly0_IsNotBelow0()
    {
        var legs = new[]
        {
            Cash(1, At(1, 1), TransactionType.TransferIn, 100m),
            Cash(2, At(1, 2), TransactionType.TransferOut, -100m)
        };

        CashWalk.Walk(legs).FirstBelowZeroFrom(2).ShouldBeNull();
    }

    [Test]
    public void FirstBelowZeroFrom_ATransactionWithNoStep_HasNone()
    {
        var legs = new[] { Cash(1, At(1, 2), TransactionType.TransferOut, -100m) };

        CashWalk.Walk(legs).FirstBelowZeroFrom(9).ShouldBeNull();
    }

    /// <summary>Reverse-in-any-order example 3: the cash of G3, V1…V5, with ids 1 to 5.</summary>
    private static CashWalkLeg[] ReverseExample3Cash =>
    [
        Cash(1, At(5, 1), TransactionType.TransferIn, 3000m),
        Cash(2, At(5, 2), TransactionType.Buy, -1000m),
        Cash(3, At(5, 10), TransactionType.Sell, 1200m),
        Cash(4, At(5, 20), TransactionType.Buy, -2200m),
        Cash(5, At(5, 25), TransactionType.TransferIn, 4000m)
    ];

    private static CashWalkResult WalkWithout(int transactionId) =>
        CashWalk.Walk(ReverseExample3Cash.Where(leg => leg.TransactionId != transactionId));

    [Test]
    public void FirstBelowZeroAfter_Example3_WithoutV3_IsTheStepOfV4()
    {
        var step = WalkWithout(3).FirstBelowZeroAfter(At(5, 10), 3);

        step.ShouldNotBeNull();
        (step.TransactionId, step.BookedAt, step.BalanceAfter).ShouldBe((4, At(5, 20), -200m));
    }

    [Test]
    public void FirstBelowZeroAfter_Example3_WithoutV1_IsTheStepOfV2()
    {
        var step = WalkWithout(1).FirstBelowZeroAfter(At(5, 1), 1);

        step.ShouldNotBeNull();
        (step.TransactionId, step.BalanceAfter).ShouldBe((2, -1000m));
    }

    [Test]
    public void FirstBelowZeroAfter_Example3_WithoutV5_HasNone()
    {
        WalkWithout(5).FirstBelowZeroAfter(At(5, 25), 5).ShouldBeNull();
    }

    [Test]
    public void FirstBelowZeroAfter_AStepBelow0BeforeThePlace_IsNotAnswered()
    {
        var legs = new[]
        {
            Cash(1, At(6, 1), TransactionType.TransferOut, -400m),
            Cash(2, At(6, 10), TransactionType.TransferIn, 1000m),
            Cash(4, At(6, 20), TransactionType.TransferOut, -500m),
            Cash(5, At(6, 25), TransactionType.TransferOut, -100m)
        };

        var walk = CashWalk.Walk(legs);

        walk.FirstBelowZero!.TransactionId.ShouldBe(1);
        walk.FirstBelowZeroAfter(At(6, 5), 3).ShouldBeNull();
        walk.FirstBelowZeroAfter(At(5, 31), 3)!.TransactionId.ShouldBe(1);
    }

    [Test]
    public void FirstBelowZeroAfter_AStepOfTheSameInstant_WithALowerIdIsBefore_AndWithAHigherIdAfter()
    {
        var legs = new[]
        {
            Cash(1, At(7, 1), TransactionType.TransferIn, 100m),
            Cash(2, At(7, 5), TransactionType.TransferOut, -300m),
            Cash(4, At(7, 5), TransactionType.TransferOut, -50m)
        };

        var walk = CashWalk.Walk(legs);

        walk.FirstBelowZeroAfter(At(7, 5), 3)!.TransactionId.ShouldBe(4);
        walk.FirstBelowZeroAfter(At(7, 5), 1)!.TransactionId.ShouldBe(2);
    }

    [Test]
    public void FirstBelowZeroAfter_AStepAtExactly0_IsNotBelow0()
    {
        var legs = new[]
        {
            Cash(1, At(1, 1), TransactionType.TransferIn, 100m),
            Cash(3, At(1, 3), TransactionType.TransferOut, -100m)
        };

        CashWalk.Walk(legs).FirstBelowZeroAfter(At(1, 2), 2).ShouldBeNull();
    }
}
