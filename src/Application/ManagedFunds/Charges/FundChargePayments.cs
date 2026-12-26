using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Domain.Custody;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Application.Accounts;

namespace MyWealthV2.Application.ManagedFunds.Charges;

/// <summary>Fund-charges R23, R26: what the next payment of a charge pays, and how a payment is started. Runs in the database
/// transaction of the caller, under the lock on the fund. Reads ignore the tenant filter and name the Tenant themselves.</summary>
internal static class FundChargePayments
{
    /// <summary>R23: the days that a payment of the charge through <paramref name="through"/> covers and its amount, or
    /// <c>null</c> when nothing is accrued and unpaid. <paramref name="expenseId"/> is <c>null</c> for the management fee.</summary>
    public static async Task<(FundChargePeriod Period, decimal Amount)?> DueAsync(
        IApplicationDbContext db, ManagedFund fund, int? expenseId, DateOnly through, int decimalPlaces, CancellationToken cancellationToken)
    {
        // Whatever its status: a payment that failed is paid again as it is.
        var earlier = await db.FundChargePayments.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.FundExpenseId == expenseId)
            .Select(row => new { row.PeriodTo, row.Amount })
            .ToListAsync(cancellationToken);
        var accruals = db.FundChargeAccruals.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.FundExpenseId == expenseId && row.Date <= through);
        var amount = FundChargeRules.PaymentAmount(
            await accruals.SumAsync(row => (decimal?)row.Amount, cancellationToken) ?? 0m, earlier.Sum(row => row.Amount), decimalPlaces);
        if (amount <= 0m)
        {
            return null;
        }

        var paidThrough = earlier.Count == 0 ? DateOnly.MinValue : earlier.Max(row => row.PeriodTo);
        var covered = await accruals.Where(row => row.Date > paidThrough)
            .GroupBy(_ => 1)
            .Select(rows => new
            {
                From = rows.Min(row => row.Date),
                Days = rows.Count(),
                Accrued = rows.Sum(row => row.Amount),
                Base = rows.Sum(row => row.Base)
            })
            .SingleAsync(cancellationToken);
        return (new FundChargePeriod(covered.From, through, covered.Days, covered.Accrued, expenseId is null ? covered.Base : null), amount);
    }

    /// <summary>R35: whether a payment of the fund is not paid, or a charge has accrued more, to the currency's decimals, than its
    /// payments add up to.</summary>
    public static async Task<bool> AnyOwedAsync(
        IApplicationDbContext db, ManagedFund fund, int decimalPlaces, CancellationToken cancellationToken)
    {
        var payments = await db.FundChargePayments.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id)
            .Select(row => new { row.FundExpenseId, row.Status, row.Amount })
            .ToListAsync(cancellationToken);
        if (payments.Any(row => row.Status != FundChargePaymentStatus.Paid))
        {
            return true;
        }

        var accrued = await db.FundChargeAccruals.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id)
            .GroupBy(row => row.FundExpenseId)
            .Select(group => new { ExpenseId = group.Key, Amount = group.Sum(row => row.Amount) })
            .ToListAsync(cancellationToken);
        return accrued.Any(charge => FundChargeRules.PaymentAmount(
            charge.Amount, payments.Where(row => row.FundExpenseId == charge.ExpenseId).Sum(row => row.Amount), decimalPlaces) > 0m);
    }

    /// <summary>R26: what a payment of <paramref name="fund"/> can be paid with now, under the lock on the fund's account in its
    /// base currency, which this takes.</summary>
    public static async Task<FundChargeMoney> MoneyAsync(IApplicationDbContext db, ManagedFund fund, CancellationToken cancellationToken)
    {
        var currency = fund.BaseCurrency.Trim();
        var accounts = db.Accounts.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.Currency == currency);
        var accountId = await accounts.Select(row => (int?)row.Id).SingleOrDefaultAsync(cancellationToken);
        var payable = 0m;
        var open = false;
        if (accountId is { } id)
        {
            await db.LockAccountAsync(id, cancellationToken);
            open = await accounts.AnyAsync(row => row.Status == AccountStatus.Open, cancellationToken);
            payable = await AccountCash.SumAsync(db, id, cancellationToken)
                      - await AccountCash.UnsettledAsync(db, id, cancellationToken)
                      - await AccountCash.ReservedAsync(db, id, cancellationToken);
        }

        return new FundChargeMoney(
            open,
            await PoolAccounts.BankAccountAsync(db, new CustodyPool(fund.TenantId, fund.Id), currency, cancellationToken),
            await db.FirmBankAccounts.IgnoreQueryFilters().AsNoTracking()
                .SingleOrDefaultAsync(row => row.TenantId == fund.TenantId && row.Currency == currency && row.IsActive, cancellationToken),
            payable);
    }

    /// <summary>R26: stores a new <paramref name="payment"/> and starts it: it fails with no bank account on a side, waits for the
    /// fund's cash, or has an outgoing payment. <paramref name="createdBy"/> is <c>null</c> for the person of the request.</summary>
    public static async Task StoreAsync(
        IApplicationDbContext db, ManagedFund fund, FundChargePayment payment, string? createdBy, CancellationToken cancellationToken)
    {
        var money = await MoneyAsync(db, fund, cancellationToken);
        if (!money.HasOpenAccount || money.FundBank is null || money.FirmBank is null)
        {
            payment.FailNoBankAccount(money.FundBank, money.FirmBank);
        }
        else if (money.Payable < payment.Amount)
        {
            payment.WaitForCash(money.FundBank, money.FirmBank);
        }
        else
        {
            payment.StartPayment(money.FundBank, money.FirmBank);
        }

        payment.CreatedBy = createdBy;
        db.FundChargePayments.Add(payment);
        await db.SaveChangesAsync(cancellationToken);
        if (payment.Status == FundChargePaymentStatus.AwaitingPayment)
        {
            AddOutgoing(db, payment, money.FundBank!, createdBy);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>R26: the outgoing payment of a payment that was started, from the fund bank account.</summary>
    public static void AddOutgoing(IApplicationDbContext db, FundChargePayment payment, ClientMoneyAccount fundBank, string? createdBy)
    {
        var outgoing = OutgoingPayment.ForFundCharge(payment, fundBank);
        outgoing.CreatedBy = createdBy;
        db.OutgoingPayments.Add(outgoing);
    }
}

/// <summary>R26: whether the fund has an Open account in its base currency, the bank account that pays and the one that is paid,
/// and what the account can pay out: its cash, less its unsettled cash, less its reserved cash.</summary>
internal sealed record FundChargeMoney(bool HasOpenAccount, ClientMoneyAccount? FundBank, FirmBankAccount? FirmBank, decimal Payable);
