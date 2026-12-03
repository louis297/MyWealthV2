namespace MyWealthV2.Application.NetWorth;

/// <summary>The order and the limit of <c>topHoldings</c> (net-worth-breakdown-fold R10, R11). No I/O.</summary>
public static class TopHoldingsRank
{
    /// <summary>R11: the most items <c>topHoldings</c> holds.</summary>
    public const int Limit = 10;

    /// <summary>R10: the folded items by their value in the reporting currency, the largest first, then
    /// <c>symbol</c>, then <c>instrumentId</c>; after them the items that are not folded, by <c>currency</c>, then
    /// <c>marketValue</c> descending, then <c>symbol</c>, then <c>instrumentId</c>, so that amounts of two currencies
    /// are never ranked against each other. R11: the first <see cref="Limit"/> of that order.</summary>
    public static IReadOnlyList<NetWorthTopHoldingDto> Rank(IEnumerable<NetWorthTopHoldingDto> holdings)
    {
        var items = holdings.ToList();
        var folded = items
            .Where(item => item.Folded.Value is not null)
            .OrderByDescending(item => item.Folded.Value)
            .ThenBy(item => item.Symbol, StringComparer.Ordinal)
            .ThenBy(item => item.InstrumentId);
        var notFolded = items
            .Where(item => item.Folded.Value is null)
            .OrderBy(item => item.Currency, StringComparer.Ordinal)
            .ThenByDescending(item => item.MarketValue)
            .ThenBy(item => item.Symbol, StringComparer.Ordinal)
            .ThenBy(item => item.InstrumentId);
        return folded.Concat(notFolded).Take(Limit).ToList();
    }
}
