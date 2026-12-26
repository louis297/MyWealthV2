namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What an instruction asks a managed fund for (docs/features/fund-dealing.md R3).</summary>
public enum DealingInstructionKind
{
    /// <summary>To issue units for an amount of money.</summary>
    Application = 0,

    /// <summary>To cancel units against money.</summary>
    Redemption = 1
}
