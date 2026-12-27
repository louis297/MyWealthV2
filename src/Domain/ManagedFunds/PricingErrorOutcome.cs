namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What two people of the firm say of a pricing error (docs/features/fund-pricing-errors.md R21).</summary>
public enum PricingErrorOutcome
{
    /// <summary>Those who got too little are compensated and the firm pays the fund.</summary>
    Material = 0,

    /// <summary>Nothing is issued or paid.</summary>
    NotMaterial = 1
}
