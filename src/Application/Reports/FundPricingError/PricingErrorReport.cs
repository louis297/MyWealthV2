using System.Globalization;
using MyWealthV2.Application.Reports.Charts;
using MyWealthV2.Application.Reports.CustomerPerformance;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.Reports.FundPricingError;

/// <summary>
/// Builds the content of the Pricing Error Report from what was read (docs/features/fund-pricing-errors.md R40). No I/O. The one place
/// the words of the report are chosen. The first seven sections are in the order of regulation 98(1). It adds up the stored lines and
/// works out no other figure.
/// </summary>
public static class PricingErrorReport
{
    public const string Title = "Pricing Error Report";

    private const string NotStated = "Not stated yet.";

    public static PricingErrorReportContent Build(PricingErrorReportSources sources, DateTimeOffset generatedAt)
    {
        ArgumentNullException.ThrowIfNull(sources);
        var report = new Report(sources);
        return new PricingErrorReportContent(
            Title, sources.FirmBlock, report.Header(generatedAt), report.Sections(), sources.FirmBlock[0],
            $"{Title}, {sources.FundName}, {Day(report.FirstDay)}{(report.LastDay == report.FirstDay ? "" : $" to {Day(report.LastDay)}")}",
            report.CheckFailure());
    }

    private sealed class Report(PricingErrorReportSources sources)
    {
        private bool IsApplied => sources.Status == PricingErrorStatus.Applied;

        public DateOnly FirstDay => sources.Days.Min(day => day.Date);

        public DateOnly LastDay => sources.Days.Max(day => day.Date);

        public List<string> Header(DateTimeOffset generatedAt) =>
        [
            $"Fund: {sources.FundName} ({sources.Symbol}), {sources.Currency}",
            $"Supervisor: {sources.SupervisorName ?? "none is recorded for the fund"}",
            $"Status: {sources.Status}{(IsApplied ? sources.Settled ? ", settled" : ", not settled" : "")}",
            $"Generated: {generatedAt.ToUniversalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} (UTC)"
        ];

        public List<PerformanceSection> Sections() =>
        [
            new("1. The fund", [
                new PerformanceText($"{sources.FundName} ({sources.Symbol}), a managed fund of {sources.FirmBlock[0]}.")
            ]),
            new("2. The nature and the cause", [new PerformanceText(sources.Cause)]),
            new("3. The size", Size()),
            new("4. Who was affected", Affected()),
            new("5. The dates", [new PerformanceTable(["What", "When"], Dates(), [1f, 2f])]),
            new("6. What was done, or will be", Done()),
            new("7. What was done so that it does not happen again", [new PerformanceText(sources.PreventionSteps ?? NotStated)]),
            new("8. What to know about these figures", [
                new PerformanceText("The published prices are not changed. A correct price is worked out from the net asset value that the firm stated for the day."),
                new PerformanceText("A difference is measured at the correct price of the day of the deal. No interest is added."),
                new PerformanceText("A unit holder who got too much keeps it. The firm pays that amount into the fund."),
                new PerformanceText("Dates are UTC dates, and days are calendar days."),
                new PerformanceText("Whether an error is material is decided by the firm. The threshold is a setting of the fund.")
            ])
        ];

        /// <summary>R40: what the lines add up to is what the error stored for its fund and its firm.</summary>
        public string? CheckFailure()
        {
            var failed = new List<string>();
            if (sources.Lines.Where(line => line.Position == CompensationPosition.Advantaged).Sum(line => -line.Loss) != sources.FundLoss)
            {
                failed.Add("what the fund lost");
            }

            if (sources.Days.Sum(day => day.ManagementFeeExcess) != sources.ManagementFeeExcess)
            {
                failed.Add("the management fee on value that was not there");
            }

            if (PricingErrorRules.FirmPayment(sources.FundLoss, sources.ManagementFeeExcess, sources.CurrencyDecimalPlaces) != sources.FirmPaymentAmount)
            {
                failed.Add("the payment of the firm");
            }

            return failed.Count == 0 ? null : $"The figures of this report do not add up: {string.Join("; ", failed)}.";
        }

