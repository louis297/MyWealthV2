using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Accounts;

/// <summary>
/// Managed-funds R35: the Accounts that a figure or a run about Customers reads. A fund account is Custodial too and is in
/// none of them, whoever asks, so no such read filters on the custody mode by itself.
/// </summary>
internal static class CustomerAccounts
{
    /// <summary>The Accounts of Customers, External ones among them.</summary>
    public static IQueryable<Account> OfCustomers(this IQueryable<Account> accounts) =>
        accounts.Where(account => account.ManagedFundId == null);

    /// <summary>The Custodial accounts of Customers.</summary>
    public static IQueryable<Account> CustodialOfCustomers(this IQueryable<Account> accounts) =>
        accounts.OfCustomers().Where(account => account.CustodyMode == CustodyMode.Custodial);

    /// <summary>Whether <paramref name="account"/> is one of <see cref="CustodialOfCustomers"/>.</summary>
    public static bool IsCustodialOfCustomer(this Account account) =>
        account.CustodyMode == CustodyMode.Custodial && !account.IsFundAccount;
}
