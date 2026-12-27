using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.ManagedFunds.Charges;

/// <summary>What the writes of a rate, of an expense and of a pricing error share (docs/features/fund-charges.md R1, R5, R8 to R10;
/// docs/features/fund-pricing-errors.md R12).</summary>
internal static class FundChargeWrites
{
    /// <summary>Runs <paramref name="write"/> on the caller's fund in one database transaction under the lock on the fund, and
    /// saves: 404 for a fund that is not of the caller's Tenant, 400 for a Closed one unless <paramref name="requireOpen"/> is false, 409 when a row it read has changed
    /// since.</summary>
    public static async Task RunAsync(
        IApplicationDbContext db,
        ICurrentUser currentUser,
        Guid fundId,
        Func<ManagedFund, CancellationToken, Task> write,
        CancellationToken cancellationToken,
        bool requireOpen = true)
    {
        var id = (await ManagedFundRules.FindOwnAsync(db, currentUser, fundId, cancellationToken)).Id;
        try
        {
            await db.ExecuteInTransactionAsync(async token =>
            {
                // A retried transaction starts from the database, not from what the failed one left tracked.
                db.ClearTrackedChanges();
                await db.LockManagedFundAsync(id, token);
                var fund = await db.ManagedFunds.SingleAsync(row => row.Id == id, token);
                if (requireOpen)
                {
                    ManagedFundRules.Apply(fund.EnsureOpen);
                }

                await write(fund, token);
                await db.SaveChangesAsync(token);
            }, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyException();
        }
    }

    /// <summary>409 <c>stale_row_version</c> when <paramref name="rowVersion"/> is not the <paramref name="stored"/>
    /// one.</summary>
    public static void EnsureCurrent(byte[]? stored, string? rowVersion)
    {
        if (!string.Equals(Convert.ToBase64String(stored ?? []), rowVersion, StringComparison.Ordinal))
        {
            throw new ConcurrencyException();
        }
    }

    /// <summary>The person who calls.</summary>
    public static int PersonId(ICurrentUser currentUser) => currentUser.Person?.Id ?? throw new ForbiddenAccessException();
}