        private List<PerformanceBlock> Size()
        {
            var days = sources.Days.OrderBy(day => day.Date).ToList();
            return
            [
                new PerformanceTable(
                    [
                        "Pricing day", "Published price", "Correct price", "Difference, of the correct price", "Net asset value used",
                        "Correct net asset value", "Threshold of the fund", "Reaches the threshold"
                    ],
                    days.Select(day => (IReadOnlyList<string>)
                    [
                        Day(day.Date), UnitText.Price(day.PublishedPrice, day.PriceDecimals), UnitText.Price(day.CorrectPrice, day.PriceDecimals),
                        Percent(day.ErrorPercent), Money(day.PricedNetAssetValue), Money(day.CorrectNetAssetValue), Percent(day.ThresholdPercent),
                        day.ReachesThreshold ? "Yes" : "No"
                    ]).ToList()),
                new PerformanceText($"The largest difference is {Percent(days.MaxBy(day => Math.Abs(day.ErrorPercent))!.ErrorPercent)} of the correct price. It is above 0 when the published price was too high.")
            ];
        }

        private List<PerformanceBlock> Affected() =>
        [
            new PerformanceText($"{Count(sources.InstructionCount, "instruction")} to buy or to redeem units {(sources.InstructionCount == 1 ? "was" : "were")} dealt at these prices."),
            // Fund-tax R33: only an error on a day on which the tax of a quarter was applied has any.
            .. sources.TaxEntryCount == 0
                ? Array.Empty<PerformanceBlock>()
                : [new PerformanceText($"{Count(sources.TaxEntryCount, "account")} had units cancelled for tax, or issued for a tax credit, at these prices.")],
            new PerformanceTable(["Who", "Accounts", "Customers"], [
                .. Group("Got too little", CompensationPosition.Disadvantaged), .. Group("Got too much", CompensationPosition.Advantaged)
            ], [3f, 1f, 1f]),
            new PerformanceText("The fund has one class of units.")
        ];

        private IEnumerable<IReadOnlyList<string>> Group(string label, CompensationPosition position)
        {
            var lines = sources.Lines.Where(line => line.Position == position).ToList();
            yield return Row(label, lines);
            yield return Row($"{label}, and hold units of the fund now", lines.Where(line => line.HoldsUnits));
            yield return Row($"{label}, and hold no unit of the fund now", lines.Where(line => !line.HoldsUnits));

            static IReadOnlyList<string> Row(string label, IEnumerable<PricingErrorReportLine> lines)
            {
                var all = lines.ToList();
                return [label, Number(all.Count), Number(all.Select(line => line.CustomerId).Distinct().Count())];
            }
        }

        private List<IReadOnlyList<string>> Dates()
        {
            var rows = new List<IReadOnlyList<string>>
            {
                new[] { "First day of the error", Day(FirstDay) },
                new[] { "Last day of the error", Day(LastDay) },
                new[] { "Found on", Day(sources.FoundOn) },
                new[] { "From the first day to the day it was found", Count(sources.FoundOn.DayNumber - FirstDay.DayNumber, "day") },
                new[] { "Cause put right on", sources.CorrectedOn is { } corrected ? Day(corrected) : NotStated },
                new[] { "Outcome proposed", $"{Day(sources.Proposed.At)} by {sources.Proposed.Person}: {Outcome}. {sources.OutcomeReason}" },
                new[] { "Outcome approved", sources.Approved is { } approved ? $"{Day(approved.At)} by {approved.Person}" : "Not approved yet." }
            };
            return rows;
        }

        private string Outcome => sources.Outcome == PricingErrorOutcome.Material ? "Material" : "Not material";

