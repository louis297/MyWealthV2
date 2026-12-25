using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Domain.Custody;
using MyWealthV2.Domain.Entities;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.SafekeepingAccounts;

internal static class SafekeepingAccountLookup
{
    public const string AccountNumberInUseMessage =
        "This account number is already in use by an active safekeeping account.";

    public static string CurrencyTakenMessage(CustodyPool pool, string currency) => pool.ManagedFundId is null
        ? $"The tenant already has an active safekeeping account in {currency}."
        : $"The fund already has an active safekeeping account in {currency}.";

    /// <summary>The tenant by PublicId, else 404 (R4).</summary>
    public static async Task<Tenant> TenantAsync(IApplicationDbContext db, Guid tenantPublicId, CancellationToken cancellationToken) =>
        await db.Tenants.AsNoTracking().SingleOrDefaultAsync(row => row.PublicId == tenantPublicId, cancellationToken)
        ?? throw new NotFoundException("Tenant", tenantPublicId);

    /// <summary>The tracked row <paramref name="id"/> of the tenant; unknown tenant, another tenant's row or a managed fund's → 404 (R4).</summary>
    public static async Task<SafekeepingAccount> FindAsync(
        IApplicationDbContext db, Guid tenantPublicId, Guid id, CancellationToken cancellationToken)
    {
        var tenant = await TenantAsync(db, tenantPublicId, cancellationToken);
        return await db.SafekeepingAccounts.IgnoreQueryFilters()
                   .SingleOrDefaultAsync(row => row.TenantId == tenant.Id && row.ManagedFundId == null && row.PublicId == id, cancellationToken)
               ?? throw new NotFoundException("Safekeeping account", id);
    }

    /// <summary>R5, managed-funds R18: one active per custody pool and currency; an active account number is unique on the platform.</summary>
    public static async Task EnsureCanBeActiveAsync(
        IApplicationDbContext db, CustodyPool pool, string currency, string accountNumber, int? exceptId, CancellationToken cancellationToken)
    {
        var active = db.SafekeepingAccounts.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.IsActive && row.Id != (exceptId ?? 0));

        if (await active.AnyAsync(
                row => row.TenantId == pool.TenantId && row.ManagedFundId == pool.ManagedFundId && row.Currency == currency, cancellationToken))
        {
            throw new ValidationException([new ValidationFailure(nameof(SafekeepingAccount.Currency), CurrencyTakenMessage(pool, currency))]);
        }

        // The database collation compares the account number without regard to case.
        if (await active.AnyAsync(row => row.AccountNumber == accountNumber, cancellationToken))
        {
            throw new ValidationException([new ValidationFailure(nameof(SafekeepingAccount.AccountNumber), AccountNumberInUseMessage)]);
        }
    }

    /// <summary>One page of <paramref name="rows"/> with the feed status of each, sorted by currency, then active first,
    /// then newest first (R4).</summary>
    public static async Task<PagedList<SafekeepingAccountDto>> PageAsync(
        IApplicationDbContext db,
        IQueryable<SafekeepingAccount> rows,
        Func<SafekeepingAccount, CustodianFeedCursor?, SafekeepingAccountDto> item,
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
        var cursors = await db.CustodianFeedCursors.IgnoreQueryFilters().AsNoTracking()
            .Where(row => ids.Contains(row.SafekeepingAccountId))
            .ToDictionaryAsync(row => row.SafekeepingAccountId, cancellationToken);
        return new PagedList<SafekeepingAccountDto>
        {
            Items = items.Select(row => item(row, cursors.GetValueOrDefault(row.Id))).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }
}
