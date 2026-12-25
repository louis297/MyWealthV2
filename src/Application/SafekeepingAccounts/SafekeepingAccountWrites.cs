using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Custody;
using MyWealthV2.Domain.Entities;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.SafekeepingAccounts;

/// <summary>The three writes on a row of <c>SafekeepingAccounts</c>, the same for a safekeeping account of a Tenant (R3 to
/// R5) and for that of a managed fund (docs/features/managed-funds.md R18).</summary>
internal static class SafekeepingAccountWrites
{
    public static async Task<Guid> AddAsync(
        IApplicationDbContext db, ICurrencyCatalog catalog, CustodyPool pool, CreateSafekeepingAccountCommand body, CancellationToken cancellationToken)
    {
        var currency = catalog.TryGet(body.Currency!);
        if (currency is null || !currency.IsActive)
        {
            throw new ValidationException([
                new ValidationFailure(nameof(CreateSafekeepingAccountCommand.Currency), "Currency must be an enabled catalog code.")
            ]);
        }

        var accountNumber = body.AccountNumber!.Trim();
        await SafekeepingAccountLookup.EnsureCanBeActiveAsync(db, pool, currency.Code, accountNumber, null, cancellationToken);
        var row = SafekeepingAccount.Create(
            pool.TenantId, currency, body.CustodianName!, body.AccountName!, accountNumber, body.CustodianConnection!,
            managedFundId: pool.ManagedFundId);
        db.SafekeepingAccounts.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return row.PublicId;
    }

    public static async Task DisableAsync(
        IApplicationDbContext db, SafekeepingAccount row, string? rowVersion, CancellationToken cancellationToken)
    {
        EnsureCurrent(row, rowVersion);
        if (row.IsActive)
        {
            row.Disable();
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    public static async Task EnableAsync(
        IApplicationDbContext db, SafekeepingAccount row, string? rowVersion, CancellationToken cancellationToken)
    {
        EnsureCurrent(row, rowVersion);
        if (!row.IsActive)
        {
            await SafekeepingAccountLookup.EnsureCanBeActiveAsync(
                db, CustodyPool.Of(row), row.Currency, row.AccountNumber, row.Id, cancellationToken);
            row.Enable();
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private static void EnsureCurrent(SafekeepingAccount row, string? rowVersion)
    {
        if (!string.Equals(Convert.ToBase64String(row.RowVersion ?? []), rowVersion, StringComparison.Ordinal))
        {
            throw new ConcurrencyException();
        }
    }
}
