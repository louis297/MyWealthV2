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
    /// <summary>
    /// R11: 1 when a rate part failed, or when there are symbols and none is current; otherwise 0, also when some
    /// symbols have no current price, as the NZD and JPY symbols of the demo catalog never do.
    /// </summary>
    public int ExitCode => RatePartFailed || (Symbols > 0 && CurrentSymbols == 0) ? 1 : 0;
}

/// <summary>
/// Market-data-on-demand R10–R12: runs the code of <c>fx-rate-sync</c>, <c>fx-rate-history-sync</c> and
/// <c>instrument-price-sync</c> once each, in that order, each by its own rules, then reads which pairs and symbols are
/// current. A part that fails does not stop the next.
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
    /// <summary>R11: a row dated in the last this many days before today, or today, is current.</summary>
    public const int CurrentDays = 7;

    public async Task<MarketDataSyncResult> RunAsync(CancellationToken cancellationToken = default)
    {
        // R10: rates first, they spend no limited call (§11 point 12). A rate part fails as its job would be reported
        // failed: fx-rate-sync logs its own failures and returns, fx-rate-history-sync throws after every base was tried.
        var ratePartFailed = !await RunPartAsync("fx-rate-sync", rates.Sync, cancellationToken);
        ratePartFailed |= !await RunPartAsync("fx-rate-history-sync", rateHistory.Sync, cancellationToken);
        await RunPartAsync("instrument-price-sync", prices.Sync, cancellationToken);

        var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        var from = today.AddDays(-CurrentDays);

        // R11: the directed pairs of the active currencies.
        var codes = currencies.List(enabledOnly: true)
            .Select(currency => currency.Code.Trim().ToUpperInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var pairs = codes.SelectMany(code => codes.Where(other => other != code).Select(other => $"{code}|{other}")).ToList();
        var sourcedPairs = await coverage.PairsWithSourcedRateAsync(from, today, cancellationToken);

        // R11: the symbol groups the price job asks for. A group is current when every instrument of it is.
        var unserved = (await instruments.ListActiveAsync(cancellationToken))
            .Where(instrument => connections.For(instrument.Symbol) is null)
            .ToList();
        var groups = InstrumentPriceSyncJob.SymbolGroups(unserved);
        var sourced = await coverage.InstrumentsWithSourcedPriceAsync(
            unserved.Select(instrument => instrument.Id).ToList(), from, today, cancellationToken);
        var notCurrent = groups
            .Where(group => !group.All(instrument => sourced.Contains(instrument.Id)))
            .Select(group => group.Key.Symbol)
            .ToList();

        return new MarketDataSyncResult(
            pairs.Count(sourcedPairs.Contains),
            pairs.Count,
            groups.Count - notCurrent.Count,
            groups.Count,
            notCurrent,
            ratePartFailed);
    }

    private async Task<bool> RunPartAsync(string part, Func<CancellationToken, Task> run, CancellationToken cancellationToken)
    {
        try
        {
            await run(cancellationToken);
            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "Market data sync: {Part} failed.", part);
            return false;
        }
    }
}
