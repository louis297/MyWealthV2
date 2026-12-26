namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>The status of a fund expense (docs/features/fund-charges.md R7). Stored as an int.</summary>
public enum FundExpenseStatus
{
    /// <summary>Entered by one person; it accrues nothing.</summary>
    Proposed = 0,

    /// <summary>Approved by a second person; nothing of it changes but its last day, by a stop.</summary>
    Approved = 1
}
