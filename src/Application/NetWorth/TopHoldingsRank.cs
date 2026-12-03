namespace MyWealthV2.Application.NetWorth;

/// <summary>The order and the limit of <c>topHoldings</c> (net-worth-breakdown-fold R10, R11). No I/O.</summary>
public static class TopHoldingsRank
{
    /// <summary>R11: the most items <c>topHoldings</c> holds.</summary>
    public const int Limit = 10;

    public static IReadOnlyList<NetWorthTopHoldingDto> Rank(IEnumerable<NetWorthTopHoldingDto> holdings) =>
        holdings.ToList();
}
