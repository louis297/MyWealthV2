using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Valuations;
using MyWealthV2.Domain.ValueObjects;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.DealingFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>The rate, the expense, the payments and the bank accounts of docs/features/fund-charges.md §1.1.</summary>
internal static class FundChargeFixtures
{
    public const int Alex = 41;
    public const int Blair = 42;
    public const int RateId = 51;
    public const int ExpenseId = 52;
    public const int ValuationRunId = 53;
    public const int FundBankId = 61;
    public const int FirmBankId = 62;

    public static readonly DateOnly First = new(2027, 3, 1);
    public static readonly DateOnly EndOfMarch = new(2027, 3, 31);
    private static readonly DateOnly SetUp = new(2027, 2, 22);

    /// <summary>Friday 04-02 13:05: the bank paid.</summary>
    public static readonly DateTimeOffset PaidAt = new(2027, 4, 2, 13, 5, 0, TimeSpan.Zero);

    /// <summary>The rows of March: 31 of them, 30.13698630 on the second and 30.10 on the third.</summary>
    public static readonly FundChargePeriod March = new(First, EndOfMarch, 31, 930.23698630m, 33_953_650.00m);

    public static ManagementFeeRate Rate(decimal percent = 1m)
    {
        var rate = ManagementFeeRate.From(Fund(), First, percent, SetUp);
        rate.Id = RateId;
        return rate;
    }

    public static FundExpense Expense(bool approved = true, ManagedFund? fund = null)
    {
        var expense = FundExpense.Enter(
            fund ?? Fund(), new FundExpenseTerms("Supervisor fee, year to February 2028", 7_320.00m, First, new DateOnly(2028, 2, 29)),
            2, Alex, SetUp, Run);
        expense.Id = ExpenseId;
        if (approved)
        {
            expense.Approve(Blair, SetUp, Run);
        }

        return expense;
    }

    /// <summary>The fund valuation of <paramref name="day"/> with <paramref name="assets"/> in one account.</summary>
    public static FundValuation Valuation(DateOnly day, decimal assets, bool complete = true)
    {
        IReadOnlyList<ValuationLine> holdings = complete
            ? []
            : [new ValuationLine(10, 100m, 100m, ValuationLineStatus.NoPrice, null, null, null, null)];
        var stored = StoredValuation.From(
            DealingFixtures.TenantId, 12, new AccountValuation(day, "NZD", assets, holdings, 0m, assets, complete, holdings.Count), ValuationRunId, Run);
        return FundValuation.From(
            Fund(), day, [FundValuationLine.ForAccount(stored, new FundLineFold(FundValuationLineStatus.Counted, null, assets))],
            ValuationRunId, Run);
    }

    public static ClientMoneyAccount FundBank(int? fundId = FundId, int tenantId = DealingFixtures.TenantId, Currency? currency = null)
    {
        var bank = ClientMoneyAccount.Create(
            tenantId, currency ?? Nzd, "Simulated Bank", "North Balanced Fund NZD", "02-0500-0004410-00", "sim", managedFundId: fundId);
        bank.Id = FundBankId;
        return bank;
    }

    public static FirmBankAccount FirmBank(int tenantId = DealingFixtures.TenantId, Currency? currency = null)
    {
        var bank = FirmBankAccount.Create(tenantId, currency ?? Nzd, "Simulated Bank", "Demo Wealth Limited", "02-0500-0769031-00");
        bank.Id = FirmBankId;
        return bank;
    }

    /// <summary>P1 of §1.1, not started.</summary>
    public static FundChargePayment FeeOfMarch() => FundChargePayment.ForManagementFee(Fund(), March, 930.24m, ValuationRunId);
}
