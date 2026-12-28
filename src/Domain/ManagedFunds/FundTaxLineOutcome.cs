namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What was done with the tax of one Account for a quarter (docs/features/fund-tax.md R20).</summary>
public enum FundTaxLineOutcome
{
    /// <summary>Units were cancelled for the net tax.</summary>
    UnitsCancelled = 0,

    /// <summary>Units were issued for a credit.</summary>
    UnitsIssued = 1,

    /// <summary>No net tax, or a credit worth less than the smallest part of a unit.</summary>
    NothingToAdjust = 2,

    /// <summary>The unit holder notified 0 %: the income and the credits are their own to return.</summary>
    ZeroRated = 3,

    /// <summary>The unit holder is exiting (R21): taxed at 0 %, and a residual holding is cancelled whole.</summary>
    Exited = 4
}
