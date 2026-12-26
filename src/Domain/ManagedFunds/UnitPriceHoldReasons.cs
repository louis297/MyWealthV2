namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What holds a unit price back (docs/features/fund-units.md R23; docs/features/fund-dealing.md R33). Every reason that applies is stored.</summary>
[Flags]
public enum UnitPriceHoldReasons
{
    None = 0,

    /// <summary>The fund valuation of the day leaves something out.</summary>
    IncompleteValuation = 1,

    /// <summary>The price that was worked out is not above 0.</summary>
    NoValue = 2,

    /// <summary>The price moved further from the last published price than the limit of the fund.</summary>
    PriceMove = 4,

    /// <summary>The unit register does not agree with the holdings of the unit.</summary>
    RegisterDiffers = 8,

    /// <summary>The fund has value and no unit on issue, and an application waits for the price of the day.</summary>
    ValueWithoutUnits = 16
}
