using System.Globalization;
using MyWealthV2.Application.Fees.Income;
using MyWealthV2.Application.Reports.Charts;
using MyWealthV2.Application.Reports.CustomerPerformance;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Reports.FeeIncome;

/// <summary>
/// The content of the Fee Income Report from one read of fee income (docs/features/fee-income-report.md R29, R31–R40).
/// No I/O. The one place the words of the report are chosen. Every figure is a field of the read: the report adds
/// nothing up, converts nothing and counts nothing.
/// </summary>
public static class FeeIncomeReport
{
    public const string Title = "Fee Income Report";

    public const string NotAvailable = "not available";

    public static FeeIncomeContent Build(
        FeeIncomeRead income, FeeIncomeNames names, FirmPeriodBinding snapshot, DateTimeOffset generatedAt, DateTimeOffset readAt)
    {
        ArgumentNullException.ThrowIfNull(income);
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(snapshot);
        var report = new Report(income, names, generatedAt, readAt);
        return new FeeIncomeContent(
            Title, report.Header(), report.Sections(), report.Status, names.TenantName, income.From, income.To, report.CheckFailure());
    }

    private sealed class Report(FeeIncomeRead income, FeeIncomeNames names, DateTimeOffset generatedAt, DateTimeOffset readAt)
    {
        private string Currency => income.ReportingCurrency;

        private FeeIncomeAmounts Amounts => income.Amounts;

        private DateOnly Opening => income.From.AddDays(-1);

        private FeeIncomeManagedFunds Funds => income.ManagedFunds;

        private bool AnAmountIsMissing =>
            new[]
            {
                Amounts.Accrued, Amounts.UnpaidAtStart, Amounts.Billed, Amounts.Collected, Amounts.Waived, Amounts.UnpaidAtEnd,
                Amounts.TradeFees, Amounts.Taken, Funds.Accrued, Funds.Paid
            }.Any(amount => amount is null);

        /// <summary>R31: Incomplete when an amount of the firm is not given, or an account or a managed fund is not accrued through
        /// the last day.</summary>
        public FeeIncomeReportStatus Status =>
            AnAmountIsMissing || income.NotAccruedAccounts > 0 || Funds.NotAccrued > 0
                ? FeeIncomeReportStatus.Incomplete
                : FeeIncomeReportStatus.Complete;

        /// <summary>R32.</summary>
        public List<string> Header() =>
        [
            $"Tenant: {names.TenantName}",
            $"Period: {Day(income.From)} to {Day(income.To)} ({Count(income.DayCount, "day")})",
            $"Generated: {Instant(generatedAt)}. Figures read at: {Instant(readAt)}",
            $"All amounts are in {Currency}, the reporting currency of {names.TenantName}, unless a currency code is written beside them. A day is a UTC date.",
            "Fees are those of the accounts held on the platform. Accounts held elsewhere are in no figure.",
            Status == FeeIncomeReportStatus.Complete ? "Status: Complete" : "Status: Incomplete. See section 7."
        ];

        public List<PerformanceSection> Sections() =>
        [
            new("1. Fee income", FeeIncome()),
            new("2. By currency", ByCurrency()),
            new("3. Advisory fee charges by billing month", Charges()),
            new("4. By adviser", ByAdviser()),
            new("5. By customer", ByCustomer()),
            new($"6. Fees taken to {Day(income.To)}", TakenToDate()),
            new("7. What to know about these figures", WhatToKnow()),
            .. Funds.Funds.Count == 0 ? (PerformanceSection[])[] : [new("8. Management fees of managed funds", ManagementFees())]
        ];

