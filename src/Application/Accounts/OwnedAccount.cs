using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Accounts;

/// <summary>
/// An Account with its owner (managed-funds R10, R15): a Customer, or a managed fund on a fund account, never both. Read by
/// left joins, so that a read which names the owner of each Account in a list never drops or fails on a fund account.
/// </summary>
internal sealed class OwnedAccount
{
    public required Account Account { get; init; }

    /// <summary>Null on a fund account.</summary>
    public User? Customer { get; init; }

    /// <summary>Null on an Account of a Customer.</summary>
    public ManagedFund? Fund { get; init; }

    /// <summary>Every Account with its owner, in no scope: for a caller's Accounts use <see cref="AccountScope"/>.</summary>
    public static IQueryable<OwnedAccount> Query(IApplicationDbContext db) =>
        from account in db.Accounts
        join customer in db.Users on account.CustomerId equals customer.Id into customers
        from customer in customers.DefaultIfEmpty()
        join fund in db.ManagedFunds on account.ManagedFundId equals fund.Id into funds
        from fund in funds.DefaultIfEmpty()
        select new OwnedAccount { Account = account, Customer = customer, Fund = fund };
}
