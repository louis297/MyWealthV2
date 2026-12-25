using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Domain.Entities;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ClientMoneyAccounts;

internal static class ClientMoneyAccountLookup
{
    /// <summary>The tenant by PublicId, else 404 (R1).</summary>
    public static async Task<Tenant> TenantAsync(
        IApplicationDbContext db,
        Guid tenantPublicId,
        CancellationToken cancellationToken) =>
        await db.Tenants.AsNoTracking()
            .SingleOrDefaultAsync(row => row.PublicId == tenantPublicId, cancellationToken)
        ?? throw new NotFoundException("Tenant", tenantPublicId);

    /// <summary>
    /// The tracked row <paramref name="id"/> of the tenant <paramref name="tenantPublicId"/>. Unknown tenant, or a
    /// row that is not the tenant's (another tenant's row or a managed fund's) → 404 (R1).
    /// </summary>
    public static async Task<ClientMoneyAccount> FindAsync(
        IApplicationDbContext db,
        Guid tenantPublicId,
        Guid id,
        CancellationToken cancellationToken)
    {
        var tenant = await TenantAsync(db, tenantPublicId, cancellationToken);
        return await db.ClientMoneyAccounts
                   .SingleOrDefaultAsync(row => row.TenantId == tenant.Id && row.ManagedFundId == null && row.PublicId == id, cancellationToken)
               ?? throw new NotFoundException("Client money account", id);
    }

    /// <summary>One page of <paramref name="rows"/> with the feed status of each, sorted by currency, then active first,
    /// then newest first (R9).</summary>
    public static async Task<PagedList<ClientMoneyAccountDto>> PageAsync(
        IApplicationDbContext db,
        IQueryable<ClientMoneyAccount> rows,
        Func<ClientMoneyAccount, BankFeedCursor?, ClientMoneyAccountDto> item,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var totalCount = await rows.CountAsync(cancellationToken);
        var items = await rows
            .OrderBy(row => row.Currency)
            .ThenByDescending(row => row.IsActive)
            .ThenByDescending(row => row.Created)
            .ThenByDescending(row => row.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        var ids = items.Select(row => row.Id).ToList();
        var cursors = await db.BankFeedCursors.AsNoTracking()
            .Where(row => ids.Contains(row.ClientMoneyAccountId))
            .ToDictionaryAsync(row => row.ClientMoneyAccountId, cancellationToken);
        return new PagedList<ClientMoneyAccountDto>
        {
            Items = items.Select(row => item(row, cursors.GetValueOrDefault(row.Id))).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }
}
