namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>Whether a pricing day has its price (docs/features/fund-units.md R20).</summary>
public enum UnitPriceStatus
{
    /// <summary>Something holds the price back; a person settles it (R25, R28).</summary>
    Held = 0,

    /// <summary>The day has a price, which never changes (R24, R26).</summary>
    Published = 1,

    /// <summary>A person passed the day over: it never gets a price (R31).</summary>
    NotPriced = 2
}
