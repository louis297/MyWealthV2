using System.Globalization;
using MyWealthV2.Application.Performance;
using MyWealthV2.Application.Reports.Charts;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Domain.Enums;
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
            report.FirmBlock(), Title, report.Header(), report.Sections(), report.Status, sources.CustomerName, snapshot.From, snapshot.To,
            report.CheckFailure());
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

        /// <summary>
        /// R11: the three checks, each only when every figure it needs is given. The six lines of section 1 add up to the
        /// value at the end; the opening balance and the cash legs of each account reach its closing balance; the opening
        /// quantity and the security legs of each Instrument reach its closing quantity. Null when all three hold.
        /// </summary>
        public string? CheckFailure()
        {
            var failures = new List<string>();
            var amounts = result.Amounts;
            if (result.StartValue is { } start && result.EndValue is { } end && amounts.MoneyIn is { } moneyIn && amounts.MoneyOut is { } moneyOut
                && amounts.GainBeforeAdvisoryFees is { } gain && amounts.AdvisoryFees is { } advisoryFees
                && start + moneyIn - moneyOut + gain - advisoryFees != end)
            {
                failures.Add("the value of the period");
            }

            foreach (var account in sources.Accounts)
            {
                var opening = account.OpeningDay is null ? NothingHeld : account.Opening;
                if (opening is null || account.Closing is not { } closing)
                {
                    continue;
                }

                if (opening.Cash + CashLegs(account.Id).Sum(row => row.Leg.Amount) != closing.Cash)
                {
                    failures.Add($"the cash of {account.Name}");
                }

                var legs = SecurityLegs().Where(row => row.Account.Id == account.Id).Select(row => row.Leg).ToList();
                var instruments = opening.Lines.Select(line => (line.InstrumentId, line.Symbol))
                    .Concat(closing.Lines.Select(line => (line.InstrumentId, line.Symbol)))
                    .Concat(legs.Select(leg => (leg.InstrumentId, leg.Symbol)))
                    .DistinctBy(instrument => instrument.InstrumentId);
                foreach (var (instrumentId, symbol) in instruments)
                {
                    var before = opening.Lines.Where(line => line.InstrumentId == instrumentId).Sum(line => line.LedgerQuantity);
                    var after = closing.Lines.Where(line => line.InstrumentId == instrumentId).Sum(line => line.LedgerQuantity);
                    if (before + legs.Where(leg => leg.InstrumentId == instrumentId).Sum(leg => leg.Quantity) != after)
                    {
                        failures.Add($"the quantity of {symbol} on {account.Name}");
                    }
                }
            }

            return failures.Count == 0 ? null : $"The figures of this statement do not add up: {string.Join("; ", failures)}.";
        }

        /// <summary>R12: an account with no opening day starts from nothing.</summary>
        private static readonly StatementValuation NothingHeld = new(DateOnly.MinValue, 0m, 0m, 0m, []);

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
            new("4. Cash entries", CashEntries()),
            new("5. Security entries", SecurityEntries()),
            new("6. Income and tax", Income()),
            new("7. Fees", Fees())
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
                texts.Add("Tax withheld for you from interest and dividends (RWT and NRWT), and units cancelled for the tax of a managed fund, are part of Paid out: they were taken for Inland Revenue.");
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

        /// <summary>The Transactions of the period in the order of their <c>bookedAt</c>, then as the sources give them.</summary>
        private IEnumerable<TransactionDto> Transactions => sources.Transactions.OrderBy(transaction => transaction.BookedAt);

        /// <summary>R18: one line per cash leg on the account, between an opening and a closing balance.</summary>
        private List<StatementBlock> CashEntries()
        {
            var blocks = new List<StatementBlock>();
            foreach (var account in sources.Accounts)
            {
                blocks.Add(new StatementText($"{account.Name} ({account.Currency})", Heading: true));
                var rows = new List<IReadOnlyList<string>>
                {
                    account.OpeningDay is { } openingDay
                        ? new[] { "", "", $"Opening balance ({Day(openingDay)})", "", Balance(account.Opening?.Cash, account.Currency) }
                        : new[] { "", "", "Opening balance", $"Opened {Day(account.FirstDay)}", Balance(0m, account.Currency) }
                };
                var legs = CashLegs(account.Id).ToList();
                foreach (var (transaction, leg) in legs)
                {
                    var (label, text) = Describe(transaction, Leg.Of(leg));
                    rows.Add([Day(DayOf(transaction)), Reference(transaction.Id), label, text, Balance(leg.Amount, account.Currency)]);
                }

                if (legs.Count == 0)
                {
                    rows.Add(["", "", "No entries in this period.", "", ""]);
                }

                rows.Add(["", "", $"Closing balance ({Day(account.ClosingDay)})", "", Balance(account.Closing?.Cash, account.Currency)]);
                blocks.Add(new StatementTable(["Date", "Ref", "Entry", "What", $"Amount ({account.Currency})"], rows));
            }

            return blocks;
        }

        /// <summary>R19: one line per security leg on an account of the statement, with the quantity held after it.</summary>
        private List<StatementBlock> SecurityEntries()
        {
            var held = new Dictionary<(Guid Account, Guid Instrument), decimal?>();
            var rows = new List<IReadOnlyList<string>>();
            foreach (var (transaction, leg, account) in SecurityLegs())
            {
                var key = (account.Id, leg.InstrumentId);
                if (!held.TryGetValue(key, out var before))
                {
                    before = OpeningQuantity(account, leg.InstrumentId);
                }

                var after = before + leg.Quantity;
                held[key] = after;
                var (label, text) = Describe(transaction, Leg.Of(leg));
                rows.Add(
                [
                    Day(DayOf(transaction)), Reference(transaction.Id), account.Name, label, $"{leg.Symbol} {leg.InstrumentName}",
                    Plain(leg.Quantity), after is { } quantity ? Plain(quantity) : NotAvailable, text
                ]);
            }

            return rows.Count == 0
                ? [new StatementText("No securities came in or went out in this period.")]
                : [new StatementTable(["Date", "Ref", "Account", "Entry", "Instrument", "Quantity", "Held after", "What"], rows)];
        }

        /// <summary>R20: a row per interest payment and dividend, and per Reversal of one, then three sums of the read.</summary>
        private List<StatementBlock> Income()
        {
            var rows = new List<IReadOnlyList<string>>();
            foreach (var transaction in Transactions)
            {
                var original = Original(transaction);
                var income = original ?? transaction;
                if (income.Type is not ("Interest" or "Dividend"))
                {
                    continue;
                }

                foreach (var account in sources.Accounts)
                {
                    var legs = transaction.Cash.Where(leg => leg.AccountId == account.Id).ToList();
                    if (legs.FirstOrDefault(leg => leg.Role == "Principal") is not { } principal)
                    {
                        continue;
                    }

                    var what = income.Type == "Interest"
                        ? "Interest" + (income.Interest is { } interest ? $" for {interest.PeriodFrom} to {interest.PeriodTo} ({interest.Days} days)" : "")
                        : "Dividend" + (income.Dividend is { } dividend
                            ? $" {dividend.Instrument.Symbol}: {Plain(dividend.Quantity)}"
                              + (dividend.AmountPerShare is { } perShare ? $" at {Plain(perShare)} {dividend.Currency} per share" : "")
                            : "");
                    if (original is not null)
                    {
                        what = $"Reversal of {Reference(original.Id)}, {Day(DayOf(original))}: {what}";
                    }

                    var taxes = legs.Where(leg => leg.Role == "Tax" && leg.Tax is not null)
                        .Select(leg => $"{TaxLabel(leg.Tax!.Kind)} {Plain(leg.Tax.RatePercent)} %: {Amount(-leg.Amount, account.Currency)}");
                    var reinvestment = legs.FirstOrDefault(leg => leg.Role == "Reinvestment");
                    var credit = transaction.Dividend is { ImputationCredit: > 0m } withCredit ? Amount(withCredit.ImputationCredit, account.Currency) : "";
                    var reinvested = reinvestment is not null && transaction.Dividend is { ReinvestedQuantity: { } quantity } shares
                        ? $"{Amount(-reinvestment.Amount, account.Currency)} for {Plain(quantity)} {shares.Instrument.Symbol}"
                        : "";
                    rows.Add([Day(DayOf(transaction)), account.Name, what, Amount(principal.Amount, account.Currency), string.Join("; ", taxes), credit, reinvested]);
                }
            }

            var blocks = new List<StatementBlock>();
            if (rows.Count == 0)
            {
                blocks.Add(new StatementText("No income was paid in this period."));
            }
            else
            {
                var amounts = result.Amounts;
                blocks.Add(new StatementTable(["Date", "Account", "What", "Income before tax", "Tax", "Imputation credit", "Reinvested"], rows));
                blocks.Add(new StatementTable(["", "Amount"],
                [
                    ["Income received, before tax", Amount(amounts.Income)],
                    ["Tax withheld for you (RWT, NRWT and the tax of a managed fund)", Amount(amounts.WithholdingTax)],
                    ["Tax kept by other countries", Amount(amounts.ForeignTax)]
                ]));
            }

            blocks.Add(new StatementText("This is not a tax statement. The Tax Year Income Summary has the income of a tax year."));
            return blocks;
        }

        /// <summary>R21: a row per fee leg, and per Reversal of one, then the three sums of the read.</summary>
        private List<StatementBlock> Fees()
        {
            var rows = new List<IReadOnlyList<string>>();
            foreach (var transaction in Transactions)
            {
                var original = Original(transaction);
                foreach (var account in sources.Accounts)
                {
                    foreach (var leg in transaction.Cash.Where(leg => leg.AccountId == account.Id && leg.Role == "Fee" && leg.Fee is not null))
                    {
                        var fee = leg.Fee!;
                        var charged = ChargedOn(original ?? transaction, fee.Kind, account.Id);
                        if (original is not null)
                        {
                            charged = $"Reversal of {Reference(original.Id)}, {Day(DayOf(original))}: {charged}";
                        }

                        rows.Add(
                        [
                            Day(DayOf(transaction)), account.Name, fee.Kind == "Advisory" ? "Advisory fee" : "Brokerage", charged,
                            Coded(fee.BasisAmount, fee.Currency), Amount(-leg.Amount, account.Currency)
                        ]);
                    }
                }
            }

            var blocks = new List<StatementBlock>();
            if (rows.Count == 0)
            {
                blocks.Add(new StatementText("No fee was charged in this period."));
            }
            else
            {
                var amounts = result.Amounts;
                blocks.Add(new StatementTable(["Date", "Account", "Fee", "Charged on", "Worked out on", "Amount"], rows));
                blocks.Add(new StatementTable(["", "Amount"],
                [
                    ["Advisory fees", Amount(amounts.AdvisoryFees)],
                    ["Brokerage", Amount(amounts.TradeFees)],
                    ["Total fees", Amount(amounts.Fees)]
                ]));
            }

            blocks.Add(new StatementText(
                "A fee in another currency is counted in the totals at the exchange rate of its day. An advisory fee is charged for a calendar month after it has ended."));
            return blocks;
        }

        /// <summary>R21: what a fee was charged on: the trade for brokerage, the days of the charge for an advisory fee.</summary>
        private static string ChargedOn(TransactionDto transaction, string kind, Guid accountId)
        {
            if (kind == "Advisory")
            {
                return transaction.AdvisoryFee is { } charge ? $"{charge.PeriodFrom} to {charge.PeriodTo} ({charge.Days} days)" : "";
            }

            var security = transaction.Security.FirstOrDefault(row => row.AccountId == accountId) ?? transaction.Security.FirstOrDefault();
            return security is null ? transaction.Type : $"{transaction.Type} {Plain(Math.Abs(security.Quantity))} {security.Symbol}";
        }

        /// <summary>The Transaction a Reversal of the period reverses, when the sources have it.</summary>
        private TransactionDto? Original(TransactionDto transaction) =>
            transaction.Type == "Reversal" && transaction.OriginalTransactionId is { } id && sources.Originals.TryGetValue(id, out var original)
                ? original
                : null;

        /// <summary>R19: the quantity of the Instrument on the opening day, 0 with no opening day, none when the stored
        /// valuation of the opening day is missing.</summary>
        private static decimal? OpeningQuantity(StatementAccount account, Guid instrumentId) =>
            account.OpeningDay is null ? 0m
            : account.Opening is not { } opening ? null
            : opening.Lines.Where(line => line.InstrumentId == instrumentId).Sum(line => line.LedgerQuantity);

        private IEnumerable<(TransactionDto Transaction, TransactionCashDto Leg)> CashLegs(Guid accountId) =>
            Transactions.SelectMany(transaction => transaction.Cash
                .Where(leg => leg.AccountId == accountId)
                .OrderBy(leg => RoleOrder(leg.Role))
                .Select(leg => (transaction, leg)));

        private IEnumerable<(TransactionDto Transaction, TransactionSecurityDto Leg, StatementAccount Account)> SecurityLegs() =>
            Transactions.SelectMany(transaction => sources.Accounts.SelectMany(account => transaction.Security
                .Where(leg => leg.AccountId == account.Id)
                .Select(leg => (transaction, leg, account))));

        /// <summary>R22, R24: the label and the text of a leg, by the table "Entries".</summary>
        private (string Label, string Text) Describe(TransactionDto transaction, Leg leg)
        {
            if (transaction.Type == "Reversal")
            {
                return ("Reversal", ReversalText(transaction, leg));
            }

            if (leg.Role == "Fee" && leg.Fee is { } fee)
            {
                return fee.Kind == "Advisory"
                    ? ("Advisory fee", $"Charged by {Firm}"
                                       + (transaction.AdvisoryFee is { } charge
                                           ? $" for {charge.PeriodFrom} to {charge.PeriodTo} ({charge.Days} days)"
                                           : "")
                                       + $", worked out on an average value of {Coded(fee.BasisAmount, fee.Currency)}")
                    : ("Brokerage", $"Charged by {Firm}, worked out on {Coded(fee.BasisAmount, fee.Currency)}");
            }

            if (leg.Role == "Tax" && leg.Tax is { } tax)
            {
                var basis = $"{Plain(tax.RatePercent)} % on {Coded(tax.BasisAmount, tax.Currency)}";
                return tax.Kind switch
                {
                    "Rwt" => ("RWT", $"Withheld for Inland Revenue: {basis}"),
                    "Nrwt" => ("NRWT", $"Withheld for Inland Revenue: {basis}"),
                    _ => ("Foreign tax", $"Withheld by the paying country: {basis}")
                };
            }

            if (transaction.Type == "Dividend" && (leg.Role is "Reinvestment" or "Security") && transaction.Dividend is { } reinvested)
            {
                return ("Dividend reinvested", Join(" at ",
                    reinvested.ReinvestedQuantity is { } quantity ? $"{Plain(quantity)} {reinvested.Instrument.Symbol}" : reinvested.Instrument.Symbol,
                    reinvested.ReinvestmentPrice is { } price ? Plain(price) : null));
            }

            switch (transaction.Type)
            {
                case "Buy" or "Sell":
                    return (transaction.Type, TradeText(transaction, leg));
                case "TransferIn" when transaction.BankReceipt is { } receipt:
                    return ("Deposit", Join(", ",
                        receipt.PayerName is { } payer ? $"From {payer}" : null,
                        receipt.PayerAccount is { } payerAccount ? $"account {payerAccount}" : null,
                        receipt.Reference is { } reference ? $"reference \"{reference}\"" : null,
                        $"value date {receipt.ValueDate}"));
                case "TransferOut" when transaction.Payment is { } payment:
                    return ("Payment", Join(", ",
                        payment.PayeeName is { } payee ? $"To {payee}" : null,
                        payment.PayeeAccount is { } payeeAccount ? $"account {payeeAccount}" : null,
                        payment.Reference is { } sent ? $"reference \"{sent}\"" : null,
                        $"value date {payment.ValueDate}"));
                case "Interest" when leg.Role == "Principal":
                    return ("Interest", $"Paid by {Firm}"
                                        + (transaction.Interest is { } interest
                                            ? $" for {interest.PeriodFrom} to {interest.PeriodTo} ({interest.Days} days)"
                                            : ""));
                case "Dividend" when leg.Role == "Principal" && transaction.Dividend is { } dividend:
                    return ("Dividend", $"{dividend.Instrument.Symbol}: {Plain(dividend.Quantity)}"
                                        + (dividend.AmountPerShare is { } perShare ? $" at {Plain(perShare)} {dividend.Currency} per share" : "")
                                        + (dividend.PaymentDate is { } paid ? $", paid {paid}" : ""));
                case "InternalTransfer" when OtherCashLeg(transaction, leg) is { } other:
                    return ("Transfer", leg.Amount < 0m ? $"To {other.AccountName}" : $"From {other.AccountName}");
                case "FxConversion" when OtherCashLeg(transaction, leg) is { } other && transaction.Fx is { } fx:
                    return ("Currency exchange",
                        $"{(leg.Amount < 0m ? "To" : "From")} {other.AccountName}: {Coded(Math.Abs(other.Amount), other.Currency)} at {Plain(fx.Rate)} {fx.QuoteCurrency} per {fx.BaseCurrency}");
                case "Split" or "Bonus" or "Scrip" when transaction.CorporateAction is { } action:
                    return (transaction.Type switch { "Bonus" => "Bonus issue", "Scrip" => "Scrip issue", _ => "Split" },
                        $"{action.RatioNew} for {action.RatioHeld}, ex-date {action.ExDate}");
                case "StockIn" or "StockOut" when transaction.InKindTransfer is { } transfer:
                    return (transaction.Type == "StockIn" ? "Transfer in" : "Transfer out",
                        $"{(transaction.Type == "StockIn" ? "From" : "To")} {transfer.CounterpartyName}, account {transfer.CounterpartyAccount}, settled {transfer.SettlementDate}, custodian reference {transfer.CustodianReference}");
                case "UnitIssue" when transaction is { PricingErrorCompensation: { } compensation, UnitDealing: { } issued }:
                    return ("Units issued for a pricing error",
                        $"{Plain(issued.Units)} units of {compensation.ManagedFundName} ({transaction.Security.FirstOrDefault()?.Symbol}), at no cost");
                case "UnitCompensation" when transaction.PricingErrorCompensation is { } owed:
                    return ("Compensation for a pricing error", owed.ManagedFundName);
                case "UnitIssue" or "UnitCancellation" when transaction is { FundTax: { } line, UnitDealing: { } moved }:
                    return (transaction.Type == "UnitIssue" ? "Units issued for a tax credit" : "Units cancelled for tax",
                        $"{Plain(moved.Units)} units of {line.ManagedFundName} ({transaction.Security.FirstOrDefault()?.Symbol}) at {Plain(moved.UnitPrice)}, quarter to {Day(line.To)}");
                case "UnitIssue" or "UnitCancellation" when transaction.UnitDealing is { } deal:
                    var symbol = transaction.Security.FirstOrDefault()?.Symbol;
                    return (transaction.Type == "UnitIssue" ? "Units issued" : "Units redeemed",
                        $"{Plain(deal.Units)} units of {deal.ManagedFundName} ({symbol}) at {Plain(deal.UnitPrice)}, pricing day {deal.PricingDay}");
                case "Opening" or "OpeningHoldings" when transaction.Migration is { } migration:
                    return ("Opening balance", $"From {migration.PreviousProvider}, as at {migration.AsOfDate}");
                case "CloseOut" when leg.Role == "Principal":
                    return ("Account closure", "Remainder written off when the account was closed");
                case "Adjustment":
                    var reason = transaction.Adjustment is { } adjustment && Enum.TryParse<AdjustmentReason>(adjustment.Reason, out var parsed)
                        ? AdjustmentReasonLabels.For(parsed)
                        : transaction.Adjustment?.Reason;
                    return ("Adjustment", Join(": ", reason, transaction.Memo));
                default:
                    return (transaction.Type, transaction.Memo ?? "");
            }
        }

        /// <summary>R22: a Buy or a Sell, with its execution detail when it has one.</summary>
        private static string TradeText(TransactionDto transaction, Leg leg)
        {
            var security = transaction.Security.FirstOrDefault(row => row.AccountId == leg.AccountId) ?? transaction.Security.FirstOrDefault();
            var what = security is null ? "" : $"{Plain(Math.Abs(security.Quantity))} {security.Symbol}";
            if (transaction.Execution is not { } execution)
            {
                return Join(" ", what, transaction.Memo);
            }

            return Join(", ",
                $"{what} at {Plain(execution.Price)}",
                $"trade date {execution.TradeDate}",
                $"settlement date {execution.SettlementDate}",
                execution.BrokerReference is { } broker ? $"broker reference {broker}" : null);
        }

        /// <summary>R24: a Reversal names the reference and the date of its original, and the text of the leg it reverses.</summary>
        private string ReversalText(TransactionDto reversal, Leg leg)
        {
            if (reversal.OriginalTransactionId is not { } originalId)
            {
                return reversal.Memo ?? "";
            }

            if (!sources.Originals.TryGetValue(originalId, out var original))
            {
                return $"Of {Reference(originalId)}";
            }

            var originalLeg = leg.Role == "Security"
                ? original.Security.Where(row => row.AccountId == leg.AccountId && row.InstrumentId == leg.InstrumentId).Select(Leg.Of).FirstOrDefault()
                : original.Cash.Where(row => row.AccountId == leg.AccountId && row.Role == leg.Role).Select(Leg.Of).FirstOrDefault();
            var text = originalLeg is null ? "" : $": {Describe(original, originalLeg).Text}";
            return $"Of {Reference(original.Id)}, {Day(DayOf(original))}{text}";
        }

        private static TransactionCashDto? OtherCashLeg(TransactionDto transaction, Leg leg) =>
            transaction.Cash.FirstOrDefault(row => row.Role == "Principal" && row.AccountId != leg.AccountId);

        /// <summary>An amount in the account's currency, as the balance column prints it: no code.</summary>
        private string Balance(decimal? value, string currency) =>
            value is { } amount ? ReportChart.AmountText(amount, PlacesOf(currency)) : NotAvailable;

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

    /// <summary>A cash or a security leg, as the table "Entries" reads it. A security leg has the role "Security".</summary>
    private sealed record Leg(
        string Role,
        Guid AccountId,
        decimal Amount,
        Guid? InstrumentId,
        TransactionFeeDto? Fee,
        TransactionTaxDto? Tax)
    {
        public static Leg Of(TransactionCashDto leg) => new(leg.Role, leg.AccountId, leg.Amount, null, leg.Fee, leg.Tax);

        public static Leg Of(TransactionSecurityDto leg) => new("Security", leg.AccountId, leg.Quantity, leg.InstrumentId, null, null);
    }

    private static string TaxLabel(string kind) => kind switch
    {
        "Rwt" => "RWT",
        "Nrwt" => "NRWT",
        _ => "Foreign tax"
    };

    /// <summary>R18: the order of the legs of one Transaction.</summary>
    private static int RoleOrder(string role) => role switch
    {
        "Principal" => 0,
        "Reinvestment" => 1,
        "Fee" => 2,
        "Tax" => 3,
        _ => 4
    };

    /// <summary>R23: the first 8 characters of the PublicId of a Transaction.</summary>
    private static string Reference(Guid transactionId) => transactionId.ToString("D")[..8];

    /// <summary>R7: the UTC date of a Transaction's <c>bookedAt</c>.</summary>
    private static DateOnly DayOf(TransactionDto transaction) => DateOnly.FromDateTime(transaction.BookedAt.UtcDateTime);

    /// <summary>R22: the parts of a text that are given, joined; a part that is null is left out with its words.</summary>
    private static string Join(string separator, params string?[] parts) =>
        string.Join(separator, parts.Where(part => !string.IsNullOrEmpty(part)));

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
