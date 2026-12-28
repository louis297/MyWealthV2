namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>Where the tax of a fund for a quarter is (docs/features/fund-tax.md R14, R18, R24).</summary>
public enum FundTaxQuarterStatus
{
    /// <summary>A day of its income is not complete, and nobody released it yet.</summary>
    Held = 0,

    /// <summary>The next published pricing day applies it.</summary>
    Ready = 1,

    /// <summary>Units were cancelled and issued for it. It never changes again but for its payment.</summary>
    Applied = 2
}
