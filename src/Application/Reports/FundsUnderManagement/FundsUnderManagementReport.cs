using System.Globalization;
using MyWealthV2.Application.NetWorth;
using MyWealthV2.Application.Reports.Charts;
using MyWealthV2.Application.Reports.CustomerPerformance;
using MyWealthV2.Application.Valuations;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Reports.FundsUnderManagement;

/// <summary>
/// The content of the Funds Under Management Report from one movement read (docs/features/funds-under-management-report.md
/// R29, R31–R41). No I/O. The one place the words of the report are chosen. Every figure is a field of the read: the
/// report adds nothing up, converts nothing and counts nothing.
/// </summary>
public static class FundsUnderManagementReport
{
    public const string Title = "Funds Under Management Report";

    public const string NotAvailable = "not available";

    // R35: the chart has the measures of chart 1 of the Performance Report.
    public const double PageContentWidth = CustomerPerformanceReport.PageContentWidth;
    public const double ChartHeight = CustomerPerformanceReport.ValueChartHeight;

    public static FundsUnderManagementContent Build(
        FundsUnderManagementMovementRead movement,
        FundsUnderManagementNames names,
        FundsUnderManagementBinding snapshot,
        DateTimeOffset generatedAt,
        DateTimeOffset readAt)
    {
        ArgumentNullException.ThrowIfNull(movement);
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(snapshot);
        var report = new Report(movement, names, generatedAt, readAt);
        return new FundsUnderManagementContent(
            Title, report.Header(), report.Sections(), report.Status, names.TenantName, movement.From, movement.To, report.CheckFailure());
    }

