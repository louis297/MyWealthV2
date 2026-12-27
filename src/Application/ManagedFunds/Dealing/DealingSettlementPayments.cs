using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Domain.Custody;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Dealing;

/// <summary>Fund-dealing R23 to R25: the settlements of a day that was dealt, and the payment of each. Runs in the database
/// transaction of the caller. Reads ignore the tenant filter and name the Tenant themselves.</summary>
internal static class DealingSettlementPayments
{
    /// <summary>R23: one settlement per direction, for the money of the instructions that were dealt for
    /// <paramref name="day"/>, and one for the money of the compensations that were posted in its dealing step
    /// (fund-pricing-errors R32). Each with its payment when it can be paid.</summary>
    public static async Task StoreAsync(IApplicationDbContext db, ManagedFund fund, DateOnly day, CancellationToken cancellationToken)
    {
        var dealt = await db.DealingInstructions.IgnoreQueryFilters()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.PricingDay == day
                          && row.Status == DealingInstructionStatus.Dealt && row.Amount > 0m && row.DealingSettlementId == null)
            .OrderBy(row => row.Id)
            .ToListAsync(cancellationToken);
        foreach (var group in dealt.GroupBy(row => row.Kind).OrderBy(group => group.Key))
        {
            var isApplication = group.Key == DealingInstructionKind.Application;
            await StoreAsync(
                db, fund, day, isApplication ? DealingDirection.Applications : DealingDirection.Redemptions, group.Sum(row => row.Amount!.Value),
                id => group.ToList().ForEach(instruction => instruction.AttachSettlement(id)), cancellationToken);
        }

        // Every line of an earlier dealing step has its settlement, so those without one are of this step, over every error.
        var compensated = await db.PricingErrorCompensationLines.IgnoreQueryFilters()
            .Where(row => row.TenantId == fund.TenantId && row.Remedy == CompensationRemedy.Payment && row.DealingSettlementId == null
                          && db.PricingErrors.IgnoreQueryFilters().Any(error => error.Id == row.PricingErrorId && error.ManagedFundId == fund.Id))
            .OrderBy(row => row.Id)
            .ToListAsync(cancellationToken);
        if (compensated.Count > 0)
        {
            await StoreAsync(
                db, fund, day, DealingDirection.Compensation, compensated.Sum(row => row.Amount!.Value),
                id => compensated.ForEach(line => line.AttachSettlement(id)), cancellationToken);
        }
    }

    private static async Task StoreAsync(
        IApplicationDbContext db, ManagedFund fund, DateOnly day, DealingDirection direction, decimal amount, Action<int> attach,
        CancellationToken cancellationToken)
    {
        var (clientMoney, fundBank) = await BankAccountsAsync(db, fund, cancellationToken);
        var settlement = direction switch
        {
            DealingDirection.Applications => DealingSettlement.ForApplications(fund, day, amount, clientMoney, fundBank),
            DealingDirection.Redemptions => DealingSettlement.ForRedemptions(fund, day, amount, clientMoney, fundBank),
            _ => DealingSettlement.ForCompensation(fund, day, amount, clientMoney, fundBank)
        };
        settlement.CreatedBy = SystemActor.Name;
        db.DealingSettlements.Add(settlement);
        await db.SaveChangesAsync(cancellationToken);
        attach(settlement.Id);

        if (settlement.Status == DealingSettlementStatus.AwaitingCash
            && await PayableAsync(db, fund, cancellationToken) >= settlement.Amount)
        {
            settlement.StartPayment(clientMoney!, fundBank!);
        }

        if (settlement.Status == DealingSettlementStatus.AwaitingPayment)
        {
            AddPayment(db, settlement, clientMoney!, fundBank!, SystemActor.Name);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>The active bank accounts of the Customers' pool and of the pool of <paramref name="fund"/> in its base
    /// currency.</summary>
    public static async Task<(ClientMoneyAccount? ClientMoney, ClientMoneyAccount? FundBank)> BankAccountsAsync(
        IApplicationDbContext db, ManagedFund fund, CancellationToken cancellationToken)
    {
        var currency = fund.BaseCurrency.Trim();
        return (
            await PoolAccounts.BankAccountAsync(db, CustodyPool.OfCustomers(fund.TenantId), currency, cancellationToken),
            await PoolAccounts.BankAccountAsync(db, new CustodyPool(fund.TenantId, fund.Id), currency, cancellationToken));
    }

    /// <summary>R24, R25: the payment of a settlement that awaits one, from the bank account that pays to the one that
    /// receives.</summary>
    public static void AddPayment(
        IApplicationDbContext db, DealingSettlement settlement, ClientMoneyAccount clientMoney, ClientMoneyAccount fundBank, string? createdBy)
    {
        var payment = OutgoingPayment.ForDealingSettlement(
            settlement, settlement.Direction == DealingDirection.Applications ? clientMoney : fundBank);
        payment.CreatedBy = createdBy;
        db.OutgoingPayments.Add(payment);
    }

    /// <summary>R25: what the fund can pay out now, under the lock on its account in the base currency, which this takes: its
    /// cash, less its unsettled cash, less what its buy orders reserve, less its redemptions, its compensations
    /// (fund-pricing-errors R32) and its fund charges that are being paid (fund-charges R26).</summary>
    public static async Task<decimal> PayableAsync(IApplicationDbContext db, ManagedFund fund, CancellationToken cancellationToken)
    {
        var currency = fund.BaseCurrency.Trim();
        var accountId = await db.Accounts.IgnoreQueryFilters()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.Currency == currency)
            .Select(row => (int?)row.Id)
            .SingleOrDefaultAsync(cancellationToken);
        if (accountId is not { } id)
        {
            return 0m;
        }

        await db.LockAccountAsync(id, cancellationToken);
        var orders = await db.Orders.IgnoreQueryFilters()
            .Where(row => row.AccountId == id)
            .SumAsync(row => (decimal?)row.ReservedCash, cancellationToken) ?? 0m;
        var paying = await db.DealingSettlements.IgnoreQueryFilters()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.Direction != DealingDirection.Applications
                          && row.Status == DealingSettlementStatus.AwaitingPayment)
            .SumAsync(row => (decimal?)row.Amount, cancellationToken) ?? 0m;
        var charges = await db.FundChargePayments.IgnoreQueryFilters()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.Status == FundChargePaymentStatus.AwaitingPayment)
            .SumAsync(row => (decimal?)row.Amount, cancellationToken) ?? 0m;
        return await TransactionCash.SumAsync(db, id, cancellationToken)
               - await AccountCash.UnsettledAsync(db, id, cancellationToken) - orders - paying - charges;
    }
}
