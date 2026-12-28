using System.Globalization;
using MyWealthV2.Application.Performance;
using MyWealthV2.Application.Reports.Charts;
using MyWealthV2.Application.Valuations;
using MyWealthV2.Domain.Performance;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Reports.CustomerPerformance;

/// <summary>
/// The content of the Performance Report from one performance read (docs/features/performance-report.md §4.4 to §4.8).
/// No I/O. The one place the words of the report are chosen, and the one place a number is formed: the return to date
/// of a day, from its index (R14). Everything else is a field of the read.
/// </summary>
public static class CustomerPerformanceReport
{
    public const string Title = "Performance Report";

    public const string NotAvailable = "not available";

    // R32–R34: the size of each chart on an A4 landscape page with margins of 30 points.
    public const double PageContentWidth = 782;
    public const double ValueChartHeight = 150;
    public const double SmallChartWidth = 381;
    public const double SmallChartHeight = 130;

    public static CustomerPerformanceContent Build(
        CustomerPerformanceRead read,
        CustomerPerformanceNames names,
        CustomerPerformanceBinding snapshot,
        DateTimeOffset generatedAt,
        DateTimeOffset readAt)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(snapshot);
        var result = read.Return ?? throw new InvalidOperationException($"The performance of the customer has no return: {read.Status}.");
        var report = new Report(read, result, names, snapshot, generatedAt, readAt);
        return new CustomerPerformanceContent(
            Title, report.Header(), report.Sections(), report.Status, names.CustomerName, result.From, result.To);
    }

    /// <summary>R14: the return to date of a day, from its index.</summary>
    public static decimal ReturnToDate(decimal index) =>
        decimal.Round((index - 1m) * 100m, AccountReturn.PercentDecimalPlaces, MidpointRounding.AwayFromZero);

    private sealed class Report(
        CustomerPerformanceRead read,
        AccountReturn result,
        CustomerPerformanceNames names,
        CustomerPerformanceBinding snapshot,
        DateTimeOffset generatedAt,
        DateTimeOffset readAt)
    {
        private string Currency => read.Currency;

        private int Places => PlacesOf(Currency);

        private TimeWeightedReturn TimeWeighted => result.TimeWeighted;

        /// <summary>R16: Incomplete when one of the four returns has no figure, else Approximate, else Complete.</summary>
        public PerformanceReportStatus Status =>
            Statuses.Count > 0 ? PerformanceReportStatus.Incomplete
            : TimeWeighted.Approximate ? PerformanceReportStatus.Approximate
            : PerformanceReportStatus.Complete;

        /// <summary>The statuses of the four returns that are not Ok, once each, in their order.</summary>
        private List<ReturnStatus> Statuses =>
            new[] { TimeWeighted.Status, result.MoneyWeightedNet.Status, result.MoneyWeightedGross.Status }
                .Where(status => status != ReturnStatus.Ok)
                .Distinct()
                .ToList();

        private bool HasOtherCurrency =>
            read.Days.Any(day => day.Fold.Lines.Any(line => line.Currency != Currency))
            || result.Flows.Any(flow => flow.Currency is { } currency && currency != Currency);

        private bool HasIncompleteDay => result.StartValue is null || result.Days.Any(day => !day.Complete);

        /// <summary>R18.</summary>
        public List<string> Header()
        {
            var asked = $"{(snapshot.From is { } from ? Day(from) : "the first valued day")} to {(snapshot.To is { } to ? Day(to) : "the last valued day")}";
            return
            [
                $"Tenant: {names.TenantName}",
                $"Customer: {names.CustomerName}",
                $"Period reported: {Day(result.From)} to {Day(result.To)} ({Count(result.DayCount, "day")})",
                $"Period asked for: {asked}",
                $"Generated: {Instant(generatedAt)}. Figures read at: {Instant(readAt)}",
                $"All amounts are in {Currency}, the reporting currency of {names.TenantName}, unless a currency code is written beside them. A day is a UTC date.",
                Status switch
                {
                    PerformanceReportStatus.Incomplete => "Status: Incomplete. See section 8.",
                    PerformanceReportStatus.Approximate =>
                        $"Status: Approximate. {Count(TimeWeighted.BridgedDays, "day")} could not be used. See section 8.",
                    _ => "Status: Complete"
                }
            ];
        }

        public List<PerformanceSection> Sections() =>
        [
            new("1. Summary", Summary()),
            new("2. About this report", About()),
            new("3. Each month", Months()),
            new("4. Each account", Accounts()),
            new("5. Money in and out", MoneyInAndOut()),
            new("6. Fees, income and tax", Fees()),
            new("7. Exchange rates used", Rates()),
            new("8. What to know about these figures", WhatToKnow()),
            new("9. Each day", EachDay())
        ];

        /// <summary>R19, R32–R35.</summary>
        private List<PerformanceBlock> Summary()
        {
            var yearly = result.DayCount > AccountReturn.DaysInAYear;
            var rows = new List<IReadOnlyList<string>>
            {
                new[] { "Time-weighted return", Percent(TimeWeighted.Net.ReturnPercent), Percent(TimeWeighted.Gross.ReturnPercent) }
            };
            if (yearly)
            {
                rows.Add(["a year", Percent(TimeWeighted.Net.AnnualisedPercent), Percent(TimeWeighted.Gross.AnnualisedPercent)]);
            }

            rows.Add(["Money-weighted return", Percent(result.MoneyWeightedNet.ReturnPercent), Percent(result.MoneyWeightedGross.ReturnPercent)]);
            if (yearly)
            {
                rows.Add(["a year", Percent(result.MoneyWeightedNet.AnnualisedPercent), Percent(result.MoneyWeightedGross.AnnualisedPercent)]);
            }

            var blocks = new List<PerformanceBlock> { new PerformanceTable(["", "After advisory fees", "Before advisory fees"], rows) };
            blocks.AddRange(Statuses.Select(status => new PerformanceText(Sentence(status))));

            var amounts = result.Amounts;
            var startLabel = read.FirstDay is { } first && result.From <= first ? "Value at the start" : $"Value at the start ({Day(result.From.AddDays(-1))})";
            blocks.Add(new PerformanceTable(
                ["", "Amount"],
                [
                    [startLabel, Amount(result.StartValue)],
                    ["Money in", Amount(amounts.MoneyIn)],
                    ["Money out", Amount(amounts.MoneyOut)],
                    ["Gain", Amount(amounts.Gain)],
                    [$"Value at the end ({Day(result.To)})", Amount(result.EndValue)],
                    ["Advisory fees", Amount(amounts.AdvisoryFees)],
                    ["Gain before advisory fees", Amount(amounts.GainBeforeAdvisoryFees)]
                ]));
            if (TimeWeighted.UnlinkedGain is { } unlinked && unlinked != 0m)
            {
                blocks.Add(new PerformanceText(
                    $"{Amount(unlinked)} was earned on days on which nothing was invested. It is in the gain and in no time-weighted return."));
            }

            blocks.Add(new PerformanceCharts([ValueChart()]));
            if (TimeWeighted.Status == ReturnStatus.Ok)
            {
                blocks.Add(new PerformanceCharts([ReturnChart(), MonthChart()]));
            }
            else
            {
                blocks.Add(new PerformanceText($"No return is charted: {Sentence(TimeWeighted.Status)}"));
            }

            return blocks;
        }

        /// <summary>R32: the value of each day, and the contributed value as a reference line.</summary>
        private PerformanceLineChart ValueChart()
        {
            var series = result.Days.Where(day => day.Value is not null)
                .Select(day => new ChartDay(day.Date, day.Value!.Value, !day.Complete))
                .ToList();
            var reference = result.Days.All(day => day.Contributed is not null)
                ? result.Days.Select(day => new ChartDay(day.Date, day.Contributed!.Value)).ToList()
                : null;
            return new PerformanceLineChart("Value", new LineChart(
                PageContentWidth,
                ValueChartHeight,
                series,
                ChartValueKind.Money,
                Places,
                "Value",
                reference,
                reference is null ? null : "Start value plus net money in",
                "Incomplete day"));
        }

        /// <summary>R33: the return to date after advisory fees of each day that has an index.</summary>
        private PerformanceLineChart ReturnChart() =>
            new($"Return since {Day(result.From)}, after advisory fees", new LineChart(
                SmallChartWidth,
                SmallChartHeight,
                result.Days.Where(day => day.Index is not null).Select(day => new ChartDay(day.Date, ReturnToDate(day.Index!.Value))).ToList(),
                ChartValueKind.Return,
                GapLegend: "Across days that could not be used"));

        /// <summary>R34: a slot per month, labelled with its short name and the year on the first and on each January.</summary>
        private PerformanceBarChart MonthChart()
        {
            var slots = result.Months.Select((month, i) =>
            {
                var (year, number) = MonthOf(month);
                var label = i == 0 || number == 1
                    ? $"{ReportChartTicks.MonthName(number)} {year}"
                    : ReportChartTicks.MonthName(number);
                return new BarSlot(label, month.Net.ReturnPercent);
            }).ToList();
            return new PerformanceBarChart("Return of each month, after advisory fees", new BarChart(
                SmallChartWidth,
                SmallChartHeight,
                slots,
                result.Months.Any(month => month.Approximate) ? "Section 3 says which months are approximate." : null));
        }

        /// <summary>R20: the statements the report makes about itself, each with its condition.</summary>
        private List<PerformanceBlock> About()
        {
            var statements = new List<string>
            {
                $"This report shows how the accounts held on this platform for you did from {Day(result.From)} to {Day(result.To)}. It is not advice and it is not a tax statement.",
                "Past returns are no guarantee of future returns.",
                "The time-weighted return is the return of the investments, whatever was paid in or taken out. Use it to compare with a market, with another period or with another portfolio.",
                "The money-weighted return is the return your own money earned. It counts when each amount was paid in or taken out, so a large payment before a good month raises it.",
                "After advisory fees: the return after the advisory fees collected from your accounts in the period. Before advisory fees: the same return with those fees added back. Both are after the costs of buying and selling, and before your own tax."
            };
            if (result.DayCount <= AccountReturn.DaysInAYear)
            {
                statements.Add("A return for a period of a year or less is not turned into a yearly rate.");
            }

            statements.Add(
                "Not counted: interest earned and not yet paid, a dividend announced and not yet paid, an advisory fee earned by your adviser and not yet collected, and an advisory fee that is owed and unpaid. A return is a little lower before a payment of income and a little higher before a fee is collected.");
            statements.Add(
                "Tax withheld for you from interest and dividends (RWT and NRWT), and units cancelled for the tax of a managed fund, are counted as money taken out, not as a loss. Tax kept by another country lowers the return.");
            statements.Add(
                "This report covers the accounts held on the platform. An account held elsewhere, which your adviser records from outside statements, is not in it.");
            if (result.Flows.Any(flow => flow.Effect == LegEffect.Internal))
            {
                statements.Add(
                    "Money moved between your own accounts on the platform is neither money in nor money out for the total. What an exchange of one currency for another gained or lost against the rate of its day is part of the return.");
            }

            if (HasOtherCurrency)
            {
                statements.Add(
                    $"A value or a payment in another currency is converted to {Currency} at the exchange rate of its own day. Section 7 lists every rate used. A change of an exchange rate is part of the return of the total; the return of each account in section 4 is in the account's own currency.");
            }

            statements.Add(
                $"A day is a UTC date. A return ends on {(read.ValuedThrough is { } through ? Day(through) : NotAvailable)} at the latest, the last day your accounts are valued for: the prices of the two days before today can still change.");
            if (HasIncompleteDay)
            {
                statements.Add(
                    "A day on which a holding had no price, or a currency had no exchange rate, is not used as a value. The return across such days is worked out in one step and is approximate. Section 8 lists these days.");
            }

            statements.Add(
                "The values of the days in this report do not change. A report made later for the same period can differ only when the reporting currency of the firm was changed, or when a price or an exchange rate was added for a day the firm has not closed.");
            return statements.Select(text => (PerformanceBlock)new PerformanceText(text)).ToList();
        }

        /// <summary>R21.</summary>
        private List<PerformanceBlock> Months()
        {
            var rows = result.Months.Select(month =>
            {
                var (year, number) = MonthOf(month);
                var notes = new List<string>();
                if (month.Through is { } through && through < month.To)
                {
                    notes.Add($"Up to {Day(through)}.");
                }

                if (month.Approximate)
                {
                    notes.Add("Approximate.");
                }

                if (month.Through is null)
                {
                    notes.Add("No day of this month could be used.");
                }

                return (IReadOnlyList<string>)
                [
                    $"{CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(number)} {year}",
                    $"{Day(month.From)} to {Day(month.To)}",
                    Amount(month.EndValue),
                    Amount(month.MoneyIn),
                    Amount(month.MoneyOut),
                    Amount(month.AdvisoryFees),
                    Percent(month.Net.ReturnPercent),
                    Percent(month.Gross.ReturnPercent),
                    Percent(month.Net.ToDatePercent),
                    string.Join(' ', notes)
                ];
            }).ToList();
            return
            [
                new PerformanceTable(
                    [
                        "Month", "Days", "Value at the end", "Money in", "Money out", "Advisory fees", "Return after advisory fees",
                        "Return before advisory fees", "Return to date after advisory fees", "Note"
                    ],
                    rows),
                new PerformanceText("A return of a month is time-weighted. The returns of the months, linked, give the return of the period.")
            ];
        }

        /// <summary>R22.</summary>
        private List<PerformanceBlock> Accounts()
        {
            var rows = read.Accounts.Select(entry =>
            {
                var account = entry.Return;
                var tw = account.TimeWeighted;
                return (IReadOnlyList<string>)
                [
                    AccountName(entry.AccountId),
                    entry.Currency,
                    $"{Day(account.From)} to {Day(account.To)}",
                    Amount(account.StartValue, entry.Currency),
                    Amount(account.EndValue, entry.Currency),
                    Amount(account.Amounts.MoneyIn, entry.Currency),
                    Amount(account.Amounts.MoneyOut, entry.Currency),
                    Figure(tw.Status, tw.Net.ReturnPercent),
                    Figure(tw.Status, tw.Gross.ReturnPercent),
                    Figure(account.MoneyWeightedNet.Status, account.MoneyWeightedNet.ReturnPercent),
                    Figure(account.MoneyWeightedGross.Status, account.MoneyWeightedGross.ReturnPercent)
                ];
            }).ToList();
            var blocks = new List<PerformanceBlock>
            {
                new PerformanceTable(
                    [
                        "Account", "Currency", "Days", "Value at the start", "Value at the end", "Money in", "Money out",
                        "Time-weighted, after advisory fees", "Time-weighted, before advisory fees", "Money-weighted, after advisory fees",
                        "Money-weighted, before advisory fees"
                    ],
                    rows),
                new PerformanceText(
                    "Each account is in its own currency and over its own days. Money moved between your accounts is money out of one and money in to the other. The figures of the accounts do not add up to the total.")
            };
            if (names.ExternalAccounts.Count > 0)
            {
                blocks.Add(new PerformanceText("Not in this report:"));
                blocks.AddRange(names.ExternalAccounts.Select(name => new PerformanceText($"{name}: held elsewhere.")));
            }

            return blocks;
        }

        /// <summary>R23.</summary>
        private List<PerformanceBlock> MoneyInAndOut()
        {
            if (result.Flows.Count == 0)
            {
                return [new PerformanceText("No money came in or went out in this period.")];
            }

            var rows = result.Flows.Select(flow =>
            {
                var currency = flow.Currency ?? Currency;
                var amount = Amount(flow.AccountAmount ?? flow.Amount, currency);
                if (flow.ValuedFrom == ReturnFlowSource.PriceOfTheDay)
                {
                    amount += " valued at the price of the day";
                }

                var security = flow.InstrumentId is { } instrument;
                return (IReadOnlyList<string>)
                [
                    Day(flow.Date),
                    flow.AccountId is { } accountId ? AccountName(accountId) : "",
                    flow.Type.ToString(),
                    LegLabel(flow),
                    amount,
                    Amount(flow.Amount),
                    security ? names.InstrumentSymbols.GetValueOrDefault(flow.InstrumentId!.Value, "") : "",
                    security && flow.Quantity is { } quantity ? Plain(quantity) : ""
                ];
            }).ToList();
            return [new PerformanceTable(["Date", "Account", "Type", "What it is", "Amount", "Value", "Instrument", "Quantity"], rows)];
        }

        /// <summary>R24.</summary>
        private List<PerformanceBlock> Fees()
        {
            var amounts = result.Amounts;
            return
            [
                new PerformanceTable(
                    ["", "Amount"],
                    [
                        ["Advisory fees collected", Amount(amounts.AdvisoryFees)],
                        ["Costs of buying and selling", Amount(amounts.TradeFees)],
                        ["Income received, before tax", Amount(amounts.Income)],
                        ["Tax withheld for you (RWT, NRWT and the tax of a managed fund)", Amount(amounts.WithholdingTax)],
                        ["Tax kept by other countries", Amount(amounts.ForeignTax)]
                    ]),
                new PerformanceText(
                    "Advisory fees are listed one by one in section 5. The costs of buying and selling and the tax kept by other countries have lowered both returns. Tax withheld for you is counted as money out.")
            ];
        }

        /// <summary>R25: every rate row a fold of a day of the period used, once each, by pair.</summary>
        private List<PerformanceBlock> Rates()
        {
            var blocks = new List<PerformanceBlock>();
            var rows = read.Days
                .SelectMany(day => day.Fold.Lines)
                .Where(line => line.Status == FoldLineStatus.Folded && line.Fx is not null && line.Currency != Currency)
                .Select(line => (line.Currency, line.Fx!.AsOfDate, line.Fx.Rate, line.Fx.Source))
                .Distinct()
                .OrderBy(row => row.Currency, StringComparer.Ordinal)
                .ThenBy(row => row.AsOfDate)
                .Select(row => (IReadOnlyList<string>)[$"{row.Currency} to {Currency}", Day(row.AsOfDate), Plain(row.Rate), row.Source])
                .ToList();
            if (rows.Count > 0)
            {
                blocks.Add(new PerformanceTable(["Currencies", "Date", "Rate", "Source"], rows));
            }
            else if (!HasOtherCurrency)
            {
                blocks.Add(new PerformanceText($"None. Every value and every payment was in {Currency}."));
            }

            blocks.Add(new PerformanceText($"Figures read at {Instant(readAt)}"));
            return blocks;
        }

        /// <summary>R26.</summary>
        private List<PerformanceBlock> WhatToKnow()
        {
            var blocks = new List<PerformanceBlock>();
            var folded = read.Days.ToDictionary(day => day.Date);
            var runs = new List<(DateOnly First, DateOnly Last, string Reasons)>();
            foreach (var day in result.Days.Where(day => !day.Complete))
            {
                var reasons = folded.TryGetValue(day.Date, out var fold) ? Reasons(fold) : "";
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
            }

            if (Statuses.Count > 0)
            {
                blocks.Add(new PerformanceText("Why a figure is missing", Heading: true));
                blocks.AddRange(Statuses.Select(status => new PerformanceText(Sentence(status))));
            }

            if (TimeWeighted.NoCapitalDays > 0)
            {
                blocks.Add(new PerformanceText($"On {Count(TimeWeighted.NoCapitalDays, "day")} nothing was invested. They are in no return."));
            }

            if (blocks.Count == 0)
            {
                blocks.Add(new PerformanceText("Nothing to report."));
            }

            return blocks;
        }

        /// <summary>R27.</summary>
        private List<PerformanceBlock> EachDay()
        {
            var usable = result.From.AddDays(-1);
            var rows = new List<IReadOnlyList<string>>();
            foreach (var day in result.Days)
            {
                var note = day.Status switch
                {
                    ReturnDayStatus.Incomplete => "Incomplete",
                    ReturnDayStatus.Bridged => $"Across {day.Date.DayNumber - usable.DayNumber} days",
                    ReturnDayStatus.NoCapital => "Nothing invested",
                    _ => day.Complete ? "" : "Incomplete"
                };
                if (day.Status != ReturnDayStatus.Incomplete)
                {
                    usable = day.Date;
                }

                rows.Add(
                [
                    Day(day.Date),
                    Amount(day.Value),
                    note,
                    Amount(day.MoneyIn),
                    Amount(day.MoneyOut),
                    Amount(day.AdvisoryFee),
                    Amount(day.Contributed),
                    day.Index is { } index ? Percent(ReturnToDate(index)) : NotAvailable,
                    day.GrossIndex is { } grossIndex ? Percent(ReturnToDate(grossIndex)) : NotAvailable
                ]);
            }

            return
            [
                new PerformanceTable(
                    [
                        "Date", "Value", "Note", "Money in", "Money out", "Advisory fee", "Start value plus net money in",
                        "Return to date after advisory fees", "Return to date before advisory fees"
                    ],
                    rows)
            ];
        }

        /// <summary>§4.8: the reasons of an incomplete day, from the fields of the day.</summary>
        private static string Reasons(FoldedDay day)
        {
            var reasons = new List<string>();
            if (day.MissingAccounts > 0)
            {
                reasons.Add($"{Count(day.MissingAccounts, "account")} had no valuation");
            }

            if (day.IncompleteAccounts > 0)
            {
                reasons.Add($"{Count(day.IncompleteAccounts, "account")} held something that could not be valued");
            }

            foreach (var line in day.Fold.Lines)
            {
                if (line.Status == FoldLineStatus.NoRate)
                {
                    reasons.Add($"no exchange rate for {line.Currency}");
                }
                else if (line.Status == FoldLineStatus.StaleRate)
                {
                    reasons.Add(line.Fx is { } fx
                        ? $"the exchange rate for {line.Currency} was too old (row of {Day(fx.AsOfDate)})"
                        : $"the exchange rate for {line.Currency} was too old");
                }
            }

            return string.Join("; ", reasons);
        }

        /// <summary>§4.8: the sentence of a status.</summary>
        private string Sentence(ReturnStatus status) => status switch
        {
            ReturnStatus.OpeningIncomplete =>
                $"No return is given: the value of {Day(result.From.AddDays(-1))}, the day before the period, is incomplete.",
            ReturnStatus.ClosingIncomplete => $"No return is given: the value of {Day(result.To)}, the last day of the period, is incomplete.",
            ReturnStatus.FlowNotValued =>
                "No return is given: a payment in or out could not be valued. Section 5 shows it as not available.",
            ReturnStatus.NoCapital => "No return is given: nothing was invested in this period.",
            ReturnStatus.NoSolution => "No money-weighted return is given: no rate fits the payments of this period.",
            _ => ""
        };

        /// <summary>§4.8: the label of a status, for a return of an account with no figure.</summary>
        private static string Label(ReturnStatus status) => status switch
        {
            ReturnStatus.OpeningIncomplete => "No value at the start",
            ReturnStatus.ClosingIncomplete => "No value at the end",
            ReturnStatus.FlowNotValued => "A payment has no value",
            ReturnStatus.NoCapital => "Nothing invested",
            ReturnStatus.NoSolution => "No rate fits",
            _ => ""
        };

        /// <summary>§4.8: what a leg is, by its effect and the sign of its amount.</summary>
        private static string LegLabel(ReturnFlow flow) => flow.Effect switch
        {
            LegEffect.WithholdingTax => "Tax withheld for you",
            LegEffect.AdvisoryFee => "Advisory fee",
            LegEffect.Internal => "Moved between your accounts",
            _ => (flow.AccountAmount ?? flow.Amount ?? flow.Quantity ?? 0m) >= 0m ? "Money in" : "Money out"
        };

        private static string Figure(ReturnStatus status, decimal? percent) =>
            status == ReturnStatus.Ok && percent is not null ? Percent(percent) : $"{NotAvailable} ({Label(status)})";

        private string AccountName(Guid accountId) => names.AccountNames.GetValueOrDefault(accountId, accountId.ToString());

        private int PlacesOf(string currency) =>
            names.DecimalPlaces.TryGetValue(currency, out var places) ? places : 2;

        /// <summary>R17: an amount in the reporting currency, grouped, with its decimal places and no code.</summary>
        private string Amount(decimal? value) =>
            value is { } amount ? ReportChart.AmountText(amount, Places) : NotAvailable;

        /// <summary>R17: an amount in another currency, with its own decimal places and its code after it.</summary>
        private string Amount(decimal? value, string currency) =>
            value is { } amount ? $"{ReportChart.AmountText(amount, PlacesOf(currency))} {currency}" : NotAvailable;

        private static (int Year, int Month) MonthOf(ReturnMonth month) => (month.From.Year, month.From.Month);
    }

    /// <summary>R17: a return with four decimals and " %".</summary>
    private static string Percent(decimal? value) =>
        value is { } percent ? percent.ToString("F4", CultureInfo.InvariantCulture) + " %" : NotAvailable;

    /// <summary>R17: a quantity or a rate as the read gives it, up to 8 decimal places and no trailing zeros.</summary>
    private static string Plain(decimal value) =>
        decimal.Round(value, 8, MidpointRounding.AwayFromZero).ToString("0.########", CultureInfo.InvariantCulture);

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Instant(DateTimeOffset instant) =>
        instant.ToUniversalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC";

    private static string Count(int count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";
}
