using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Ledger;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Transactions;

/// <summary>
/// Reverse-in-any-order R13–R16, R30: the cash check of a hand reverse on an External account. Runs inside the
/// command's database transaction and under the Account locks, before anything is written.
/// </summary>
internal static class ReverseCashCheck
{
    /// <summary>
    /// For each leg account on which the step of <paramref name="original"/> is above 0 (R13), walks the cash of the
    /// Account with every reversed pair and the original left out (R14), and refuses the reverse when a balance after
    /// the place of the original is below 0 (R15). Each Account is judged by its own leg (R16).
    /// </summary>
    public static async Task EnsureAsync(
        IApplicationDbContext db,
        int tenantId,
        Transaction original,
        CancellationToken cancellationToken)
    {
        foreach (var account in original.CashLegs.GroupBy(leg => leg.AccountId))
        {
            // R13: a reverse of a step that took cash or moved none lowers no balance.
            if (account.Sum(leg => leg.Amount) <= 0m)
            {
                continue;
            }

            var legs = await EntryCashCheck.ReadAsync(db, tenantId, account.Key, leaveReversedPairOut: true, cancellationToken);
            var walk = CashWalk.Walk(legs.Where(leg => leg.TransactionId != original.Id));
            if (walk.FirstBelowZeroAfter(original.BookedAt, original.Id) is { } below)
            {
                throw new ValidationException([
                    new ValidationFailure(
                        string.Empty,
                        $"Reversing this transaction would leave the cash balance below zero on {EntryCashCheck.DateOf(below.BookedAt)} (UTC).")
                ]);
            }
        }
    }
}