        /// <summary>
        /// R29: the row of each currency adds up, and the fees taken are the advisory fees collected and the brokerage, for
        /// each currency and, when the three are given, for the firm; and the row of each managed fund adds up. The failure names what
        /// does not add up.
        /// </summary>
        public string? CheckFailure()
        {
            var failed = new List<string>();
            foreach (var row in income.Currencies.Where(row => row.UnpaidAtStart + row.Billed - row.Collected - row.Waived != row.UnpaidAtEnd))
            {
                failed.Add($"the row of {row.Currency}");
            }

            foreach (var row in income.Currencies.Where(row => row.Taken != row.Collected + row.TradeFees))
            {
                failed.Add($"the fees taken of {row.Currency}");
            }

            if (Amounts is { Collected: { } collected, TradeFees: { } tradeFees, Taken: { } taken } && taken != collected + tradeFees)
            {
                failed.Add("the fees taken of the firm");
            }

            foreach (var fund in Funds.Funds.Where(fund => fund.PayableAtStart + fund.Accrued - fund.Paid != fund.PayableAtEnd))
            {
                failed.Add($"the management fee of {fund.Name}");
            }

            return failed.Count == 0 ? null : $"The figures of this report do not add up: {string.Join("; ", failed)}.";
        }

        /// <summary>R37, R35: the columns of the eight amounts.</summary>
        private static readonly string[] AmountColumns =
            ["Accrued", "Unpaid at the start", "Billed", "Collected", "Waived", "Unpaid at the end", "Brokerage", "Fees taken"];

        /// <summary>R37, R38: the eight amounts of an entry, in the reporting currency.</summary>
        private IEnumerable<string> Cells(FeeIncomeAmounts amounts) =>
        [
            Amount(amounts.Accrued), Amount(amounts.UnpaidAtStart), Amount(amounts.Billed), Amount(amounts.Collected), Amount(amounts.Waived),
            Amount(amounts.UnpaidAtEnd), Amount(amounts.TradeFees), Amount(amounts.Taken)
        ];

        /// <summary>R37, R33 d: a row per Adviser and the row of the firm, which prints the amounts of the read.</summary>
        private List<PerformanceBlock> ByAdviser()
        {
            if (income.ByAdviser.Count == 0)
            {
                return [new PerformanceText("No adviser has a customer with a fee in this period.")];
            }

            var rows = income.ByAdviser
                .Select(entry => (IReadOnlyList<string>)[entry.Name, Whole(entry.Customers), .. Cells(entry.Amounts)])
                .Append(["The firm", "", .. Cells(Amounts)])
                .ToList();
            var blocks = new List<PerformanceBlock>
            {
                new PerformanceTable(["Adviser", "Customers", .. AmountColumns], rows),
                new PerformanceText(
                    $"A customer counts under the adviser they are assigned to on {Day(LedgerDay.Of(readAt))}, for the whole period. The platform keeps no history of assignments.")
            };
            if (income.ByCustomer.Any(entry => entry.AdviserId is null))
            {
                blocks.Add(new PerformanceText("A customer with no adviser is in the line of the firm only."));
            }

            return blocks;
        }

        /// <summary>R38: a row per Customer, with the name of their Adviser.</summary>
        private List<PerformanceBlock> ByCustomer()
        {
            if (income.ByCustomer.Count == 0)
            {
                return [new PerformanceText("No customer has a fee in this period.")];
            }

            var advisers = income.ByAdviser.ToDictionary(entry => entry.AdviserId, entry => entry.Name);
            return
            [
                new PerformanceTable(
                    ["Customer", "Adviser", .. AmountColumns],
                    income.ByCustomer
                        .Select(entry => (IReadOnlyList<string>)
                        [
                            entry.Name,
                            entry.AdviserId is { } id && advisers.TryGetValue(id, out var name) ? name : "",
                            .. Cells(entry.Amounts)
                        ])
                        .ToList())
            ];
        }

