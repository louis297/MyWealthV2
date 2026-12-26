using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Charges;

/// <summary>Fund-charges R24: the payment step of one fund in a valuation run.</summary>
public interface IPayManagementFees
{
    /// <summary>Stores the payment of the management fee through the last calendar month that is accrued in full, when it is not
    /// stored yet and is above 0, and starts it. True when a payment was stored. It runs in its own database transaction.</summary>
    Task<bool> PayAsync(ManagedFund fund, ValuationRun run, CancellationToken cancellationToken);
}

public class PayManagementFees(IApplicationDbContext db, ICurrencyCatalog currencies) : IPayManagementFees
{
    public async Task<bool> PayAsync(ManagedFund fund, ValuationRun run, CancellationToken cancellationToken)
    {
        var stored = false;
        await db.ExecuteInTransactionAsync(async token =>
        {
            db.ClearTrackedChanges();
            stored = false;
            await db.LockManagedFundAsync(fund.Id, token);
            var locked = await db.ManagedFunds.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.Id == fund.Id, token);
            if (locked.ValuedThrough is not { } valuedThrough)
            {
                return;
            }

            var through = FundChargeRules.BillingDate(valuedThrough);
            if (await db.FundChargePayments.IgnoreQueryFilters().AnyAsync(
                    row => row.TenantId == locked.TenantId && row.ManagedFundId == locked.Id && row.Kind == FundChargeKind.ManagementFee
                           && row.PeriodTo >= through, token)
                || await FundChargePayments.DueAsync(
                    db, locked, null, through, FundExpenseRules.Decimals(currencies, locked), token) is not { } due)
            {
                return;
            }

            await FundChargePayments.StoreAsync(
                db, locked, FundChargePayment.ForManagementFee(locked, due.Period, due.Amount, run.Id), SystemActor.Name, token);
            stored = true;
        }, cancellationToken);
        return stored;
    }
}
