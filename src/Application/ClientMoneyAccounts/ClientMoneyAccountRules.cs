using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Custody;
using MyWealthV2.Domain.Entities;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.ClientMoneyAccounts;

/// <summary>The checks a client money account must pass before it becomes active (R4, R5).</summary>
internal static class ClientMoneyAccountRules
{
    public const string AccountNumberInUseMessage =
        "This account number is already in use by an active client money account.";

    public const string AccountNumberInUseByAFirmMessage =
        "This account number is already in use by an active firm bank account.";

    public static string CurrencyTakenMessage(CustodyPool pool, string currency) => pool.ManagedFundId is null
        ? $"The tenant already has an active client money account in {currency}."
        : $"The fund already has an active bank account in {currency}.";

    /// <summary>
    /// Throws a validation error when <paramref name="pool"/> already has another active row in
    /// <paramref name="currency"/> (R4, managed-funds R17), or <paramref name="accountNumber"/> is active on another row
    /// of any tenant: a client money account, a fund bank account or a firm bank account (R5, fund-charges R22).
    /// </summary>
    public static async Task EnsureCanBeActiveAsync(
        IApplicationDbContext db,
        CustodyPool pool,
        string currency,
        string accountNumber,
        int? exceptId,
        CancellationToken cancellationToken)
    {
        var active = db.ClientMoneyAccounts.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.IsActive && row.Id != (exceptId ?? 0));

        if (await active.AnyAsync(
                row => row.TenantId == pool.TenantId && row.ManagedFundId == pool.ManagedFundId && row.Currency == currency, cancellationToken))
        {
            throw new ValidationException([
                new ValidationFailure(nameof(ClientMoneyAccount.Currency), CurrencyTakenMessage(pool, currency))
            ]);
        }

        await EnsureNumberIsFreeAsync(
            db, accountNumber, exceptClientMoneyAccountId: exceptId, exceptFirmBankAccountId: null, cancellationToken);
    }

    /// <summary>One account number is active once on the platform, over the client money accounts, the fund bank accounts and
    /// the firm bank accounts of every tenant (R5, fund-charges R22).</summary>
    public static async Task EnsureNumberIsFreeAsync(
        IApplicationDbContext db,
        string accountNumber,
        int? exceptClientMoneyAccountId,
        int? exceptFirmBankAccountId,
        CancellationToken cancellationToken)
    {
        // The database collation compares the account number without regard to case.
        if (await db.ClientMoneyAccounts.IgnoreQueryFilters().AsNoTracking().AnyAsync(
                row => row.IsActive && row.AccountNumber == accountNumber && row.Id != (exceptClientMoneyAccountId ?? 0), cancellationToken))
        {
            throw NumberInUse(AccountNumberInUseMessage);
        }

        if (await db.FirmBankAccounts.IgnoreQueryFilters().AsNoTracking().AnyAsync(
                row => row.IsActive && row.AccountNumber == accountNumber && row.Id != (exceptFirmBankAccountId ?? 0), cancellationToken))
        {
            throw NumberInUse(AccountNumberInUseByAFirmMessage);
        }
    }

    private static ValidationException NumberInUse(string message) =>
        new([new ValidationFailure(nameof(ClientMoneyAccount.AccountNumber), message)]);
}
