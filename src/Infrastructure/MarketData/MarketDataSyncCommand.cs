namespace MyWealthV2.Infrastructure.MarketData;

/// <summary>
/// Market-data-on-demand R9–R13: the operator command <c>worker --sync-market-data</c>. It runs the code of the three
/// market data jobs once, logs one result line and exits with its code. Nothing runs it automatically.
/// </summary>
public static class MarketDataSyncCommand
{
    public const string Argument = "--sync-market-data";

    /// <summary>R9: only when the first argument is exactly <see cref="Argument"/>.</summary>
    public static bool IsRequested(string[] args) => false;
}
