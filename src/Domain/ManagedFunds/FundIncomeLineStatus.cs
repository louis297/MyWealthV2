namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What a line of a fund income counts as (docs/features/fund-income.md R10 to R15).</summary>
public enum FundIncomeLineStatus
{
    Income = 0,
    Deduction = 1,

    /// <summary>Seen, and not income, for the reason of the line.</summary>
    NotIncome = 2,

    /// <summary>The platform has no amount for it, so the day is not complete (R20).</summary>
    NotWorkedOut = 3
}
