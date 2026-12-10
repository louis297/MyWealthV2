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
        return new FeeIncomeContent(Title, report.Header(), report.Sections(), report.Status, names.TenantName, income.From, income.To, null);
    }

    private sealed class Report(FeeIncomeRead income, FeeIncomeNames names, DateTimeOffset generatedAt, DateTimeOffset readAt)
    {
        private string Currency => income.ReportingCurrency;

        private FeeIncomeAmounts Amounts => income.Amounts;

        private DateOnly Opening => income.From.AddDays(-1);

        private bool AnAmountIsMissing =>
            new[]
            {
                Amounts.Accrued, Amounts.UnpaidAtStart, Amounts.Billed, Amounts.Collected, Amounts.Waived, Amounts.UnpaidAtEnd,
                Amounts.TradeFees, Amounts.Taken
            }.Any(amount => amount is null);

        /// <summary>R31: Incomplete when an amount of the firm is not given or an account is not accrued through the last day.</summary>
        public FeeIncomeReportStatus Status =>
            AnAmountIsMissing || income.NotAccruedAccounts > 0 ? FeeIncomeReportStatus.Incomplete : FeeIncomeReportStatus.Complete;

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
            new("4. By adviser", []),
            new("5. By customer", []),
            new($"6. Fees taken to {Day(income.To)}", []),
            new("7. What to know about these figures", [])
        ];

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
