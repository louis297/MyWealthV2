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
}
