using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.Accounts;

/// <summary>
/// Client money accounts R17: opens a Custodial account with a deposit reference that is unique on the platform. Draws again
/// when a reference is already used (a), and builds the account again when the save hits the unique index because another open
/// drew the same reference at the same time (b). Every draw counts towards <see cref="MaxDraws"/>.
/// </summary>
internal static class DepositReferenceDraw
{
    /// <summary>At most five draws per request.</summary>
    private const int MaxDraws = 5;

    /// <summary>Adds and saves the account that <paramref name="open"/> makes with a drawn reference.</summary>
    public static async Task<Account> SaveNewAsync(
        IApplicationDbContext db,
        IDepositReferenceSource source,
        Func<DepositReference, Account> open,
        CancellationToken cancellationToken)
    {
        var draws = 0;
        while (true)
        {
            var account = open(await DrawUnusedAsync(db, source, () => ++draws, cancellationToken));
            db.Accounts.Add(account);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return account;
            }
            catch (DepositReferenceTakenException) when (draws < MaxDraws)
            {
                db.ClearTrackedChanges();
            }
        }
    }

    /// <summary>
    /// Draws until the reference is unused in every tenant (R17 a). <paramref name="countDraw"/> counts each draw
    /// and returns the running total; the draw that reaches <see cref="MaxDraws"/> is the last.
    /// </summary>
    private static async Task<DepositReference> DrawUnusedAsync(
        IApplicationDbContext db, IDepositReferenceSource source, Func<int> countDraw, CancellationToken cancellationToken)
    {
        while (true)
        {
            var draw = countDraw();
            var reference = source.Next();
            var used = await db.Accounts.IgnoreQueryFilters().AsNoTracking()
                .AnyAsync(row => row.DepositReference! == reference, cancellationToken);
            if (!used)
            {
                return reference;
            }

            if (draw >= MaxDraws)
            {
                throw new InvalidOperationException($"{MaxDraws} deposit references in a row were already used.");
            }
        }
    }
}