        /// <summary>R39, R33 e: the fees taken from the first day through the last, per currency.</summary>
        private List<PerformanceBlock> TakenToDate()
        {
            var blocks = new List<PerformanceBlock> { new PerformanceText($"From the first day through {Day(income.To)}.") };
            if (income.Currencies.Count > 0)
            {
                blocks.Add(new PerformanceTable(
                    ["Currency", "Advisory fees collected", "Brokerage charged", "Fees taken"],
                    income.Currencies
                        .Select(row =>
                        {
                            var places = PlacesOf(row.Currency);
                            return (IReadOnlyList<string>)
                                [row.Currency, In(row.CollectedToDate, places), In(row.TradeFeesToDate, places), In(row.TakenToDate, places)];
                        })
                        .ToList()));
            }

            blocks.Add(new PerformanceText(
                "The platform takes fees from customers' cash and leaves the money in the firm's trust account. It keeps no record of what the firm has moved out to its own account, so it does not say how much is still there. The bank reconciliation lists the fees taken among its known differences, and a transfer the firm made as an ignored statement line."));
            return blocks;
        }

        /// <summary>R40, R33 f.</summary>
        private List<PerformanceBlock> WhatToKnow()
        {
            var blocks = new List<PerformanceBlock>();
            var notAccrued = income.NotAccruedAccounts;
            if (notAccrued > 0)
            {
                var accounts = notAccrued == 1 ? "1 account is" : $"{Whole(notAccrued)} accounts are";
                blocks.Add(new PerformanceText(
                    $"{accounts} not accrued through {Day(income.To)}. The accrued fee of this report is short of their days."));
            }

            if (Funds.NotAccrued is > 0 and var behind)
            {
                var funds = behind == 1 ? "1 managed fund is" : $"{Whole(behind)} managed funds are";
                blocks.Add(new PerformanceText(
                    $"{funds} not valued through {Day(income.To)}. The management fee of this report is short of their days."));
            }

            var missing = new[]
                {
                    ("accrued for the days of the period", Amounts.Accrued), ("unpaid at the start", Amounts.UnpaidAtStart),
                    ("billed in the period", Amounts.Billed), ("collected in the period", Amounts.Collected), ("waived in the period", Amounts.Waived),
                    ("unpaid at the end", Amounts.UnpaidAtEnd), ("brokerage charged", Amounts.TradeFees), ("fees taken in the period", Amounts.Taken),
                    ("management fees accrued for the days of the period", Funds.Accrued), ("management fees paid in the period", Funds.Paid)
                }
                .Where(line => line.Item2 is null)
                .Select(line => line.Item1)
                .ToList();
            if (missing.Count > 0)
            {
                var labels = missing.Count == 1 ? missing[0] : $"{string.Join(", ", missing[..^1])} and {missing[^1]}";
                var where = Funds.Accrued is null || Funds.Paid is null ? "Section 2 has every currency, and section 8 every fund." : "Section 2 has every currency.";
                blocks.Add(new PerformanceText($"An amount of this period could not be converted, so {labels} could not be added up. {where}"));
            }

            var incomplete = income.IncompleteAccruals;
            if (incomplete > 0)
            {
                var days = incomplete == 1 ? "1 day of an account was" : $"{Whole(incomplete)} days of an account were";
                blocks.Add(new PerformanceText(
                    $"{days} accrued on a value with a holding left out. Their fee is not worked out again."));
            }

            var incompleteFundDays = Funds.IncompleteAccruals;
            if (incompleteFundDays > 0)
            {
                var days = incompleteFundDays == 1 ? "1 day of a managed fund was" : $"{Whole(incompleteFundDays)} days of a managed fund were";
                blocks.Add(new PerformanceText(
                    $"{days} accrued on a value with something left out. Their fee is not worked out again."));
            }

            blocks.Add(new PerformanceText("Every amount is before GST. The platform works out no GST."));
            blocks.Add(new PerformanceText(
                "An advisory fee that is accrued and not billed, and a fee that is billed and not collected, are in no account balance."));
            blocks.Add(new PerformanceText("A fee given back to a customer with an adjustment is not taken off these figures."));
            blocks.Add(new PerformanceText(
                "This report is the platform's own record. It is not a report under a regulation, it is not a set of accounts, and it is not advice."));
            return blocks;
        }