        private List<PerformanceBlock> Done()
        {
            var blocks = new List<PerformanceBlock>();
            if (Sentence() is { } sentence)
            {
                blocks.Add(new PerformanceText(sentence));
            }

            var owed = sources.Lines.Where(line => line.Position == CompensationPosition.Disadvantaged && !line.BelowMinimum).ToList();
            var below = sources.Lines.Where(line => line.BelowMinimum).ToList();
            var rows = new List<IReadOnlyList<string>>
            {
                new[] { "Owed to those who got too little", Number(owed.Count), Money(owed.Sum(line => line.Loss)), "" }
            };
            if (IsApplied)
            {
                // A remedy that no account got has no day it was done.
                string On(List<PricingErrorReportLine> lines) => lines.Count == 0 ? "" : $"On {Day(sources.AppliedAt!.Value)}";
                List<PricingErrorReportLine> With(CompensationRemedy remedy) => owed.Where(line => line.Remedy == remedy).ToList();
                var units = With(CompensationRemedy.Units);
                rows.Add(["Units issued", Number(units.Count), $"{UnitText.Units(units.Sum(line => line.Units!.Value), sources.UnitDecimals)} units", On(units)]);
                rows.Add(MoneyRow("Money paid into accounts", With(CompensationRemedy.Payment)));
                rows.Add(MoneyRow("Money to pay outside the platform", With(CompensationRemedy.OutsidePlatform)));

                IReadOnlyList<string> MoneyRow(string label, List<PricingErrorReportLine> lines) =>
                    [label, Number(lines.Count), Money(lines.Sum(line => line.Amount!.Value)), On(lines)];
            }

            rows.Add([
                "Below the least compensation, not paid", Number(below.Count), Money(below.Sum(line => line.Loss)),
                $"The least compensation is {Money(sources.MinimumCompensationAmount)}"
            ]);
            rows.Add(["What the fund lost", "", Money(sources.FundLoss), ""]);
            rows.Add([
                "Management fee on value that was not there", "",
                $"{sources.ManagementFeeExcess.ToString("#,0.00000000", CultureInfo.InvariantCulture)} {sources.Currency}", ""
            ]);
            rows.Add(["Payment of the firm into the fund", "", Money(sources.FirmPaymentAmount), FirmPayment()]);
            blocks.Add(new PerformanceTable(["What", "Accounts", "Amount", "Note"], rows, [2.4f, 0.8f, 1.4f, 2.4f]));
            return blocks;
        }

        private string? Sentence() => sources.Status switch
        {
            PricingErrorStatus.NotMaterial => "Two people of the firm decided that this error is not material. Nothing was issued or paid.",
            PricingErrorStatus.Approved => "The compensation is approved and not applied yet.",
            PricingErrorStatus.Applied => null,
            _ => "The outcome is proposed and not approved yet."
        };

        private string FirmPayment() => sources switch
        {
            { Status: PricingErrorStatus.NotMaterial } => "Not due: the error is not material.",
            { FirmPaymentAmount: 0m } => "Nothing to pay.",
            { FirmPaymentStatus: FirmPaymentStatus.Received, FirmPaymentReceivedAt: { } at } =>
                $"Reference {sources.FirmPaymentReference}. Received on {Day(at)}.",
            _ => $"Reference {sources.FirmPaymentReference}. Not received yet."
        };

        private string Money(decimal value) => $"{ReportChart.AmountText(value, sources.CurrencyDecimalPlaces)} {sources.Currency}";
    }

    private static string Percent(decimal value) => $"{value.ToString("0.00", CultureInfo.InvariantCulture)}%";

    private static string Number(int value) => value.ToString("#,0", CultureInfo.InvariantCulture);

    private static string Count(int value, string noun) => $"{Number(value)} {noun}{(value == 1 ? "" : "s")}";

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Day(DateTimeOffset instant) => Day(DateOnly.FromDateTime(instant.UtcDateTime));
}
