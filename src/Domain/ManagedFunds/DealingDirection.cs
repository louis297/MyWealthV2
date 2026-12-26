namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>Which way the money of a dealing settlement goes (docs/features/fund-dealing.md R23).</summary>
public enum DealingDirection
{
    /// <summary>The client money account pays the fund bank account.</summary>
    Applications = 0,

    /// <summary>The fund bank account pays the client money account.</summary>
    Redemptions = 1
}
