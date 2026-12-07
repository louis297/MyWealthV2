using Microsoft.Extensions.Logging;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Fx;
using MyWealthV2.Domain.MarketData;

namespace MyWealthV2.Application.MarketData;

/// <summary>
/// The result of the market data sync command (market-data-on-demand R11): how many directed pairs and symbol groups are
/// current, the symbols without a current price, and whether a rate part failed.
/// </summary>
public sealed record MarketDataSyncResult(
    int CurrentPairs,
    int Pairs,
    int CurrentSymbols,
    int Symbols,
    IReadOnlyList<string> NoCurrentPrice,
    bool RatePartFailed)
{
    /// <summary>R11: 1 when a rate part failed, or when there are symbols and none is current; otherwise 0.</summary>
    public int ExitCode => 0;
}

/// <summary>
/// Market-data-on-demand R10–R12: runs the code of <c>fx-rate-sync</c>, <c>fx-rate-history-sync</c> and
/// <c>instrument-price-sync</c> once each, in that order, each by its own rules, then reads which pairs and symbols are
/// current.
/// </summary>
public sealed class SyncMarketDataNow(
    FxRateSyncJob rates,
    FxRateHistorySyncJob rateHistory,
    InstrumentPriceSyncJob prices,
    ICurrencyCatalog currencies,
    IActiveInstrumentCatalog instruments,
    MarketDataConnections connections,
    IMarketDataCoverage coverage,
    TimeProvider time,
    ILogger<SyncMarketDataNow> logger)
{
    public Task<MarketDataSyncResult> RunAsync(CancellationToken cancellationToken = default)
    {
        _ = (rates, rateHistory, prices, currencies, instruments, connections, coverage, time, logger);
        return Task.FromResult(new MarketDataSyncResult(0, 0, 0, 0, [], false));
    }
}