        /// <summary>R46: a row per managed fund, in its base currency, the accrued and the payable figures with their 8 decimals.</summary>
        private List<PerformanceBlock> ManagementFees() =>
        [
            new PerformanceTable(
                ["Fund", "Currency", "Payable at the start", "Accrued", "Paid", "Payable at the end"],
                Funds.Funds
                    .Select(fund => (IReadOnlyList<string>)
                    [
                        fund.Name, fund.Currency, In(fund.PayableAtStart, AccruedPlaces), In(fund.Accrued, AccruedPlaces),
                        In(fund.Paid, PlacesOf(fund.Currency)), In(fund.PayableAtEnd, AccruedPlaces)
                    ])
                    .ToList()),
            new PerformanceText("Each row is in the base currency of its fund. Payable at the start, plus accrued, less paid, is payable at the end."),
            new PerformanceText("The management fee of a fund is accrued inside its unit price every day and paid to the firm after each month."),
            new PerformanceText("The expenses of a fund are not income of the firm and are in no figure of this report."),
            new PerformanceText("A customer who holds units of a fund pays the advisory fee on their value too. Both fees are in this report.")
        ];

        /// <summary>The decimal places of an accrued amount that is not rounded.</summary>
        private const int AccruedPlaces = 8;

        /// <summary>R34, R33 a, b.</summary>
        private List<PerformanceBlock> FeeIncome()
        {
            var blocks = new List<PerformanceBlock>
            {
                new PerformanceText("Taken from customers' cash", Heading: true),
                new PerformanceTable(
                    ["", "Amount"],
                    [
                        ["Advisory fees collected", Amount(Amounts.Collected)],
                        ["Brokerage charged", Amount(Amounts.TradeFees)],
                        ["Fees taken in the period", Amount(Amounts.Taken)]
                    ]),
                new PerformanceText("The advisory fee", Heading: true),
                new PerformanceTable(
                    ["", "Amount"],
                    [
                        ["Accrued for the days of the period", Amount(Amounts.Accrued)],
                        [$"Unpaid at the start ({Day(Opening)})", Amount(Amounts.UnpaidAtStart)],
                        ["Billed in the period", Amount(Amounts.Billed)],
                        ["Collected in the period", Minus(Amounts.Collected)],
                        ["Waived in the period", Minus(Amounts.Waived)],
                        [$"Unpaid at the end ({Day(income.To)})", Amount(Amounts.UnpaidAtEnd)]
                    ]),
                new PerformanceText(
                    "Accrued is the advisory fee the days of the period earned. Billed, collected and waived are what was billed, taken from customers' cash and given up on a day of the period, whatever month the fee was for. The fee of a month is billed in the first days of the next month; section 3 shows the charges by the month they are for."),
                new PerformanceText(
                    "Brokerage is what the firm charged customers on their trades. What a broker charged the firm for those trades is not on the platform.")
            };
            if (income.Currencies.Any(row => row.Currency != Currency))
            {
                blocks.Add(new PerformanceText(
                    "An amount is converted at the exchange rate of its own day, and an unpaid amount at the rate of the day it is stated for, so the lines above need not add up. Each currency adds up in section 2."));
            }

            if (Funds.Funds.Count > 0)
            {
                blocks.Add(new PerformanceText("From the firm's managed funds", Heading: true));
                blocks.Add(new PerformanceTable(
                    ["", "Amount"],
                    [
                        ["Management fees accrued for the days of the period", Amount(Funds.Accrued)],
                        ["Management fees paid in the period", Amount(Funds.Paid)]
                    ]));
            }

            return blocks;
        }

