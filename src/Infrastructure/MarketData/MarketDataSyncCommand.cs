using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MyWealthV2.Application.MarketData;

namespace MyWealthV2.Infrastructure.MarketData;

/// <summary>
/// Market-data-on-demand R9–R13: the operator command <c>worker --sync-market-data</c>. It runs the code of the three
/// market data jobs once, logs one result line and exits with its code. Nothing runs it automatically.
/// </summary>
public static class MarketDataSyncCommand
{
    public const string Argument = "--sync-market-data";

    /// <summary>R9: only when the first argument is exactly <see cref="Argument"/>.</summary>
    public static bool IsRequested(string[] args) => args.Length > 0 && string.Equals(args[0], Argument, StringComparison.Ordinal);

    /// <summary>R10, R11: runs <see cref="SyncMarketDataNow"/>, logs its result and answers the exit code.</summary>
    public static async Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(MarketDataSyncCommand).FullName!);
        try
        {
            await using var scope = services.CreateAsyncScope();
            var result = await scope.ServiceProvider.GetRequiredService<SyncMarketDataNow>().RunAsync(cancellationToken);
            logger.LogInformation(
                "Market data sync: rates current for {CurrentPairs} of {Pairs} directed pairs; prices current for {CurrentSymbols} of {Symbols} symbols; no current price: {NoCurrentPrice}",
                result.CurrentPairs,
                result.Pairs,
                result.CurrentSymbols,
                result.Symbols,
                result.NoCurrentPrice.Count == 0 ? "none" : string.Join(", ", result.NoCurrentPrice));
            return result.ExitCode;
        }
        catch (Exception exception)
        {
            // R11: any failure outside the three parts.
            logger.LogError(exception, "Market data sync failed.");
            return 1;
        }
    }
}
