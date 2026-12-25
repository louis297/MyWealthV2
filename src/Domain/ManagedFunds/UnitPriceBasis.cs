namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What a unit price was made from (docs/features/fund-units.md R22, R30).</summary>
public enum UnitPriceBasis
{
    /// <summary>No unit was on issue at the end of the day before: the launch price of the fund.</summary>
    Launch = 0,

    /// <summary>The net asset value of the day divided by the units on issue at the end of the day before.</summary>
    NetAssetValue = 1,

    /// <summary>A net asset value that one person stated and a second person approved.</summary>
    StatedValue = 2
}
