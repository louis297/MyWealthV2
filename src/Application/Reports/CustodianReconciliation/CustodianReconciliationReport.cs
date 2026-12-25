using System.Globalization;
using MyWealthV2.Application.CustodianReconciliations;
using MyWealthV2.Application.Reports.CustomerPerformance;

namespace MyWealthV2.Application.Reports.CustodianReconciliation;

/// <summary>
/// The content of the Custodian Reconciliation Report from one stored run (docs/features/custodian-reconciliation-report.md
/// R10–R15). No I/O. The one place the words of the report are chosen. Every quantity, count and time is a field of the
/// run item: the report adds nothing up and compares nothing but the two days of R12.
/// </summary>
public static class CustodianReconciliationReport
{
    public const string Title = "Custodian Reconciliation Report";

    private static readonly string[] Columns =
    [
        "Symbol", "Instrument", "At the custodian", "On the platform", "Difference", "Arrived, not processed", "Trades not settled",
        "In suspense", "Delivered, not booked", "Not explained"
    ];

    public static CustodianReconciliationContent Build(
        CustodianReconciliationDto run, string tenantName, CustodianReconciliationBinding snapshot, DateTimeOffset generatedAt)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(snapshot);
        var report = new Report(run, tenantName, generatedAt);
        return new CustodianReconciliationContent(
            Title,
            report.Header(),
            report.NotOfTheDay(snapshot),
            report.Sections(),
            tenantName,
            $"{Title}, {run.CustodianAccount.AccountNumber}, run of {Instant(run.RanAt)}");
    }

    private sealed class Report(CustodianReconciliationDto run, string tenantName, DateTimeOffset generatedAt)
    {
        private bool NoPositions => run.Status == "NoPositions";

        /// <summary>R11.</summary>
        public List<string> Header()
        {
            var account = run.CustodianAccount;
            var header = new List<string> { $"Tenant: {tenantName}" };
            if (run.ManagedFundName is { } fund)
                header.Add($"Managed fund: {fund}");

            header.AddRange(
            [
                $"{(run.FundSafekeepingAccount is null ? "Safekeeping account" : "Fund safekeeping account")}: {account.CustodianName}, {account.AccountName}, {account.AccountNumber}, {account.Currency}"
                + (account.IsActive ? "" : " (inactive)"),
                $"Run: {Instant(run.RanAt)}, by {(run.Trigger == "Scheduled" || run.RanBy is null ? "the daily run" : run.RanBy.Name)}",
                $"Run id: {run.Id}",
                $"Status: {Status()}"
            ]);
            if (!NoPositions && run.PositionsAt is { } positionsAt)
                header.Add($"Positions as at: {Instant(positionsAt)}");

            header.Add($"Generated: {Instant(generatedAt)}");
            header.Add("A quantity is a number of units of an instrument. Nothing on this report is an amount of money. Times are UTC.");
            return header;
        }

        /// <summary>R12: the newest run, printed on a later UTC day than its own.</summary>
        public string? NotOfTheDay(CustodianReconciliationBinding snapshot)
        {
            var generatedOn = DateOnly.FromDateTime(generatedAt.UtcDateTime);
            return snapshot.ReconciliationId is null && DateOnly.FromDateTime(run.RanAt.UtcDateTime) < generatedOn
                ? $"No reconciliation of this account was run on {Day(generatedOn)}. This is the newest run."
                : null;
        }

        public List<PerformanceSection> Sections()
        {
            var sections = new List<PerformanceSection> { new("1. Summary", Summary()) };
            if (!NoPositions)
            {
                sections.Add(new("2. Breaks", Lines("Break", 10)));
                sections.Add(new("3. Timing differences", Lines("Timing", 7)));
                sections.Add(new("4. Agreed", Lines("Agreed", 4,
                    "The custodian and the platform hold the same quantity of each of these instruments.")));
            }

            sections.Add(new("5. What to know about this report", WhatToKnow()));
            return sections;
        }

        /// <summary>R15 (a): the accounts the platform side adds up: those of the run's pool (managed-funds R33).</summary>
        private string Holders() =>
            run.ManagedFundName is { } fund ? $"the account of the managed fund {fund}" : "every account held on the platform";

        private string Status() => run.Status switch
        {
            "NoPositions" => "No positions yet",
            "Breaks" => run.BreakCount == 1 ? "1 break" : $"{run.BreakCount} breaks",
            _ => "Agreed"
        };

        /// <summary>R13.</summary>
        private List<PerformanceBlock> Summary()
        {
            var blocks = new List<PerformanceBlock>();
            if (NoPositions)
                blocks.Add(new PerformanceText("The custodian's positions of this account have never been read, so nothing was compared."));

            blocks.Add(new PerformanceTable(
                ["", "Value"],
                [
                    ["Instruments with a break", Whole(run.BreakCount)],
                    ["Instruments with a timing difference", Whole(run.TimingCount)],
                    ["Instruments that agree", Whole(run.AgreedCount)],
                    ["In-kind transfers sent to the custodian and not completed", Whole(run.TransfersInFlight)],
                    ["Trades booked and not delivered by the custodian", Whole(run.FillsNotDelivered)],
                    ["Custodian feed", Feed(run.Feed)]
                ]));
            return blocks;
        }

        /// <summary>R14: the lines of one class in their stored order, with the first <paramref name="columns"/> columns.</summary>
        private List<PerformanceBlock> Lines(string lineClass, int columns, string? sentence = null)
        {
            var lines = run.Lines.Where(line => line.Class == lineClass).ToList();
            if (lines.Count == 0)
                return [new PerformanceText("None.")];

            var blocks = new List<PerformanceBlock>();
            if (sentence is not null)
                blocks.Add(new PerformanceText(sentence));

            blocks.Add(new PerformanceTable(
                Columns.Take(columns).ToList(),
                lines.Select(line => (IReadOnlyList<string>)Cells(line).Take(columns).ToList()).ToList()));
            return blocks;
        }

        /// <summary>R15 (a)–(f).</summary>
        private List<PerformanceBlock> WhatToKnow()
        {
            var platform =
                $"On the platform is the quantity of each instrument quoted in {run.CustodianAccount.Currency} on {Holders()}, at {Instant(run.RanAt)}. Accounts held elsewhere are not counted.";
            var a = NoPositions || run.PositionsAt is not { } positionsAt
                ? platform
                : $"At the custodian is the position the custodian reported for this account, for the movements the platform had stored at {Instant(positionsAt)}. {platform}";
            return
            [
                new PerformanceText(a),
                new PerformanceText(
                    "Difference is the custodian's quantity less the platform's. Each column after it is the part of the difference that has that cause, and the parts add up to the difference."),
                new PerformanceText(
                    "Arrived, not processed: movements the custodian reported that the platform had not processed yet. Trades not settled: trades booked on the platform that the custodian had not delivered yet. In suspense: movements the platform could not match, which wait for a decision. Delivered, not booked: deliveries of trades the platform could not book. Not explained: what is left."),
                new PerformanceText(
                    "An instrument is a break when a quantity is in suspense, delivered and not booked, or not explained. With only the first two causes it is a timing difference, which clears by itself."),
                new PerformanceText(
                    "A stored reconciliation is never changed. A break is put right by its cause, and the next reconciliation shows the result."),
                new PerformanceText(
                    "This report is the platform's own record of one reconciliation. It is not a report under a regulation and it is not an assurance report. It does not say that the custodian's own records are right.")
            ];
        }
    }

    /// <summary>R14, R10: the three quantities always, a component of 0 as an empty cell.</summary>
    private static string[] Cells(CustodianReconciliationLineDto line) =>
    [
        line.Symbol,
        line.Instrument?.Name ?? "Not in your catalog",
        Quantity(line.CustodianQuantity),
        Quantity(line.PlatformQuantity),
        Quantity(line.Difference),
        Component(line.NotProcessed),
        Component(line.UnsettledTrades),
        Component(line.Suspense),
        Component(line.UnbookedFills),
        Component(line.Unexplained)
    ];

    /// <summary>R13: the feed as the run stored it.</summary>
    private static string Feed(CustodianReconciliationFeedDto feed)
    {
        if (feed.LastFailedAt is { } failedAt && (feed.LastSucceededAt is not { } before || failedAt > before))
            return feed.LastFailure is { } failure ? $"Failing since {Instant(failedAt)}: {FailureLabel(failure)}" : $"Failing since {Instant(failedAt)}";

        return feed.LastSucceededAt is { } succeededAt ? $"Read {Instant(succeededAt)}" : "Never read";
    }

    private static string FailureLabel(string failure) => failure switch
    {
        "Unreachable" => "Custodian not reachable",
        "Timeout" => "Custodian did not answer in time",
        "Unauthorized" => "Custodian refused the key",
        "Unavailable" => "Custodian unavailable",
        "UnknownAccount" => "The custodian does not know this account",
        "BadResponse" => "Custodian answer not understood",
        "InvalidItem" => "The custodian sent an item the platform could not store",
        _ => failure
    };

    private static string Component(decimal value) => value == 0m ? "" : Quantity(value);

    /// <summary>R10: up to 8 decimal places, no trailing zeros, a minus sign below 0.</summary>
    private static string Quantity(decimal value) =>
        decimal.Round(value, 8, MidpointRounding.AwayFromZero).ToString("0.########", CultureInfo.InvariantCulture);

    private static string Whole(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Instant(DateTimeOffset instant) =>
        instant.ToUniversalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC";
}
