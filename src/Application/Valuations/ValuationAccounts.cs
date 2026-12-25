using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.Valuations;

/// <summary>The Account a valuation read is for (account-valuation R1, valuation-run R1).</summary>
internal static class ValuationAccounts
{
    /// <summary>The Account found as <c>GET /accounts/{id}/holdings</c> finds it (<see cref="AccountScope.Readable"/>). Any
    /// other Account is 404.</summary>
    public static async Task<Account> FindAsync(
        IApplicationDbContext db, ICurrentUser currentUser, Guid accountId, CancellationToken cancellationToken) =>
        await AccountScope.Readable(db, currentUser).AsNoTracking()
            .SingleOrDefaultAsync(account => account.PublicId == accountId, cancellationToken)
        ?? throw new NotFoundException("Account", accountId);
}
