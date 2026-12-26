using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Domain.Custody;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.BankFeed;

/// <summary>
/// Posts the deposit of a statement line and reverses it (deposit-matching R32, R33). The caller runs it inside a
/// database transaction, after it has locked the Account row and checked the Account and the Customer.
/// </summary>
internal static class BankDeposits
{
    /// <summary>True when the line's amount has no more decimal places than its currency (R17, R26).</summary>
    public static bool AmountFits(ICurrencyCatalog catalog, BankStatementLine line) =>
        catalog.TryGet(line.Currency)?.DecimalPlaces is { } places
        && FxConversionPricing.FitsDecimalPlaces(line.Amount, places);

    /// <summary>Outside-date booking R4, R33: the deposit of <paramref name="line"/> as a flow entry, dated by the line's
    /// value date. It adds cash, so it fits whenever its day is open (R17).</summary>
    public static FlowEntry Entry(BankStatementLine line, Account account) =>
        new(account, line.ValueDate, line.PublicId, _ => line.Amount);

    /// <summary>Fund-dealing R34: money comes into a fund with units by an application, so its account takes no deposit.</summary>
    public static async Task<bool> IsOfAFundWithAUnitAsync(IApplicationDbContext db, Account account, CancellationToken cancellationToken) =>
        account.ManagedFundId is int fundId
        && (await db.ManagedFunds.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.Id == fundId, cancellationToken)).HasUnit;

    /// <summary>Managed-funds R23: the bank's interest on a fund bank account is the income of the fund. On a client money
    /// account it is the firm's (interest-run R40).</summary>
    public static bool IsFundInterest(BankStatementLine line, CustodyPool pool) =>
        line.Kind == StatementLineKind.Interest && line.Direction == BankLineDirection.Credit && pool.ManagedFundId is not null;

    /// <summary>Adds the deposit of <paramref name="line"/> on <paramref name="account"/> at <paramref name="bookedAt"/>, or the
    /// <c>Interest</c> of <see cref="IsFundInterest"/>, and saves it, so its Id is known. <paramref name="createdBy"/> is the
    /// system name for a match by the platform (R32).</summary>
    public static async Task<Transaction> PostAsync(
        IApplicationDbContext db,
        BankStatementLine line,
        Account account,
        DateTimeOffset bookedAt,
        string? createdBy,
        CancellationToken cancellationToken)
    {
        var source = TransactionSource.BankFeed(line.PublicId);
        var receipt = new BankReceipt(line.ValueDate, line.ReferenceText, line.PayerName, line.PayerAccountMasked);
        var deposit = account.IsFundAccount && line.Kind == StatementLineKind.Interest
            ? Transaction.PostBankInterest(line.TenantId, account.Id, account.Currency, line.Amount, bookedAt, source, receipt)
            : Transaction.PostBankDeposit(line.TenantId, account.Id, account.Currency, line.Amount, bookedAt, source, receipt);
        if (createdBy is not null)
        {
            deposit.CreatedBy = createdBy;
            foreach (var leg in deposit.CashLegs)
            {
                leg.CreatedBy = createdBy;
            }
        }

        db.Transactions.Add(deposit);
        await db.SaveChangesAsync(cancellationToken);
        return deposit;
    }

    /// <summary>The custody pool of the bank account <paramref name="line"/> is on: the Customers' or a fund's (managed-funds
    /// R16).</summary>
    public static async Task<CustodyPool> PoolAsync(IApplicationDbContext db, BankStatementLine line, CancellationToken cancellationToken) =>
        CustodyPool.Of(await db.ClientMoneyAccounts.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(row => row.Id == line.ClientMoneyAccountId, cancellationToken));

    /// <summary>The Accounts of <paramref name="pool"/> that carry one of <paramref name="candidates"/> (R16). A reference of an
    /// Account of another pool names none (managed-funds R22). An External Account of the Tenant is in no pool; it is found as
    /// one of a Customer is, for a line of a client money account.</summary>
    public static async Task<List<Account>> AccountsAsync(
        IApplicationDbContext db,
        CustodyPool pool,
        IReadOnlyList<DepositReference> candidates,
        CancellationToken cancellationToken)
    {
        var accounts = new List<Account>();
        foreach (var candidate in candidates)
        {
            var account = await db.Accounts.IgnoreQueryFilters()
                .SingleOrDefaultAsync(
                    row => row.TenantId == pool.TenantId && row.ManagedFundId == pool.ManagedFundId && row.DepositReference! == candidate,
                    cancellationToken);
            if (account is not null && accounts.All(found => found.Id != account.Id))
            {
                accounts.Add(account);
            }
        }

        return accounts;
    }

    /// <summary>The Customer of the Account, or null on a fund account, which has none to check (managed-funds R21).</summary>
    public static async Task<User?> CustomerAsync(IApplicationDbContext db, Account account, CancellationToken cancellationToken) =>
        account.CustomerId is int customerId
            ? await db.Users.IgnoreQueryFilters().SingleAsync(row => row.Id == customerId, cancellationToken)
            : null;

    public static bool IsDisabled(User customer) => customer.Status == UserStatus.Disabled;
}