    private sealed class Report(
        FundsUnderManagementMovementRead movement,
        FundsUnderManagementNames names,
        DateTimeOffset generatedAt,
        DateTimeOffset readAt)
    {
        private string Currency => movement.ReportingCurrency;

        private MovementAmounts Amounts => movement.Amounts;

        private bool EndsComplete => movement.Start.Day.Complete && movement.End.Day.Complete;

        private bool AnAmountIsMissing =>
            new[]
            {
                Amounts.MoneyIn, Amounts.MoneyOut, Amounts.NetFlow, Amounts.WithholdingTax, Amounts.AdvisoryFees, Amounts.TradeFees, Amounts.Fees,
                Amounts.Income, Amounts.ForeignTax, Amounts.Gain, Amounts.GainBeforeAdvisoryFees
            }.Any(amount => amount is null);

        /// <summary>R31: Incomplete when an end is not complete or an amount of the firm is not given.</summary>
        public FundsUnderManagementReportStatus Status =>
            EndsComplete && !AnAmountIsMissing ? FundsUnderManagementReportStatus.Complete : FundsUnderManagementReportStatus.Incomplete;

        /// <summary>R32.</summary>
        public List<string> Header() =>
        [
            $"Tenant: {names.TenantName}",
            $"Period: {Day(movement.From)} to {Day(movement.To)} ({Count(movement.DayCount, "day")})",
            $"Generated: {Instant(generatedAt)}. Figures read at: {Instant(readAt)}",
            $"All amounts are in {Currency}, the reporting currency of {names.TenantName}, unless a currency code is written beside them. A day is a UTC date.",
            "Funds under management are the accounts held on the platform. Accounts held elsewhere are in no figure.",
            Status == FundsUnderManagementReportStatus.Complete ? "Status: Complete" : "Status: Incomplete. See section 6."
        ];

        public List<PerformanceSection> Sections() =>
        [
            new("1. Movement", Movement()),
            new("2. By currency", ByCurrency()),
            new("3. By adviser", ByAdviser()),
            new("4. Largest payments in and out", LargestPayments()),
            new("5. Exchange rates at the start and at the end", Rates()),
            new("6. What to know about these figures", WhatToKnow()),
            new("7. Each day", EachDay())
        ];

        /// <summary>
        /// R29: the six lines of section 1 add up to the end, and the row of each currency to its end, each checked only
        /// when every figure it needs is given. The failure names what does not add up.
        /// </summary>
        public string? CheckFailure()
        {
            var failed = new List<string>();
            var (start, end) = (movement.Start.Day.Total, movement.End.Day.Total);
            if (start + Amounts.MoneyIn - Amounts.MoneyOut + Amounts.GainBeforeAdvisoryFees - Amounts.AdvisoryFees is { } expected && expected != end)
            {
                failed.Add("the movement");
            }

            foreach (var row in movement.Currencies)
            {
                if (row.StartTotal + row.MoneyIn - row.MoneyOut + row.Internal + row.GainBeforeAdvisoryFees - row.AdvisoryFees is { } rowEnd
                    && rowEnd != row.EndTotal)
                {
                    failed.Add($"the row of {row.Currency}");
                }
            }

            return failed.Count == 0 ? null : $"The figures of this report do not add up: {string.Join("; ", failed)}.";
        }

        /// <summary>R33 a, R34, R35.</summary>
        private List<PerformanceBlock> Movement()
        {
            var (start, end) = (movement.Start, movement.End);
            var blocks = new List<PerformanceBlock>
            {
                new PerformanceTable(
                    ["", "Amount"],
                    [
                        [$"Funds under management at the start ({Day(start.Day.Date)})", Total(start.Day.Total, start.Day.Complete)],
                        ["Paid in", Amount(Amounts.MoneyIn)],
                        ["Paid out", Minus(Amounts.MoneyOut)],
                        ["Investment result before advisory fees", Amount(Amounts.GainBeforeAdvisoryFees)],
                        ["Advisory fees", Minus(Amounts.AdvisoryFees)],
                        [$"Funds under management at the end ({Day(end.Day.Date)})", Total(end.Day.Total, end.Day.Complete)]
                    ]),
                new PerformanceText($"Net paid in: {Amount(Amounts.NetFlow)}")
            };
            if (Amounts.WithholdingTax != 0m)
            {
                blocks.Add(new PerformanceText($"Paid out holds {Amount(Amounts.WithholdingTax)} of tax withheld and paid for customers."));
            }

            blocks.Add(new PerformanceText(
                $"In the investment result: income {Amount(Amounts.Income)}, brokerage {Amount(Amounts.TradeFees)}, foreign tax {Amount(Amounts.ForeignTax)}."));
            blocks.Add(new PerformanceText(
                "The investment result is what changed the value and was not paid in, paid out or taken as an advisory fee: prices, income, brokerage, foreign tax and exchange rates."));
            blocks.Add(new PerformanceText("Customers and accounts", Heading: true));
            blocks.Add(new PerformanceTable(
                ["", "At the start", "At the end"],
                [
                    ["Customers", Whole(start.Customers), Whole(end.Customers)],
                    ["Accounts", Whole(start.Day.Accounts), Whole(end.Day.Accounts)]
                ]));

            if (movement.Days.All(day => day.Day.Accounts == 0))
            {
                blocks.Add(new PerformanceText("No funds under management in this period."));
            }
            else
            {
                blocks.Add(new PerformanceCharts([Chart()]));
            }

            return blocks;
        }

        /// <summary>R35: the total of each day, and the contributed value in steps on the days it is given.</summary>
        private PerformanceLineChart Chart()
        {
            var series = movement.Days.Select(day => new ChartDay(day.Day.Date, day.Day.Total, !day.Day.Complete)).ToList();
            var reference = movement.Days
                .TakeWhile(day => day.Contributed is not null)
                .Select(day => new ChartDay(day.Day.Date, day.Contributed!.Value))
                .ToList();
            return new PerformanceLineChart("Funds under management", new LineChart(
                PageContentWidth,
                ChartHeight,
                series,
                ChartValueKind.Money,
                PlacesOf(Currency),
                "Funds under management",
                reference.Count > 0 ? reference : null,
                reference.Count > 0 ? "Start value plus net money in" : null,
                "Incomplete day"));
        }

        /// <summary>R36: a row per currency, each amount in its own currency, and the rate and the value at the end.</summary>
        private List<PerformanceBlock> ByCurrency()
        {
            var withRates = movement.Currencies.Any(row => row.Currency != Currency)
                            || movement.End.Day.Fold.Lines.Any(line => line.Currency != Currency);
            var columns = new List<string>
            {
                "Currency", "At the start", "Paid in", "Paid out", "Exchanged", "Result before advisory fees", "Advisory fees", "At the end"
            };
            if (withRates)
            {
                columns.AddRange(["Rate at the end", $"At the end in {Currency}"]);
            }

            var rows = new List<IReadOnlyList<string>>();
            foreach (var row in movement.Currencies)
            {
                var places = PlacesOf(row.Currency);
                var cells = new List<string>
                {
                    row.Currency,
                    In(row.StartTotal, places),
                    In(row.MoneyIn, places),
                    In(row.MoneyOut, places),
                    (row.Internal > 0m ? "+" : "") + In(row.Internal, places),
                    In(row.GainBeforeAdvisoryFees, places),
                    In(row.AdvisoryFees, places),
                    In(row.EndTotal, places)
                };
                if (withRates)
                {
                    var line = movement.End.Day.Fold.Lines.FirstOrDefault(line => line.Currency == row.Currency);
                    cells.Add(row.Currency == Currency || line?.Fx is not { } fx ? "" : $"{Plain(fx.Rate)} ({Day(fx.AsOfDate)})");
                    cells.Add(line is null ? Amount(0m) : Converted(line));
                }

                rows.Add(cells);
            }

            var blocks = new List<PerformanceBlock> { new PerformanceTable(columns, rows) };
            if (withRates)
            {
                blocks.Add(new PerformanceText(
                    "Each row is in its own currency and adds up on its own. Exchanged is money customers exchanged from or into the currency inside the firm."));
            }

            return blocks;
        }

        /// <summary>R33 b, R37: a row per Adviser and the row of the firm, which prints the fields of the total.</summary>
        private List<PerformanceBlock> ByAdviser()
        {
            if (movement.ByAdviser.Count == 0)
            {
                return [new PerformanceText("No adviser has a customer with an account held on the platform in this period.")];
            }

            var rows = movement.ByAdviser
                .Select(entry => (IReadOnlyList<string>)
                [
                    entry.Name,
                    $"{Whole(entry.Start.Customers)} → {Whole(entry.End.Customers)}",
                    $"{Whole(entry.Start.Accounts)} → {Whole(entry.End.Accounts)}",
                    Total(entry.Start.Total, entry.Start.Complete),
                    Amount(entry.Amounts.MoneyIn),
                    Amount(entry.Amounts.MoneyOut),
                    Amount(entry.Amounts.GainBeforeAdvisoryFees),
                    Amount(entry.Amounts.AdvisoryFees),
                    Total(entry.End.Total, entry.End.Complete)
                ])
                .ToList();
            var (start, end) = (movement.Start, movement.End);
            rows.Add(
            [
                "The firm",
                $"{Whole(start.Customers)} → {Whole(end.Customers)}",
                $"{Whole(start.Day.Accounts)} → {Whole(end.Day.Accounts)}",
                Total(start.Day.Total, start.Day.Complete),
                Amount(Amounts.MoneyIn),
                Amount(Amounts.MoneyOut),
                Amount(Amounts.GainBeforeAdvisoryFees),
                Amount(Amounts.AdvisoryFees),
                Total(end.Day.Total, end.Day.Complete)
            ]);

            return
            [
                new PerformanceTable(
                    ["Adviser", "Customers", "Accounts", "At the start", "Paid in", "Paid out", "Result before advisory fees", "Advisory fees", "At the end"],
                    rows),
                new PerformanceText(
                    $"A customer counts under the adviser they are assigned to on {Day(LedgerDay.Of(readAt))}, for the whole period. The platform keeps no history of assignments."),
                new PerformanceText("A row can differ from the line of the firm by a rounding of an exchange rate.")
            ];
        }

        /// <summary>R38: the two tables of the largest payments, each with its Customer, Adviser and account.</summary>
        private List<PerformanceBlock> LargestPayments()
        {
            var advisers = movement.ByAdviser.ToDictionary(entry => entry.AdviserId, entry => entry.Name);
            string[] columns = ["Date", "Customer", "Adviser", "Account", "What", "Amount", "Value"];
            var blocks = new List<PerformanceBlock>();
            foreach (var (title, flows) in new[] { ("Paid in", movement.LargestFlows.In), ("Paid out", movement.LargestFlows.Out) })
            {
                blocks.Add(new PerformanceText(title, Heading: true));
                if (flows.Count == 0)
                {
                    blocks.Add(new PerformanceText("None in this period."));
                    continue;
                }

                blocks.Add(new PerformanceTable(columns, flows
                    .Select(flow => (IReadOnlyList<string>)
                    [
                        Day(flow.Date),
                        flow.CustomerName,
                        flow.AdviserId is { } adviserId && advisers.TryGetValue(adviserId, out var name) ? name : "",
                        flow.AccountName,
                        What(flow),
                        flow.Currency == Currency ? Amount(flow.Amount) : AmountIn(flow.Amount, flow.Currency),
                        Amount(flow.Value)
                    ])
                    .ToList()));
            }

            var notValued = movement.LargestFlows.NotValued;
            if (notValued > 0)
            {
                blocks.Add(new PerformanceText(notValued == 1
                    ? "1 payment of this period has no value and is not listed."
                    : $"{Whole(notValued)} payments of this period have no value and are not listed."));
            }

            blocks.Add(new PerformanceText("The ten largest of each. Tax withheld and advisory fees are not listed."));
            return blocks;
        }

        /// <summary>R38: what a payment is, by its Transaction's own type, and for a security flow its quantity and symbol.</summary>
        private string What(MovementFlow flow)
        {
            var label = flow.Type switch
            {
                TransactionType.TransferIn => "Deposit",
                TransactionType.TransferOut => "Payment",
                TransactionType.StockIn => "Securities in",
                TransactionType.StockOut => "Securities out",
                TransactionType.Opening => "Opening balance",
                TransactionType.OpeningHoldings => "Opening holdings",
                TransactionType.CloseOut => "Close-out",
                TransactionType.Adjustment => "Adjustment",
                TransactionType.InternalTransfer => "Transfer",
                TransactionType.FxConversion => "Currency exchange",
                TransactionType.Reversal => "Reversal",
                _ => flow.Type.ToString()
            };
            return flow is { InstrumentId: { } instrumentId, Quantity: { } quantity }
                ? $"{label} {Plain(Math.Abs(quantity))} {names.InstrumentSymbols.GetValueOrDefault(instrumentId, instrumentId.ToString())}"
                : label;
        }

        /// <summary>R39: the rate of each other currency at each end, and its value or why it has none.</summary>
        private List<PerformanceBlock> Rates()
        {
            var rows = new[] { movement.Start.Day, movement.End.Day }
                .SelectMany(day => day.Fold.Lines.Where(line => line.Currency != Currency).Select(line => (IReadOnlyList<string>)
                [
                    Day(day.Date),
                    line.Currency,
                    In(line.Total, PlacesOf(line.Currency)),
                    line.Fx is { } fx ? Plain(fx.Rate) : "",
                    line.Fx is { } row ? Day(row.AsOfDate) : "",
                    line.Fx?.Source ?? "",
                    Converted(line)
                ]))
                .ToList();
            var blocks = new List<PerformanceBlock>();
            if (rows.Count > 0)
            {
                blocks.Add(new PerformanceTable(["Day", "Currency", "Total", "Rate", "Rate date", "Source", "Value"], rows));
                blocks.Add(new PerformanceText("A payment is converted at the rate of its own day."));
            }
            else
            {
                blocks.Add(new PerformanceText($"None. Every value was in {Currency}."));
            }

            blocks.Add(new PerformanceText($"Figures read at {Instant(readAt)}"));
            return blocks;
        }

        /// <summary>R33 c, R40.</summary>
        private List<PerformanceBlock> WhatToKnow()
        {
            var blocks = new List<PerformanceBlock>();
            var ends = new[] { movement.Start.Day, movement.End.Day }.Where(day => !day.Complete).ToList();
            if (ends.Count > 0)
            {
                blocks.Add(new PerformanceText("Why a figure is missing", Heading: true));
                blocks.AddRange(ends.Select(day => new PerformanceText($"{Day(day.Date)}: {Reasons(day)}.")));
                blocks.Add(new PerformanceText("No investment result is given for a period that starts or ends on such a day."));
            }

            var unvalued = new[] { ("paid in", Amounts.MoneyIn), ("paid out", Amounts.MoneyOut), ("advisory fees", Amounts.AdvisoryFees) }
                .Where(line => line.Item2 is null)
                .Select(line => line.Item1)
                .ToList();
            if (unvalued.Count > 0)
            {
                var labels = unvalued.Count == 1 ? unvalued[0] : $"{string.Join(", ", unvalued[..^1])} and {unvalued[^1]}";
                blocks.Add(new PerformanceText($"A payment of this period could not be valued, so {labels} could not be added up."));
            }

            var runs = new List<(DateOnly First, DateOnly Last, string Reasons)>();
            foreach (var day in movement.Days.Select(day => day.Day).Where(day => !day.Complete))
            {
                var reasons = Reasons(day);
                if (runs.Count > 0 && runs[^1].Last.AddDays(1) == day.Date && runs[^1].Reasons == reasons)
                {
                    runs[^1] = runs[^1] with { Last = day.Date };
                }
                else
                {
                    runs.Add((day.Date, day.Date, reasons));
                }
            }

            if (runs.Count > 0)
            {
                blocks.Add(new PerformanceText("Days that could not be used", Heading: true));
                blocks.AddRange(runs.Select(run => new PerformanceText(run.First == run.Last
                    ? $"{Day(run.First)}: {run.Reasons}."
                    : $"{Day(run.First)} to {Day(run.Last)} ({Count(run.Last.DayNumber - run.First.DayNumber + 1, "day")}): {run.Reasons}.")));
                blocks.Add(new PerformanceText("They change no figure of section 1; the chart marks them."));
            }

            blocks.Add(new PerformanceText("Income earned and not yet paid, and advisory fees accrued and not yet collected, are in no figure."));
            blocks.Add(new PerformanceText(
                "Money a customer moved between two of their own accounts, or exchanged into another currency, is not paid in or paid out."));
            blocks.Add(new PerformanceText("This report is the platform's own record. It is not a report under a regulation, and it is not advice."));
            return blocks;
        }

        /// <summary>R41: a row per day, the figures of the chart.</summary>
        private List<PerformanceBlock> EachDay() =>
        [
            new PerformanceTable(
                ["Date", "Funds under management", "Accounts", "Note", "Paid in", "Paid out", "Advisory fees", "Start value plus net money in"],
                movement.Days
                    .Select(day => (IReadOnlyList<string>)
                    [
                        Day(day.Day.Date),
                        Amount(day.Day.Total),
                        Whole(day.Day.Accounts),
                        day.Day.Complete ? "" : "Incomplete",
                        Amount(day.MoneyIn),
                        Amount(day.MoneyOut),
                        Amount(day.AdvisoryFees),
                        Amount(day.Contributed)
                    ])
                    .ToList())
        ];

        /// <summary>R40: why a day is not complete, from the fields of the day.</summary>
        private static string Reasons(FoldedDay day)
        {
            var reasons = new List<string>();
            if (day.IncompleteAccounts > 0)
            {
                reasons.Add($"{Count(day.IncompleteAccounts, "account")} not fully valued");
            }

            if (day.MissingAccounts > 0)
            {
                reasons.Add($"{Count(day.MissingAccounts, "account")} not valued yet");
            }

            foreach (var line in day.Fold.Lines)
            {
                if (line.Status == FoldLineStatus.NoRate)
                {
                    reasons.Add($"{line.Currency} not converted (no exchange rate)");
                }
                else if (line.Status == FoldLineStatus.StaleRate)
                {
                    reasons.Add($"{line.Currency} not converted (exchange rate too old)");
                }
            }

            return string.Join("; ", reasons);
        }

        /// <summary>R36: the value of a line in the reporting currency, or why it has none.</summary>
        private string Converted(FoldLine line) => line.Status switch
        {
            FoldLineStatus.NoRate => "not converted (no exchange rate)",
            FoldLineStatus.StaleRate => "not converted (exchange rate too old)",
            _ => Amount(line.Value)
        };

        private int PlacesOf(string currency) =>
            names.DecimalPlaces.TryGetValue(currency, out var places) ? places : 2;

        /// <summary>R31: an amount in the reporting currency, grouped, with its decimal places and no code.</summary>
        private string Amount(decimal? value) =>
            value is { } amount ? ReportChart.AmountText(amount, PlacesOf(Currency)) : NotAvailable;

        /// <summary>R34: a line printed with a minus sign.</summary>
        private string Minus(decimal? value) => value is { } amount && amount != 0m ? Amount(-amount) : Amount(value);

        /// <summary>R34: the total of a day, with "incomplete" after it when the day is not complete.</summary>
        private string Total(decimal total, bool complete) => complete ? Amount(total) : $"{Amount(total)} incomplete";

        /// <summary>R31: an amount in another currency, with its own decimal places and its code after it.</summary>
        private string AmountIn(decimal? value, string currency) =>
            value is { } amount ? $"{ReportChart.AmountText(amount, PlacesOf(currency))} {currency}" : NotAvailable;

        private static string In(decimal? value, int places) =>
            value is { } amount ? ReportChart.AmountText(amount, places) : NotAvailable;
    }

    /// <summary>R31: a quantity or a rate with up to 8 decimal places and no trailing zeros.</summary>
    private static string Plain(decimal value) =>
        decimal.Round(value, 8, MidpointRounding.AwayFromZero).ToString("0.########", CultureInfo.InvariantCulture);

    private static string Whole(int value) => value.ToString("N0", CultureInfo.InvariantCulture);

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Instant(DateTimeOffset instant) =>
        instant.ToUniversalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC";

    private static string Count(int count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";
}
