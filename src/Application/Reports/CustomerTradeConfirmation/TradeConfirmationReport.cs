namespace MyWealthV2.Application.Reports.CustomerTradeConfirmation;

/// <summary>
/// Builds the content of a trade confirmation or a trade cancellation notice from what was read (trade-confirmation
/// R17–R24). It forms no figure: it prints the stored amounts and checks that they add up.
/// </summary>
public static class TradeConfirmationReport
{
    public const string ConfirmationTitle = "Trade Confirmation";

    public const string CancellationTitle = "Trade Cancellation Notice";

    public static TradeConfirmationContent Build(
        TradeConfirmationSources sources, string document, DateTimeOffset generatedAt, DateTimeOffset readAt) =>
        throw new NotImplementedException();
}
