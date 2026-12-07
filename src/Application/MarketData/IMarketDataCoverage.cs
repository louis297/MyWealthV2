namespace MyWealthV2.Application.MarketData;

/// <summary>
/// Market-data-on-demand R11: which pairs and instruments have a stored row in a range of days from a source, that is,
/// with a source other than the rich seed's.
/// </summary>
public interface IMarketDataCoverage
{
    /// <summary>The directed pairs, as <c>BASE|QUOTE</c>, with a sourced rate dated <paramref name="from"/> to <paramref name="to"/>.</summary>
    Task<IReadOnlySet<string>> PairsWithSourcedRateAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default);

    /// <summary>Those of <paramref name="instrumentIds"/> with a sourced price dated <paramref name="from"/> to <paramref name="to"/>.</summary>
    Task<IReadOnlySet<int>> InstrumentsWithSourcedPriceAsync(
        IReadOnlyCollection<int> instrumentIds, DateOnly from, DateOnly to, CancellationToken cancellationToken = default);
}
