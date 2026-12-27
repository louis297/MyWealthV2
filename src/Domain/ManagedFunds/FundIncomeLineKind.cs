namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What a line of a fund income is about (docs/features/fund-income.md R11 to R15).</summary>
public enum FundIncomeLineKind
{
    Holding = 0,
    Dividend = 1,
    Interest = 2,
    Disposal = 3,
    ManagementFee = 4,
    Expense = 5
}
