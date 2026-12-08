using System.Globalization;
using MyWealthV2.Application.Performance;
using MyWealthV2.Application.Reports.Charts;
using MyWealthV2.Domain.Performance;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Reports.CustomerStatement;

/// <summary>
/// The content of the Customer Statement (docs/features/customer-statement.md §4.3, §4.4). No I/O. The one place the
/// words of the statement are chosen. Every amount is a field of the performance read, of a stored valuation or of a
/// Transaction item (R11).
/// </summary>
public static class CustomerStatementReport
{
    public const string Title = "Customer Statement";

    public const string NotAvailable = "not available";

    public static CustomerStatementContent Build(
        CustomerPerformanceRead read,
        CustomerStatementSources sources,
        CustomerStatementBinding snapshot,
        DateTimeOffset generatedAt,
        DateTimeOffset readAt)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(snapshot);
        var result = read.Return ?? throw new InvalidOperationException($"The performance of the customer has no return: {read.Status}.");
        var report = new Report(read, result, sources, snapshot, generatedAt, readAt);
        return new CustomerStatementContent(
            report.FirmBlock(), Title, report.Header(), report.Sections(), report.Status, sources.CustomerName, snapshot.From, snapshot.To, null);
    }

    /// <summary>R31: the name to print, or the Tenant's, then each line of the address, the contact line and the note.</summary>
    public static IReadOnlyList<string> FirmBlockOf(CustomerStatementSources sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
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

    private sealed class Report(
        CustomerPerformanceRead read,
        AccountReturn result,
        CustomerStatementSources sources,
        CustomerStatementBinding snapshot,
        DateTimeOffset generatedAt,
        DateTimeOffset readAt)
    {
        private string Currency => read.Currency;

        private string Firm => FirmBlockOf(sources)[0];

        /// <summary>R14: Incomplete when the value at the start, the value at the end or a payment has no figure.</summary>
        public StatementStatus Status => result.TimeWeighted.Status is ReturnStatus.OpeningIncomplete or ReturnStatus.ClosingIncomplete
            or ReturnStatus.FlowNotValued
            ? StatementStatus.Incomplete
            : StatementStatus.Complete;

        public IReadOnlyList<string> FirmBlock() => FirmBlockOf(sources);

        /// <summary>R15: the header after the firm block and the title.</summary>
        public List<string> Header() =>
        [
            $"Customer: {sources.CustomerName}",
            $"Period: {Day(snapshot.From)} to {Day(snapshot.To)}",
            $"Generated: {Instant(generatedAt)}. Figures read at: {Instant(readAt)}",
            $"All amounts are in {Currency}, the reporting currency of {Firm}, unless a currency code is written beside them. A day is a UTC date.",
            Status == StatementStatus.Incomplete ? "Status: Incomplete. See section 1." : "Status: Complete"
        ];

        public List<StatementSection> Sections() =>
        [
            new("1. Summary", Summary()),
            new("2. About this statement", About()),
            new($"3. What we hold for you at the end of {Day(snapshot.To)}", Holdings()),
            new("4. Cash entries", []),
            new("5. Security entries", []),
            new("6. Income and tax", []),
            new("7. Fees", [])
        ];

        /// <summary>R15: six lines of the read that add up, and what is under them.</summary>
        private List<StatementBlock> Summary()
        {
            var amounts = result.Amounts;
            var startsAtTheFirstDay = read.FirstDay is { } first && result.From <= first;
            var rows = new List<IReadOnlyList<string>>
            {
                new[] { startsAtTheFirstDay ? "Value at the start" : $"Value at the start ({Day(result.From.AddDays(-1))})", Amount(result.StartValue) },
                new[] { "Paid in", Amount(amounts.MoneyIn) },
                new[] { "Paid out", Amount(-amounts.MoneyOut) }
            };
            if (amounts.WithholdingTax > 0m)
            {
                rows.Add(["of which tax withheld for you", Amount(amounts.WithholdingTax)]);
            }

            rows.Add(["Investment result before advisory fees", Amount(amounts.GainBeforeAdvisoryFees)]);
            rows.Add(["Advisory fees", Amount(-amounts.AdvisoryFees)]);
            rows.Add([$"Value at the end ({Day(snapshot.To)})", Amount(result.EndValue)]);

            var blocks = new List<StatementBlock> { new StatementTable(["", "Amount"], rows) };
            if (startsAtTheFirstDay || result.From > snapshot.From)
            {
                blocks.Add(new StatementText($"Nothing was held for you before {Day(result.From)}."));
            }

            if (IncompleteSentence() is { } sentence)
            {
                blocks.Add(new StatementText(sentence));
            }

            if (read.Days.Count > 0 && read.Days[^1].Fold.Lines.Any(line => line.Currency != Currency))
            {
                blocks.Add(new StatementText("The value at the end, by currency:"));
                blocks.AddRange(read.Days[^1].Fold.Lines.Select(line => new StatementText(line.Currency == Currency
                    ? $"{line.Currency}: {Amount(line.Total)}"
                    : $"{line.Currency}: {Amount(line.Total, line.Currency)} at {(line.Fx is { } fx ? $"{Plain(fx.Rate)} (row of {Day(fx.AsOfDate)})" : NotAvailable)}: {Amount(line.Value)}")));
            }

            var timeWeighted = result.TimeWeighted;
            if (timeWeighted.Status == ReturnStatus.Ok && timeWeighted.Net.ReturnPercent is { } percent)
            {
                blocks.Add(new StatementText($"Return of the period, time-weighted, after advisory fees: {Percent(percent)}."));
                if (timeWeighted.Approximate)
                {
                    blocks.Add(new StatementText($"Approximate: {timeWeighted.BridgedDays} day(s) could not be used."));
                }
            }
            else
            {
                blocks.Add(new StatementText("Return of the period: not available."));
            }

            blocks.Add(new StatementText("The Performance Report has the returns in detail."));
            return blocks;
        }

        /// <summary>§4.4, the table "Incomplete".</summary>
        private string? IncompleteSentence() => result.TimeWeighted.Status switch
        {
            ReturnStatus.OpeningIncomplete =>
                $"The value at the start is incomplete: on {Day(result.From.AddDays(-1))} a holding had no price, or a currency had no exchange rate.",
            ReturnStatus.ClosingIncomplete =>
                $"The value at the end is incomplete: on {Day(snapshot.To)} a holding had no price, or a currency had no exchange rate. Section 3 shows what could not be valued.",
            ReturnStatus.FlowNotValued =>
                $"A payment in or out could not be converted to {Currency}, so not every amount of this table is available.",
            _ => null
        };

        /// <summary>R16: the statements of section 2, each when it applies.</summary>
        private List<StatementBlock> About()
        {
            var texts = new List<string>
            {
                $"This statement shows what {Firm} held for you on the platform at the end of {Day(snapshot.To)}, and every entry in your accounts from {Day(snapshot.From)} to {Day(snapshot.To)}. It is not advice and it is not a tax statement.",
                $"Check it against your own records. If a holding or an entry is not what you expect, tell {Firm}."
                + (sources.FirmDetails.Contact is { } contact ? $" {contact}" : "")
            };
            if (sources.ExternalAccounts.Count > 0)
            {
                texts.Add("This statement covers the accounts held on the platform. Not in this statement:");
                texts.AddRange(sources.ExternalAccounts.Select(name =>
                    $"{name}: held elsewhere. Your adviser records it from outside statements. The platform has not checked its figures."));
            }

            texts.Add("A day is a UTC date. An entry is listed on the day it was booked. The values are those of the end of each day.");
            var otherCurrency = sources.Accounts.Any(account => account.Currency != Currency)
                                || read.Days.Any(day => day.Fold.Lines.Any(line => line.Currency != Currency));
            texts.Add("A holding is valued at the latest price on or before the day. Section 3 shows the price and its date."
                      + (otherCurrency ? $" A value in another currency is converted to {Currency} at the exchange rate of its own day." : ""));
            texts.Add("Not in any value: interest earned and not yet paid, a dividend announced and not yet paid, an advisory fee earned by your adviser and not yet collected, and an advisory fee that is owed and unpaid.");
            texts.Add("Investment result before advisory fees is what your holdings and your cash earned or lost: changes of prices and of exchange rates, and income, less brokerage and tax kept by other countries.");
            if (result.Amounts.WithholdingTax > 0m)
            {
                texts.Add("Tax withheld for you from interest and dividends (RWT and NRWT) is part of Paid out: it was taken from your income for Inland Revenue.");
            }

            if (result.Flows.Any(flow => flow.Effect == LegEffect.Internal))
            {
                texts.Add("Money moved between your own accounts on the platform is listed in each account in section 4. It is neither paid in nor paid out in section 1.");
            }

            texts.Add("The stored values of the days in this statement do not change. A statement made later for the same period can differ only when the reporting currency of the firm was changed, or when an exchange rate was added for a day the firm has not closed.");
            texts.Add($"You may ask {Firm} for a copy of its latest assurance report: the report of an independent auditor on how {Firm} holds and records the money and investments of its clients.");
            return texts.Select(text => (StatementBlock)new StatementText(text)).ToList();
        }

        /// <summary>R17: what is held at the end, from the stored valuation of the last day of each account.</summary>
        private List<StatementBlock> Holdings()
        {
            var blocks = new List<StatementBlock>();
            var quoteCurrencies = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var account in sources.Accounts.Where(account => account.ClosingDay == snapshot.To))
            {
                blocks.Add(new StatementText($"{account.Name} ({account.Currency})", Heading: true));
                if (account.Closing is not { } closing)
                {
                    blocks.Add(new StatementText($"The stored value of {Day(account.ClosingDay)} is {NotAvailable}."));
                    continue;
                }

                var rows = new List<IReadOnlyList<string>> { new[] { "Cash", "", "", "", Amount(closing.Cash, account.Currency), "", "" } };
                foreach (var line in closing.Lines)
                {
                    if ((line.PriceCurrency ?? line.CostCurrency) is { } quote)
                    {
                        quoteCurrencies.Add(quote);
                    }

                    var known = line.CostStatus == ValuationCostStatus.Known;
                    rows.Add(
                    [
                        $"{line.Symbol} {line.Name}",
                        Plain(line.Quantity),
                        line.PriceAmount is { } price && line.PriceCurrency is { } priceCurrency
                            ? $"{Plain(price)} {priceCurrency}{(line.PriceDate is { } date ? $" ({Day(date)})" : "")}"
                            : NotAvailable,
                        line.MarketValue is { } market && line.PriceCurrency is { } marketCurrency ? Coded(market, marketCurrency) : NotAvailable,
                        line.Status == ValuationLineStatus.Valued
                            ? Amount(line.Value, account.Currency)
                            : $"{NotAvailable}\n{StatusLabel(line.Status)}",
                        known && line.Cost is { } cost && line.CostCurrency is { } costCurrency ? Coded(cost, costCurrency) : NotAvailable,
                        known && line.UnrealisedGain is { } gain && line.CostCurrency is { } gainCurrency ? Coded(gain, gainCurrency) : NotAvailable
                    ]);
                }

                rows.Add(["Holdings", "", "", "", Amount(closing.HoldingsValue, account.Currency), "", ""]);
                rows.Add(["Total", "", "", "", Amount(closing.Total, account.Currency), "", ""]);
                blocks.Add(new StatementTable(["Line", "Quantity", "Price", "Market value", "Value", "Cost", "Unrealised gain"], rows));
                if (closing.Lines.Any(line => line.Status != ValuationLineStatus.Valued))
                {
                    blocks.Add(new StatementText("This account could not be valued in full."));
                }
            }

            blocks.Add(new StatementText(
                "The cost of a holding and its unrealised gain are in the currency the instrument is quoted in. The cost of a purchase holds its brokerage."));
            foreach (var quote in quoteCurrencies)
            {
                blocks.Add(new StatementText(sources.Custodians.TryGetValue(quote, out var custodian)
                    ? $"Securities quoted in {quote} are held at {custodian}."
                    : $"The custodian of securities quoted in {quote} is not recorded."));
            }

            foreach (var account in sources.Accounts.Where(account => account.ClosedOn is not null && account.ClosingDay < snapshot.To))
            {
                blocks.Add(new StatementText($"{account.Name}: closed on {Day(account.ClosedOn!.Value)}. Its entries are in sections 4 and 5."));
            }

            return blocks;
        }

        private int PlacesOf(string currency) => sources.DecimalPlaces.TryGetValue(currency, out var places) ? places : 2;

        /// <summary>R14: an amount in the reporting currency, grouped, with its decimal places and no code.</summary>
        private string Amount(decimal? value) => value is { } amount ? ReportChart.AmountText(amount, PlacesOf(Currency)) : NotAvailable;

        /// <summary>R14: an amount in the reporting currency without a code, any other with its code.</summary>
        private string Amount(decimal? value, string currency) =>
            value is not { } amount ? NotAvailable
            : currency == Currency ? ReportChart.AmountText(amount, PlacesOf(currency))
            : Coded(amount, currency);

        /// <summary>An amount with its currency's decimal places and its code, whatever the currency.</summary>
        private string Coded(decimal amount, string currency) => $"{ReportChart.AmountText(amount, PlacesOf(currency))} {currency}";
    }

    /// <summary>§4.4: the label of the status of a stored line.</summary>
    private static string StatusLabel(ValuationLineStatus status) => status switch
    {
        ValuationLineStatus.NoPrice => "No price",
        ValuationLineStatus.StalePrice => "The price was too old",
        ValuationLineStatus.NoRate => "No exchange rate",
        ValuationLineStatus.StaleRate => "The exchange rate was too old",
        ValuationLineStatus.PriceBeforeCorporateAction => "The price is from before a share change",
        ValuationLineStatus.NegativeQuantity => "The quantity is below 0",
        _ => ""
    };

    /// <summary>R14: a return with four decimals and " %".</summary>
    private static string Percent(decimal percent) => percent.ToString("F4", CultureInfo.InvariantCulture) + " %";

    /// <summary>R14: a quantity, a price or a rate with up to 8 decimal places and no trailing zeros.</summary>
    private static string Plain(decimal value) =>
        decimal.Round(value, 8, MidpointRounding.AwayFromZero).ToString("#,0.########", CultureInfo.InvariantCulture);

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Instant(DateTimeOffset instant) =>
        instant.ToUniversalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC";
}
