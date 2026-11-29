using FluentValidation.Results;
using MyWealthV2.Domain.Ledger;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Transactions;

/// <summary>
/// Backdated entries R13, R16, R17, R19, R35: the holding check of a hand entry on an External account. The refusals are
/// ordinary 400s under the empty <c>errors</c> key, thrown inside the command's database transaction.
/// </summary>
internal static class EntryHoldingCheck
{
    public const string UnbalancedMessage =
        "This holding cannot be rebuilt: a reversed transaction and its reversal do not cancel.";

    /// <summary>R17: a fault before the place leaves the position with no cost, and the entry cannot remove it.</summary>
    public static void EnsureWalkable(HoldingPosition position)
    {
        if (position.FaultBefore is { } fault)
        {
            throw Refuse(CannotBeWalkedMessage(fault.Leg.BookedAt));
        }
    }

    /// <summary>R16: an entry with a security leg that falls before a <c>Split</c>, <c>Bonus</c> or <c>Scrip</c> of its
    /// holding. Such a leg stores a change worked out from a stated total, which nothing restates.</summary>
    public static void EnsureNoLaterStatedQuantity(HoldingPosition position)
    {
        if (position.LaterStatedQuantity is { } stated)
        {
            throw Refuse(
                $"A split, bonus or scrip booked on {EntryCashCheck.DateOf(stated.BookedAt)} (UTC) set this holding to a stated "
                + "quantity. Reverse it, enter this transaction, then enter it again.");
        }
    }

    /// <summary>R13: a <c>Sell</c> or a <c>StockOut</c> of more than was held at the place of a backdated entry. An
    /// entry that is not backdated gets the message of now from the factory.</summary>
    public static void EnsureHeld(HoldingPosition position, decimal quantity, DateTimeOffset bookedAt)
    {
        if (position.Backdated && (position.Quantity <= 0m || quantity > position.Quantity))
        {
            throw Refuse($"Quantity cannot exceed the quantity held on {EntryCashCheck.DateOf(bookedAt)} (UTC).");
        }
    }

    /// <summary>R19: the plan of the ledger replay the entry ends with is neither <c>Fault</c> nor <c>Unbalanced</c>. A
    /// fault that the walk without the entry has too was there before it; any other fault is the entry's.</summary>
    public static void EnsureRebuilt(HoldingRebuildPlan plan, int entryTransactionId)
    {
        if (plan.Outcome == HoldingRebuildOutcome.Unbalanced)
        {
            throw Refuse(UnbalancedMessage);
        }

        if (plan.Outcome != HoldingRebuildOutcome.Fault)
        {
            return;
        }

        var without = HoldingWalk.Walk(plan.Check.Walk.Steps
            .Select(step => step.Leg)
            .Where(leg => leg.TransactionId != entryTransactionId));
        throw Refuse(without.Fault is { } earlier
            ? CannotBeWalkedMessage(earlier.Leg.BookedAt)
            : $"This entry would leave the holding below zero on {EntryCashCheck.DateOf(plan.Check.Walk.Fault!.Leg.BookedAt)} (UTC).");
    }

    private static string CannotBeWalkedMessage(DateTimeOffset bookedAt) =>
        $"The history of this holding cannot be walked from {EntryCashCheck.DateOf(bookedAt)} (UTC). "
        + "Enter the missing earlier transaction, or reverse the one booked then.";

    private static ValidationException Refuse(string message) => new([new ValidationFailure(string.Empty, message)]);
}
