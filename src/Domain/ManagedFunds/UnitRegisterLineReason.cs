namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>Why units were issued or cancelled (docs/features/fund-dealing.md R19).</summary>
public enum UnitRegisterLineReason
{
    /// <summary>An application was dealt.</summary>
    Application = 0,

    /// <summary>A redemption was dealt.</summary>
    Redemption = 1
}
