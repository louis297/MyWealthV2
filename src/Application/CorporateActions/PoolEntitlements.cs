using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.CorporateActions;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.CorporateActions;

/// <summary>
/// Managed-funds R28: the entitlements of one custody pool. A dividend is paid to the Customers' pool by one receipt on the
/// client money account, which is on the corporate action, and to each fund by a receipt on the fund's bank account, which
/// is on the one entitlement the fund has. What a pool waits for, and what it was paid, reads that pool only.
/// </summary>
internal static class PoolEntitlements
{
    /// <summary>The entitlements of the Accounts of Customers.</summary>
    public static IQueryable<CorporateActionEntitlement> OfCustomers(IApplicationDbContext db) =>
        db.CorporateActionEntitlements.IgnoreQueryFilters()
            .Where(row => db.Accounts.IgnoreQueryFilters().Any(account => account.Id == row.AccountId && account.ManagedFundId == null));

    /// <summary>Dividends R67, R68: every entitlement of the dividend, tracked, each with whether it is a fund's.</summary>
    public static async Task<List<DividendPool>> OfEveryPoolAsync(
        IApplicationDbContext db, CorporateAction action, CancellationToken cancellationToken)
    {
        var rows = await (
                from entitlement in db.CorporateActionEntitlements.IgnoreQueryFilters()
                join account in db.Accounts.IgnoreQueryFilters() on entitlement.AccountId equals account.Id
                where entitlement.CorporateActionId == action.Id
                orderby entitlement.AccountId
                select new { Entitlement = entitlement, OfAFund = account.ManagedFundId != null })
            .ToListAsync(cancellationToken);
        return rows.ConvertAll(row => new DividendPool(row.Entitlement, row.OfAFund));
    }

    /// <summary>The entitlement of the fund that waits for its receipt; null when the dividend is not <c>Effective</c>, the fund
    /// has none, or its receipt came.</summary>
    public static async Task<CorporateActionEntitlement?> WaitingOfFundAsync(
        IApplicationDbContext db, CorporateAction action, int managedFundId, CancellationToken cancellationToken) =>
        action.Kind != CorporateActionKind.Dividend || action.Status != CorporateActionStatus.Effective
            ? null
            : await db.CorporateActionEntitlements.IgnoreQueryFilters()
                .SingleOrDefaultAsync(
                    row => row.CorporateActionId == action.Id
                           && row.Status == EntitlementStatus.Pending
                           && row.ReceiptLineId == null
                           && db.Accounts.IgnoreQueryFilters()
                               .Any(account => account.Id == row.AccountId && account.ManagedFundId == managedFundId),
                    cancellationToken);

    /// <summary>The dividend waits for the payment of the Customers' pool: it is <c>Effective</c>, has no receipt, and an
    /// Account of a Customer is still to be paid.</summary>
    public static async Task<bool> CustomersWaitAsync(
        IApplicationDbContext db, CorporateAction action, CancellationToken cancellationToken) =>
        action.Kind == CorporateActionKind.Dividend
        && action.Status == CorporateActionStatus.Effective
        && action.ReceiptLineId is null
        && await OfCustomers(db).AnyAsync(
            row => row.CorporateActionId == action.Id && row.Status == EntitlementStatus.Pending, cancellationToken);
}
