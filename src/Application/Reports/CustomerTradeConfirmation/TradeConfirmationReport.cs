using System.Globalization;
using MyWealthV2.Application.Reports.Charts;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Reports.CustomerTradeConfirmation;

/// <summary>
/// Builds the content of a trade confirmation or a trade cancellation notice from what was read (trade-confirmation
/// R17–R24). It forms no figure: it prints the stored amounts and checks that they add up.
/// </summary>
public static class TradeConfirmationReport
{
    public const string ConfirmationTitle = "Trade Confirmation";

    public const string CancellationTitle = "Trade Cancellation Notice";

    public const string CheckFailureMessage = "The gross amount and the brokerage of this trade do not add up to its net amount.";

    private const string BrokerageNote =
        "Brokerage is worked out on the whole order. When an order is filled in more than one trade, each confirmation shows the part charged with that trade.";

    public static TradeConfirmationContent Build(
        TradeConfirmationSources sources, string document, DateTimeOffset generatedAt, DateTimeOffset readAt)
    {
        ArgumentNullException.ThrowIfNull(sources);
        var page = new Page(sources);
        var cancellation = document == TradeDocuments.Cancellation;
        var title = cancellation ? CancellationTitle : ConfirmationTitle;
        var reference = Reference(sources.Transaction.PublicId);
        var header = new List<string>
        {
            $"Customer: {sources.CustomerName}",
            $"Account: {sources.AccountName} ({sources.AccountCurrency})",
            $"Reference: {reference}",
            $"Generated: {Instant(generatedAt)} (UTC)"
        };

        var blocks = cancellation ? page.Cancellation(readAt) : page.Confirmation();
        return new TradeConfirmationContent(
            FirmBlockOf(sources), title, header, blocks, sources.CustomerName, $"{title} {reference}", page.CheckFailure());
    }

    /// <summary>R19, customer-statement R31: the name to print, or the Tenant's, then each line of the address, the
    /// contact line and the note.</summary>
    public static IReadOnlyList<string> FirmBlockOf(TradeConfirmationSources sources)
    {
        var details = sources.FirmDetails;
        var lines = new List<string> { details.Name ?? sources.TenantName };
        lines.AddRange(details.AddressLines);
        if (details.Contact is { } contact)
        {
            lines.Add(contact);
        }

        if (details.Note is { } note)
        {
            lines.Add(note);
        }

        return lines;
    }

    private sealed class Page(TradeConfirmationSources sources)
    {
        private TradeTransactionSource Transaction => sources.Transaction;

        private bool IsBuy => sources.Order.Side == OrderSide.Buy;

        /// <summary>R22: the first line of the firm block.</summary>
        private string Firm => sources.FirmDetails.Name ?? sources.TenantName;

        public List<TradeConfirmationBlock> Confirmation()
        {
            var blocks = new List<TradeConfirmationBlock> { new TradeConfirmationHeading("The trade") };
            blocks.AddRange(Trade());
            blocks.Add(new TradeConfirmationHeading("The amounts"));
            blocks.AddRange(Amounts());
            blocks.Add(new TradeConfirmationHeading("About this document"));
            blocks.Add(new TradeConfirmationText($"This confirms a trade {Firm} made for you through its broker. It is not advice."));
            blocks.Add(new TradeConfirmationText(
                "The cash and the securities of this trade are in your account from the day it was booked. Cash from a sale can be withdrawn once the trade has settled."));
            blocks.AddRange(CheckThis());
            blocks.Add(new TradeConfirmationText("The trade date and the settlement date are the broker's. Every other date is a UTC date."));
            return blocks;
        }

        /// <summary>R23: the break, the trade as it was confirmed, what happened to its entries as known at
        /// <paramref name="readAt"/>, and the statements of a notice.</summary>
        public List<TradeConfirmationBlock> Cancellation(DateTimeOffset readAt)
        {
            var fill = sources.Fill;
            var blocks = new List<TradeConfirmationBlock>();
            if (fill.BrokenAt is { } brokenAt)
            {
                blocks.Add(new TradeConfirmationText($"The broker cancelled this trade on {Day(brokenAt)}."));
            }

            if (!string.IsNullOrWhiteSpace(fill.BreakReason))
            {
                blocks.Add(new TradeConfirmationText($"Reason given by the broker: {fill.BreakReason}"));
            }

            blocks.Add(new TradeConfirmationHeading("The trade as it was confirmed"));
            blocks.AddRange(Trade());
            blocks.AddRange(Amounts());
            blocks.Add(new TradeConfirmationHeading("What happened"));
            blocks.AddRange(Outcome());
            blocks.Add(new TradeConfirmationHeading("About this document"));
            blocks.Add(new TradeConfirmationText(
                $"This tells you that the broker cancelled a trade {Firm} had confirmed to you. It is not advice."));
            blocks.Add(new TradeConfirmationText($"This is what was known at {Instant(readAt)} (UTC)."));
            blocks.AddRange(CheckThis());
            blocks.Add(new TradeConfirmationText("The trade date and the settlement date are the broker's. Every other date is a UTC date."));
            return blocks;
        }

