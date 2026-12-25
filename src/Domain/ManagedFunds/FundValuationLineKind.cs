namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What a line of a fund valuation counts (docs/features/fund-valuation.md R8, R11).</summary>
public enum FundValuationLineKind
{
    Account = 0,
    DividendReceivable = 1
}
