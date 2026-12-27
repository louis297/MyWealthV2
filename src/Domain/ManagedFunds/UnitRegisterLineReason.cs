namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>Why units were issued or cancelled (docs/features/fund-dealing.md R19).</summary>
public enum UnitRegisterLineReason
{
    /// <summary>An application was dealt.</summary>
    Application = 0,

    /// <summary>A redemption was dealt.</summary>
    Redemption = 1,

    /// <summary>An account that got too little by a pricing error was issued units at no cost
    /// (docs/features/fund-pricing-errors.md R27).</summary>
    PricingErrorCompensation = 2
}
