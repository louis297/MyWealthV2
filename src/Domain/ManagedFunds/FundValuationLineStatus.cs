namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>Whether a line of a fund valuation has a value in the base currency (docs/features/fund-valuation.md R12).</summary>
public enum FundValuationLineStatus
{
    Counted = 0,
    NoRate = 1,
    StaleRate = 2
}
