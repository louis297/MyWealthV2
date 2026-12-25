using FluentValidation.Results;
using MyWealthV2.Application.ClientMoneyAccounts.Commands.CreateClientMoneyAccount;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Custody;
using MyWealthV2.Domain.Entities;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.ClientMoneyAccounts;

/// <summary>The three writes on a row of <c>ClientMoneyAccounts</c>, the same for a client money account of a Tenant
/// (R2 to R8) and for the bank account of a managed fund (docs/features/managed-funds.md R17).</summary>
internal static class ClientMoneyAccountWrites
{
    public static async Task<Guid> AddAsync(
        IApplicationDbContext db, ICurrencyCatalog catalog, CustodyPool pool, CreateClientMoneyAccountCommand body, CancellationToken cancellationToken)
    {
        var currency = catalog.TryGet(body.Currency!);
        if (currency is null || !currency.IsActive)
        {
            throw new ValidationException([
                new ValidationFailure(nameof(CreateClientMoneyAccountCommand.Currency), "Currency must be an enabled catalog code.")
            ]);
        }

        var accountNumber = body.AccountNumber!.Trim();
        await ClientMoneyAccountRules.EnsureCanBeActiveAsync(db, pool, currency.Code, accountNumber, exceptId: null, cancellationToken);
        var row = ClientMoneyAccount.Create(
            pool.TenantId, currency, body.BankName!, body.AccountName!, accountNumber, body.BankConnection!, managedFundId: pool.ManagedFundId);
        db.ClientMoneyAccounts.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return row.PublicId;
    }

    public static async Task DisableAsync(
        IApplicationDbContext db, ClientMoneyAccount row, string? rowVersion, CancellationToken cancellationToken)
    {
        EnsureCurrent(row, rowVersion);
        if (row.IsActive)
        {
            row.Disable();
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    public static async Task EnableAsync(
        IApplicationDbContext db, ClientMoneyAccount row, string? rowVersion, CancellationToken cancellationToken)
    {
        EnsureCurrent(row, rowVersion);
        if (!row.IsActive)
        {
            await ClientMoneyAccountRules.EnsureCanBeActiveAsync(
                db, CustodyPool.Of(row), row.Currency, row.AccountNumber, row.Id, cancellationToken);
            row.Enable();
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private static void EnsureCurrent(ClientMoneyAccount row, string? rowVersion)
    {
        if (!string.Equals(Convert.ToBase64String(row.RowVersion ?? []), rowVersion, StringComparison.Ordinal))
        {
            throw new ConcurrencyException();
        }
    }
}