        /// <summary>R35: a row per currency in its own currency, and the rates of each other currency at each end.</summary>
        private List<PerformanceBlock> ByCurrency()
        {
            if (income.Currencies.Count == 0)
            {
                return [new PerformanceText("No fee in this period.")];
            }

            var blocks = new List<PerformanceBlock>
            {
                new PerformanceTable(
                    ["Currency", "Accrued", "Unpaid at the start", "Billed", "Collected", "Waived", "Unpaid at the end", "Brokerage", "Fees taken"],
                    income.Currencies
                        .Select(row =>
                        {
                            var places = PlacesOf(row.Currency);
                            return (IReadOnlyList<string>)
                            [
                                row.Currency,
                                In(row.Accrued, places),
                                In(row.UnpaidAtStart, places),
                                In(row.Billed, places),
                                In(row.Collected, places),
                                In(row.Waived, places),
                                In(row.UnpaidAtEnd, places),
                                In(row.TradeFees, places),
                                In(row.Taken, places)
                            ];
                        })
                        .ToList()),
                new PerformanceText("Each row is in its own currency. Unpaid at the start, plus billed, less collected and waived, is unpaid at the end.")
            };

            var others = income.Currencies.Where(row => row.Currency != Currency).ToList();
            if (others.Count > 0)
            {
                blocks.Add(new PerformanceText("Exchange rates at the start and at the end", Heading: true));
                blocks.Add(new PerformanceTable(
                    ["Day", "Currency", "Rate", "Rate date", "Source"],
                    others
                        .SelectMany(row => new[] { (Day: Opening, row.Currency, Rate: row.StartRate), (Day: income.To, row.Currency, Rate: row.EndRate) })
                        .Select(line => (IReadOnlyList<string>)
                        [
                            Day(line.Day),
                            line.Currency,
                            line.Rate.Status switch
                            {
                                FoldLineStatus.NoRate => "not converted (no exchange rate)",
                                FoldLineStatus.StaleRate => "not converted (exchange rate too old)",
                                _ => line.Rate.Fx is { } fx ? Plain(fx.Rate) : ""
                            },
                            line.Rate.Fx is { } rate ? Day(rate.AsOfDate) : "",
                            line.Rate.Fx?.Source ?? ""
                        ])
                        .ToList()));
            }

            return blocks;
        }

        /// <summary>R36, R33 c: the charges by billing month, each in its own currency.</summary>
        private List<PerformanceBlock> Charges()
        {
            if (income.Charges.Count == 0)
            {
                return [new PerformanceText("No advisory fee charge is for a month of this period.")];
            }

            return
            [
                new PerformanceTable(
                    ["Month", "Currency", "Charges", "Billed", "Collected", "Waived", "Unpaid"],
                    income.Charges
                        .Select(row =>
                        {
                            var places = PlacesOf(row.Currency);
                            return (IReadOnlyList<string>)
                            [
                                row.Month,
                                row.Currency,
                                Whole(row.Count),
                                In(row.Billed, places),
                                In(row.Collected, places),
                                In(row.Waived, places),
                                In(row.Unpaid, places)
                            ];
                        })
                        .ToList()),
                new PerformanceText(
                    $"As the charges were at {Instant(readAt)}: a charge that was collected or waived after {Day(income.To)} is shown as collected or waived. A charge counts in the month its days end in. Each row is in its own currency.")
            ];
        }

        private int PlacesOf(string currency) =>
            names.DecimalPlaces.TryGetValue(currency, out var places) ? places : 2;

        /// <summary>R31: an amount in the reporting currency, grouped, rounded away from zero to its decimal places, with
        /// no code.</summary>
        private string Amount(decimal? value) => In(value, PlacesOf(Currency));

        /// <summary>R34: a line printed with a minus sign.</summary>
        private string Minus(decimal? value) => value is { } amount && amount != 0m ? Amount(-amount) : Amount(value);

        private static string In(decimal? value, int places) =>
            value is { } amount ? ReportChart.AmountText(decimal.Round(amount, places, MidpointRounding.AwayFromZero), places) : NotAvailable;
    }

    /// <summary>R31: a rate with up to 8 decimal places and no trailing zeros.</summary>
    private static string Plain(decimal value) =>
        decimal.Round(value, 8, MidpointRounding.AwayFromZero).ToString("0.########", CultureInfo.InvariantCulture);

    private static string Whole(int value) => value.ToString("N0", CultureInfo.InvariantCulture);

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Instant(DateTimeOffset instant) =>
        instant.ToUniversalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC";

    private static string Count(int count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";
}
