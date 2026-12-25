using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Interfaces;

namespace MyWealthV2.Application.LedgerChecks;

/// <summary>The Accounts that the lines of a ledger check, a ledger repair and a ledger replay name, each with its owner: a
/// Customer or a managed fund (managed-funds R15, R36).</summary>
internal static class LedgerAccountRefs
{
    /// <summary>The Accounts of <paramref name="tenantId"/> among <paramref name="accountIds"/>, by internal id.</summary>
    public static Task<Dictionary<int, LedgerCheckAccountRefDto>> ReadAsync(
        IApplicationDbContext db, int tenantId, IReadOnlyCollection<int> accountIds, CancellationToken cancellationToken) =>
        OwnedAccount.Query(db).IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.Account.TenantId == tenantId && accountIds.Contains(row.Account.Id))
            .Select(row => new
            {
                row.Account.Id,
                Ref = new LedgerCheckAccountRefDto(
                    row.Account.PublicId,
                    row.Account.Name,
                    row.Customer == null ? null : row.Customer.PublicId,
                    row.Fund == null ? null : row.Fund.PublicId,
                    row.Fund == null ? null : row.Fund.Name,
                    row.Account.CustodyMode.ToString(),
                    row.Account.Currency.Trim())
            })
            .ToDictionaryAsync(row => row.Id, row => row.Ref, cancellationToken);
}
