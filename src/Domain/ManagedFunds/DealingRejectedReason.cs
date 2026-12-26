namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>Why an instruction could not be dealt (docs/features/fund-dealing.md R17).</summary>
public enum DealingRejectedReason
{
    /// <summary>The amount buys no unit at the price, or the account holds none.</summary>
    NoUnits = 0
}