        /// <summary>R23: one sentence by the outcome of the break as it is now.</summary>
        private IEnumerable<TradeConfirmationBlock> Outcome()
        {
            switch (sources.Fill.BreakOutcome)
            {
                case FillBreakOutcome.Reversed when sources.Reversal is { } reversal:
                    var direction = IsBuy ? "was paid back into your account." : "was taken back from your account.";
                    yield return new TradeConfirmationText(
                        $"The entries of this trade were reversed on {Day(reversal.BookedAt)}. {Amount(reversal.NetCash)} {direction}");
                    yield return new TradeConfirmationText($"Reference of the reversal: {Reference(reversal.PublicId)}");
                    break;
                case FillBreakOutcome.NotApplied:
                    yield return new TradeConfirmationText($"The entries of this trade are still in your account. {Firm} is correcting your account.");
                    break;
                case FillBreakOutcome.ResolvedByHand:
                    yield return new TradeConfirmationText(
                        $"The entries of this trade were not reversed. {Firm} has corrected your account with other entries.");
                    break;
            }
        }

        /// <summary>R20: the table of the trade, and the sentence of a rebalance under it.</summary>
        private IEnumerable<TradeConfirmationBlock> Trade()
        {
            var instrument = $"{Transaction.Symbol}";
            var lines = new List<TradeConfirmationLine>
            {
                new(IsBuy ? "We bought for you" : "We sold for you",
                    $"{Plain(Math.Abs(Transaction.Quantity))} {instrument}, {Transaction.InstrumentName}"),
                new("Price", $"{Plain(Transaction.Price)} {Transaction.QuoteCurrency} per unit"),
                new("Trade date", Day(Transaction.TradeDate)),
                new("Settlement date", Day(Transaction.SettlementDate)),
                new("Booked to your account", Day(Transaction.BookedAt))
            };
            if (Transaction.BrokerReference is { } brokerReference)
            {
                lines.Add(new TradeConfirmationLine("Broker reference", brokerReference));
            }

            lines.Add(new TradeConfirmationLine(
                "Order", $"{(IsBuy ? "Buy" : "Sell")} {Plain(sources.Order.Quantity)} {instrument}, placed {Day(sources.Order.PlacedAt)}"));
            yield return new TradeConfirmationLines(lines);
            if (sources.Order.OfRebalance)
            {
                yield return new TradeConfirmationText("This trade is part of a rebalance of your portfolio.");
            }
        }

        /// <summary>R21: the three amounts in the Account's currency without a sign, and the sentences under them.</summary>
        private IEnumerable<TradeConfirmationBlock> Amounts()
        {
            yield return new TradeConfirmationLines([
                new TradeConfirmationLine("Gross amount", Amount(Transaction.Principal)),
                new TradeConfirmationLine("Brokerage", Transaction.Fee is { } fee ? Amount(fee) : "None"),
                new TradeConfirmationLine(
                    IsBuy ? "Total paid from your account" : "Net amount paid into your account",
                    sources.Fill.NetCash is { } net ? Amount(net) : "")
            ]);
            if (Transaction.Fx is { } fx)
            {
                yield return new TradeConfirmationText(
                    $"The price is in {fx.BaseCurrency}. The amounts were converted to {fx.QuoteCurrency} at {Plain(fx.Rate)}, the rate of {Day(fx.RateAsOfDate)}.");
            }

            if (Transaction.Fee is not null)
            {
                yield return new TradeConfirmationText(BrokerageNote);
            }
        }

        /// <summary>R22 statement 3, and the contact line of the firm after it.</summary>
        private IEnumerable<TradeConfirmationBlock> CheckThis()
        {
            yield return new TradeConfirmationText($"Check this against your own records. If it is not what you expect, tell {Firm}.");
            if (sources.FirmDetails.Contact is { } contact)
            {
                yield return new TradeConfirmationText(contact);
            }
        }

        /// <summary>
        /// R17: the gross amount and the brokerage, with their signs, add up to the net cash stored on the fill, to the
        /// cent of the Account's currency. Null when they do.
        /// </summary>
        public string? CheckFailure()
        {
            if (sources.Fill.NetCash is not { } net)
            {
                return CheckFailureMessage;
            }

            var places = PlacesOf(sources.AccountCurrency);
            var sum = Transaction.Principal + (Transaction.Fee ?? 0m);
            return Round(sum, places) == Round(net, places) ? null : CheckFailureMessage;
        }

        /// <summary>Reports §9.3: an amount in the Account's currency, without a sign, with the currency's decimal places.</summary>
        private string Amount(decimal value) =>
            $"{ReportChart.AmountText(Math.Abs(value), PlacesOf(sources.AccountCurrency))} {sources.AccountCurrency}";

        private int PlacesOf(string currency) => sources.DecimalPlaces.TryGetValue(currency, out var places) ? places : 2;

        private static decimal Round(decimal value, int places) => decimal.Round(value, places, MidpointRounding.AwayFromZero);
    }

    /// <summary>R19, customer-statement R23: the first 8 characters of the PublicId of a Transaction.</summary>
    private static string Reference(Guid transactionId) => transactionId.ToString("D")[..8];

    /// <summary>R20: a quantity, a price or a rate with up to 8 decimal places and no trailing zeros.</summary>
    private static string Plain(decimal value) =>
        decimal.Round(value, 8, MidpointRounding.AwayFromZero).ToString("#,0.########", CultureInfo.InvariantCulture);

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>The UTC date of an instant.</summary>
    private static string Day(DateTimeOffset instant) => Day(DateOnly.FromDateTime(instant.UtcDateTime));

    private static string Instant(DateTimeOffset instant) =>
        instant.ToUniversalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
}
