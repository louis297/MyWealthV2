using MyWealthV2.Application.ClientMoneyAccounts;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds;
using MyWealthV2.Domain.Entities;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.FirmBankAccounts;

/// <summary>What the writes of a firm bank account share (docs/features/fund-charges.md R22).</summary>
internal static class FirmBankAccountRules
{
    /// <summary>The tracked row <paramref name="id"/> of the tenant <paramref name="tenantPublicId"/>. Unknown tenant, or a row
    /// of another tenant → 404.</summary>
    public static async Task<FirmBankAccount> FindAsync(
        IApplicationDbContext db, Guid tenantPublicId, Guid id, CancellationToken cancellationToken)
    {
        var tenant = await ClientMoneyAccountLookup.TenantAsync(db, tenantPublicId, cancellationToken);
        return await db.FirmBankAccounts.SingleOrDefaultAsync(row => row.TenantId == tenant.Id && row.PublicId == id, cancellationToken)
               ?? throw new NotFoundException("Firm bank account", id);
    }

    /// <summary>One active row per tenant and currency, and an account number that no other active bank account of the platform
    /// has.</summary>
    public static async Task EnsureCanBeActiveAsync(
        IApplicationDbContext db, int tenantId, string currency, string accountNumber, int? exceptId, CancellationToken cancellationToken)
    {
        if (await db.FirmBankAccounts.IgnoreQueryFilters().AsNoTracking().AnyAsync(
                row => row.IsActive && row.TenantId == tenantId && row.Currency == currency && row.Id != (exceptId ?? 0), cancellationToken))
        {
            throw ManagedFundRules.Error(nameof(FirmBankAccount.Currency), $"The firm already has an active bank account in {currency}.");
        }

        await ClientMoneyAccountRules.EnsureNumberIsFreeAsync(
            db, accountNumber, exceptClientMoneyAccountId: null, exceptFirmBankAccountId: exceptId, cancellationToken);
    }

    public static void EnsureCurrent(FirmBankAccount row, string? rowVersion)
    {
        if (!string.Equals(Convert.ToBase64String(row.RowVersion ?? []), rowVersion, StringComparison.Ordinal))
        {
            throw new ConcurrencyException();
        }
    }
}
