namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What a managed fund is charged for (docs/features/fund-charges.md R3). Stored as an int.</summary>
public enum FundChargeKind
{
    /// <summary>The fee of the firm that manages the fund: a rate a year on its assets.</summary>
    ManagementFee = 0,

    /// <summary>One <see cref="FundExpense"/>.</summary>
    Expense = 1
}
