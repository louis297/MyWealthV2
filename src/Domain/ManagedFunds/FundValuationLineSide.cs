namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>The side a line of a fund valuation is on, by its kind (docs/features/fund-valuation.md R13). Not stored.</summary>
public enum FundValuationLineSide
{
    Asset = 0,
    Liability = 1
}
