using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.ManagedFunds.Charges;

/// <summary>Fund-charges R12 to R19: the charges of one fund for one day. Runs in the database transaction that stores the fund
/// valuation of the day, under the lock on the fund. Reads ignore the tenant filter and name the Tenant themselves.</summary>
internal static class AccrueFundCharges
{
    /// <summary>The rate of <paramref name="day"/>, the expenses that accrue on it, and the liability line of each charge that is
    /// owed at its end. <paramref name="assets"/> are those of the day, before any charge (R13).</summary>
    public static async Task<FundChargesOfDay> ReadAsync(
        IApplicationDbContext db, ManagedFund fund, DateOnly day, decimal assets, int decimalPlaces, CancellationToken cancellationToken)
    {
        var rate = await db.ManagementFeeRates.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.EffectiveFrom <= day)
            .OrderByDescending(row => row.EffectiveFrom)
            .FirstOrDefaultAsync(cancellationToken);
        var approved = await db.FundExpenses.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.Status == FundExpenseStatus.Approved && row.From <= day)
            .OrderBy(row => row.Id)
            .ToListAsync(cancellationToken);
        var sums = await FundChargeSums.ThroughAsync(db, fund, day, cancellationToken);

        var lines = new List<FundValuationLine>();
        var fee = rate is null ? 0m : FundChargeRules.ManagementFee(assets, rate.RatePercent);
        Add(FundValuationLine.ForManagementFee(fund, Payable(sums.Of(null), Math.Max(0m, fee))));
        foreach (var expense in approved)
        {
            Add(FundValuationLine.ForExpense(expense, Payable(sums.Of(expense.Id), expense.AccruesOn(day) ? expense.DailyAmount : 0m)));
        }

        return new FundChargesOfDay(rate, approved.Where(expense => expense.AccruesOn(day)).ToList(), lines);

        decimal Payable(FundChargeSum sum, decimal ofTheDay) => FundChargeRules.Payable(sum.Accrued + ofTheDay, sum.Paid, decimalPlaces);

        void Add(FundValuationLine? line)
        {
            if (line is not null)
            {
                lines.Add(line);
            }
        }
    }
}

/// <summary>What a day of a fund is charged, and the liability lines that its fund valuation gets.</summary>
internal sealed record FundChargesOfDay(ManagementFeeRate? Rate, IReadOnlyList<FundExpense> Expenses, IReadOnlyList<FundValuationLine> Lines)
{
    /// <summary>R16: the accrual rows of the day, which name the stored <paramref name="valuation"/>.</summary>
    public IEnumerable<FundChargeAccrual> Rows(FundValuation valuation, DateTimeOffset at)
    {
        if (Rate is not null && FundChargeAccrual.ForManagementFee(valuation, Rate, at) is { } fee)
        {
            yield return fee;
        }

        foreach (var expense in Expenses)
        {
            yield return FundChargeAccrual.ForExpense(valuation, expense, at);
        }
    }
}

/// <summary>R18: what a charge has accrued, with 8 decimals, and what was paid of it.</summary>
internal readonly record struct FundChargeSum(decimal Accrued, decimal Paid);

/// <summary>R18: the two sums of each charge of one fund at the end of a day.</summary>
internal sealed class FundChargeSums
{
    private readonly Dictionary<int, FundChargeSum> _expenses = [];
    private FundChargeSum _managementFee;

    /// <summary>Those of an expense, or of the management fee for <c>null</c>.</summary>
    public FundChargeSum Of(int? expenseId) => expenseId is { } id ? _expenses.GetValueOrDefault(id) : _managementFee;

    /// <summary>The accrual rows dated on or before <paramref name="day"/>, and what the payments of each charge booked before the
    /// end of it. A payment that came back by then nets to 0: its Reversal keeps the source.</summary>
    public static async Task<FundChargeSums> ThroughAsync(
        IApplicationDbContext db, ManagedFund fund, DateOnly day, CancellationToken cancellationToken)
    {
        var end = LedgerDay.End(day);
        var accrued = await db.FundChargeAccruals.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.Date <= day)
            .GroupBy(row => row.FundExpenseId)
            .Select(group => new { ExpenseId = group.Key, Amount = group.Sum(row => row.Amount) })
            .ToListAsync(cancellationToken);
        var booked = await (
                from payment in db.FundChargePayments.IgnoreQueryFilters().AsNoTracking()
                join posting in db.Transactions.IgnoreQueryFilters()
                    on new { payment.TenantId, SourceKind = TransactionSourceKind.FundChargePayment, SourcePublicId = (Guid?)payment.PublicId }
                    equals new { posting.TenantId, posting.SourceKind, posting.SourcePublicId }
                join leg in db.TransactionCashLegs.IgnoreQueryFilters() on posting.Id equals leg.TransactionId
                where payment.TenantId == fund.TenantId && payment.ManagedFundId == fund.Id && posting.BookedAt < end
                group leg.Amount by payment.FundExpenseId
                into legs
                select new { ExpenseId = legs.Key, Amount = legs.Sum() })
            .ToListAsync(cancellationToken);

        var sums = new FundChargeSums();
        foreach (var row in accrued)
        {
            sums.Set(row.ExpenseId, sums.Of(row.ExpenseId) with { Accrued = row.Amount });
        }

        foreach (var row in booked)
        {
            sums.Set(row.ExpenseId, sums.Of(row.ExpenseId) with { Paid = -row.Amount });
        }

        return sums;
    }

    private void Set(int? expenseId, FundChargeSum sum)
    {
        if (expenseId is { } id)
        {
            _expenses[id] = sum;
        }
        else
        {
            _managementFee = sum;
        }
    }
}
