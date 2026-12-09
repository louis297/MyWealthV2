using MyWealthV2.Application.Reports.CustomerTradeConfirmation;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.UnitTests.Reports.CustomerTradeConfirmation;

/// <summary>
/// The example of trade-confirmation §1.1: A's fill of 10 ACME.SIM at 100.12 USD, trade date 2026-12-10, settlement
/// date 2026-12-12, contract note SIM-CN-0007, gross 1,001.20 and brokerage 5.00 on a Custodial USD account.
/// </summary>
internal static class TradeConfirmationFixture
{
    public static readonly Guid TransactionId = Guid.Parse("3f2a9c41-0b7e-4d15-9a63-2c8e5f1d7b90");

    public static readonly Guid ReversalId = Guid.Parse("b81d4e27-6c3a-4f90-8e15-7a2d9c0b3e44");

    public static readonly DateTimeOffset GeneratedAt = new(2026, 12, 10, 10, 0, 13, TimeSpan.Zero);

    public static readonly DateTimeOffset ReadAt = new(2026, 12, 11, 9, 30, 0, TimeSpan.Zero);

    public static FirmDetails Firm => new("Demo Wealth Limited", "1 Example Street\nWellington 6011", "Questions: trades@demo.example", null);

    public static TradeTransactionSource Buy(decimal? fee = 5.00m, string? brokerReference = "SIM-CN-0007", TradeFxSource? fx = null) =>
        new(TransactionId, new DateTimeOffset(2026, 12, 10, 10, 0, 5, TimeSpan.Zero), "ACME.SIM", "Acme Corporation", "USD", 10m,
            -1001.20m, fee is null ? null : -fee, 100.12m, new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 12), brokerReference, fx);

    /// <summary>A sale of 4 ACME.SIM at 100.12 USD on an NZD account at 1.6543 NZD per USD: 662.51 NZD gross, 8.27 fee.</summary>
    public static TradeTransactionSource SellInNzd() =>
        new(TransactionId, new DateTimeOffset(2026, 12, 10, 10, 0, 5, TimeSpan.Zero), "ACME.SIM", "Acme Corporation", "USD", -4m,
            662.51m, -8.27m, 100.12m, new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 12), "SIM-CN-0008",
            new TradeFxSource("USD", "NZD", 1.6543m, new DateOnly(2026, 12, 9)));

    public static TradeConfirmationSources Sources(
        TradeTransactionSource? transaction = null,
        OrderSide side = OrderSide.Buy,
        string accountCurrency = "USD",
        decimal? netCash = -1006.20m,
        bool ofRebalance = false,
        OrderFillStatus status = OrderFillStatus.Posted,
        DateTimeOffset? brokenAt = null,
        string? breakReason = null,
        FillBreakOutcome? outcome = null,
        TradeReversalSource? reversal = null,
        FirmDetails? firm = null) =>
        new(
            "Demo Advisory",
            firm ?? Firm,
            "Ava Customer",
            "Ava Custodial USD",
            accountCurrency,
            new TradeOrderSource(side, 10m, new DateTimeOffset(2026, 12, 9, 22, 15, 0, TimeSpan.Zero), ofRebalance),
            new TradeFillSource(status, netCash, brokenAt, breakReason, outcome),
            transaction ?? Buy(),
            reversal,
            new Dictionary<string, int> { ["USD"] = 2, ["NZD"] = 2, ["JPY"] = 0 });

    public static TradeConfirmationContent Confirmation(TradeConfirmationSources? sources = null) =>
        TradeConfirmationReport.Build(sources ?? Sources(), TradeDocuments.Confirmation, GeneratedAt, GeneratedAt);

    /// <summary>The notice of §1.1: the buy broken on 2026-12-11 and reversed the same day.</summary>
    public static TradeConfirmationSources Broken(
        FillBreakOutcome outcome = FillBreakOutcome.Reversed, string? reason = "Broken by the exchange", OrderSide side = OrderSide.Buy,
        TradeTransactionSource? transaction = null, decimal? netCash = -1006.20m, decimal reversalNet = 1006.20m) =>
        Sources(
            transaction, side, netCash: netCash, status: OrderFillStatus.Broken, brokenAt: new DateTimeOffset(2026, 12, 11, 2, 0, 0, TimeSpan.Zero),
            breakReason: reason, outcome: outcome,
            reversal: outcome == FillBreakOutcome.Reversed
                ? new TradeReversalSource(ReversalId, new DateTimeOffset(2026, 12, 11, 2, 0, 1, TimeSpan.Zero), reversalNet)
                : null);

    public static TradeConfirmationContent Cancellation(TradeConfirmationSources? sources = null) =>
        TradeConfirmationReport.Build(sources ?? Broken(), TradeDocuments.Cancellation, ReadAt, ReadAt);

    /// <summary>Every line of the content as text, in order: the header, then each block.</summary>
    public static List<string> Text(TradeConfirmationContent content)
    {
        var lines = new List<string>(content.Header);
        foreach (var block in content.Blocks)
        {
            switch (block)
            {
                case TradeConfirmationHeading heading:
                    lines.Add($"# {heading.Text}");
                    break;
                case TradeConfirmationText text:
                    lines.Add(text.Text);
                    break;
                case TradeConfirmationLines table:
                    lines.AddRange(table.Lines.Select(line => $"{line.Label}: {line.Value}"));
                    break;
            }
        }

        return lines;
    }
}
