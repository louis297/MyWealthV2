using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Ledger;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Transactions;

/// <summary>
/// Reverse-in-any-order R8–R12, R19, R30: the holding check of a hand reverse. The refusals are ordinary 400s under the
/// empty <c>errors</c> key, thrown inside the command's database transaction, so a refusal writes nothing.
/// </summary>
internal static class ReverseHoldingCheck
{
    /// <summary>
    /// R8–R12: checks every holding the original has a security leg on, from the legs read under the Account lock, before
    /// anything is written. One holding that fails refuses the whole reverse.
    /// </summary>
    public static async Task EnsureAsync(
        IApplicationDbContext db,
        int tenantId,
        int transactionId,
        IEnumerable<(int AccountId, int InstrumentId)> holdings,
        CancellationToken cancellationToken)
    {
        foreach (var (accountId, instrumentId) in holdings.Distinct())
        {
            var legs = await HoldingPositions.ReadLegsAsync(db, tenantId, accountId, instrumentId, cancellationToken);
            Ensure(HoldingReverse.Check(legs, transactionId));
        }
    }

    /// <summary>R30: the message of the first rule that refuses.</summary>
    public static void Ensure(HoldingReverseCheck check)
    {
        if (check.LaterStatedQuantity is { } stated)
        {
            throw Refuse(
                $"A split, bonus or scrip booked on {EntryCashCheck.DateOf(stated.BookedAt)} (UTC) set this holding to a stated "
                + "quantity. Reverse it first, reverse this transaction, then enter it again.");
        }

        if (check.Fault is { } fault)
        {
            throw Refuse(check.FaultAlready
                ? EntryHoldingCheck.CannotBeWalkedMessage(fault.Leg.BookedAt)
                : DependsMessage(fault.Leg.BookedAt));
        }

        if (!check.Balanced)
        {
            throw Refuse(EntryHoldingCheck.UnbalancedMessage);
        }
    }

    /// <summary>R19: the plan of the ledger replay after the Reversal is neither <c>Fault</c> nor <c>Unbalanced</c>. It
    /// does not occur after the check; when it does the reverse is refused and nothing is written.</summary>
    public static void EnsureRebuilt(HoldingRebuildPlan plan)
    {
        if (plan.Outcome == HoldingRebuildOutcome.Unbalanced)
        {
            throw Refuse(EntryHoldingCheck.UnbalancedMessage);
        }

        if (plan.Outcome == HoldingRebuildOutcome.Fault)
        {
            throw Refuse(EntryHoldingCheck.CannotBeWalkedMessage(plan.Check.Walk.Fault!.Leg.BookedAt));
        }
    }

    private static string DependsMessage(DateTimeOffset bookedAt) =>
        $"A later transaction on this holding, booked on {EntryCashCheck.DateOf(bookedAt)} (UTC), depends on this one. "
        + "Reverse that transaction first.";

    private static ValidationException Refuse(string message) => new([new ValidationFailure(string.Empty, message)]);
}
