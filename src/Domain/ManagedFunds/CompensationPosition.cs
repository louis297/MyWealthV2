namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What a pricing error did to one Account (docs/features/fund-pricing-errors.md R17).</summary>
public enum CompensationPosition
{
    /// <summary>It got too little.</summary>
    Disadvantaged = 0,

    /// <summary>It got too much, and keeps it.</summary>
    Advantaged = 1,

    /// <summary>Its deals add up to no difference.</summary>
    Unaffected = 2
}
