using System.Globalization;
using MyWealthV2.Application.Reports.CustomerPerformance;
using MyWealthV2.Application.Reports.FundUpdate;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.Reports.LimitBreach;

/// <summary>
/// Builds the content of the Limit Breach Report from what was read (docs/features/fund-limits.md R29, R30). No I/O. The one place the words
/// of the report are chosen. The rows of a material breach are in the order of regulation 96(2). It forms no figure.
/// </summary>
public static class LimitBreachReport
{
    public const string Title = "Limit Breach Report";

    private const string NotStated = "Not stated";

    public static LimitBreachReportContent Build(LimitBreachReportSources sources, DateTimeOffset madeAt)
    {
        ArgumentNullException.ThrowIfNull(sources);
        var report = new Report(sources, DateOnly.FromDateTime(madeAt.UtcDateTime));
        return new LimitBreachReportContent(
            Title, sources.FirmBlock, report.Header(), report.Sections(), sources.FirmBlock[0], $"{Title}, {sources.FundName}, {Day(sources.QuarterEnd)}");
    }

    private static string Day(DateOnly day) => day.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);

    private static string Count(int count, string noun) => $"{count.ToString(CultureInfo.InvariantCulture)} {noun}{(count == 1 ? "" : "s")}";

    private sealed class Report(LimitBreachReportSources sources, DateOnly today)
    {
        private readonly List<FundLimitBreach> _material =
            [.. sources.Breaches.Where(breach => breach.CurrentAssessment?.Outcome == LimitBreachOutcome.Material)];

        private readonly List<FundLimitBreach> _others =
            [.. sources.Breaches.Where(breach => breach.CurrentAssessment?.Outcome != LimitBreachOutcome.Material)];

        private string Firm => sources.FirmBlock[0];

        public List<string> Header() =>
        [
            $"{sources.FundName} ({sources.Symbol})", $"Scheme: {sources.SchemeName ?? NotStated}", $"For the quarter ended {Day(sources.QuarterEnd)}",
            $"Made on {Day(today)} (UTC)"
        ];

        public List<PerformanceSection> Sections() =>
        [
            new("Breaches assessed as material", Material()), new("Other breaches of a limit in the quarter", Others()),
            new("Notes", [.. Notes().Select(note => new PerformanceText(note))])
        ];

        private List<PerformanceBlock> Material()
        {
            var number = _material.Count switch { 0 => "no breach", 1 => "1 breach", var count => $"{count.ToString(CultureInfo.InvariantCulture)} breaches" };
            List<PerformanceBlock> blocks =
            [
                new PerformanceText(
                    $"{Firm} assessed {number} of a limit of the investment policy of {sources.FundName}, on days of the quarter ended {Day(sources.QuarterEnd)}, as material.")
            ];
            foreach (var breach in _material)
            {
                var said = breach.CurrentAssessment!;
                blocks.Add(new PerformanceTable(["What", "Statement"], Rows(breach, said), [1f, 3f]));
                if (said.ReportedOn is { } reportedOn)
                {
                    blocks.Add(new PerformanceText($"Reported on {Day(reportedOn)}."));
                }
            }

            return blocks;
        }

        /// <summary>R29: the nine rows of regulation 96(2).</summary>
        private List<IReadOnlyList<string>> Rows(FundLimitBreach breach, FundLimitBreachAssessment said) =>
        [
            ["Date the manager became aware", Day(said.AwareOn)],
            ["Scheme and fund", $"{sources.SchemeName ?? NotStated}; {sources.FundName}"],
            ["Nature and cause", $"{Ended(Words(breach))} {said.Cause}"],
            [
                $"Net asset value on {Day(breach.FirstDay)}",
                $"{(breach.NetAssetValueOnFirstDay is { } value ? $"{Money(value)} {sources.Currency}" : "Not available")}\nScheme as a whole: not held"
            ],
            ["Why the breach is material", said.Reason],
            [
                "First occurred and how long",
                breach.Status == LimitBreachStatus.Open
                    ? $"{Day(breach.FirstDay)}; not corrected when this report was made"
                    : $"{Day(breach.FirstDay)}; continued for {Count(breach.Days(today)!.Value, "day")}, to {Day(breach.LastDay!.Value)}"
            ],
            ["Steps to correct", said.CorrectionSteps ?? NotStated],
            ["Steps against a recurrence", said.PreventionSteps ?? NotStated],
            ["Time frame for steps not yet taken", said.Timeframe ?? NotStated]
        ];

        private List<PerformanceBlock> Others() => _others.Count == 0
            ? [new PerformanceText("None")]
            :
            [
                new PerformanceTable(
                    ["Limit", "First day", "Last day", "Days", "Assessment"],
                    [
                        .. _others.Select(breach => (IReadOnlyList<string>)
                        [
                            Words(breach), Day(breach.FirstDay), breach.Status == LimitBreachStatus.Open ? "Open" : Day(breach.LastDay!.Value),
                            breach.Days(today)!.Value.ToString(CultureInfo.InvariantCulture),
                            breach.CurrentAssessment is { } said ? $"Not material: {said.Reason}" : "Not assessed"
                        ])
                    ],
                    [4f, 1.4f, 1.4f, 0.7f, 3f])
            ];

        /// <summary>A text with a full stop at its end; one that a person wrote may have its own.</summary>
        private static string Ended(string text) => text[^1] is '.' or '!' or '?' ? text : $"{text}.";

        /// <summary>R29: the words of a limit.</summary>
        private static string Words(FundLimitBreach breach) => breach.Source == LimitBreachSource.Recorded
            ? $"{breach.Title} (recorded): {breach.Description}"
            : $"{FundUpdateReport.TypeWords((FundAssetType)breach.Category!.Value)}: {Percent(breach.FirstMeasured)} of the assets on {Day(breach.FirstDay)}, "
              + $"{(breach.FirstMeasured > breach.Max ? "above" : "below")} the range of {breach.Min}% to {breach.Max}%; furthest from the range at {Percent(breach.PeakMeasured)}";

        private IEnumerable<string> Notes()
        {
            var (fund, notAssessed) = (sources.FundName, sources.Breaches.Count(breach => breach.CurrentAssessment is null));
            yield return $"The ranges of {fund} are checked for each day against the value of its assets that was stored for that day. A day is checked two days after it at the earliest.";
            yield return "Periods are counted in calendar days.";
            if (_material.Count > 0)
            {
                yield return "The system that made this document does not hold the net asset value of the scheme as a whole.";
            }

            if (sources.Breaches.Any(breach => breach.Source == LimitBreachSource.Recorded))
            {
                yield return $"A breach marked \"recorded\" was entered by {Firm}. The system did not measure it.";
            }

            if (notAssessed > 0)
            {
                yield return notAssessed == 1
                    ? "1 breach of the quarter has no assessment yet."
                    : $"{notAssessed.ToString(CultureInfo.InvariantCulture)} breaches of the quarter have no assessment yet.";
            }

            if (sources.DaysNotChecked > 0)
            {
                yield return $"On {Count(sources.DaysNotChecked, "day")} of the quarter a range could not be checked, because the value of the fund left an asset out.";
            }

            if (!sources.HasRanges)
            {
                yield return $"{Firm} stated no range for {fund} in the quarter. Nothing was measured.";
            }

            if (sources.HasTaxSettings)
            {
                yield return $"This report is about the limits of the investment policy of {fund}. What a portfolio investment entity (PIE) must meet is not part of it.";
            }
        }

        private static string Money(decimal value) => value.ToString("#,##0.00", CultureInfo.InvariantCulture);

        private static string Percent(decimal? value) => $"{value!.Value.ToString("0.00", CultureInfo.InvariantCulture)}%";
    }
}
