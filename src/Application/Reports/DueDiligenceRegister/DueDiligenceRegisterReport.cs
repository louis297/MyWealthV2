using System.Globalization;
using MyWealthV2.Application.Reports.CustomerPerformance;

namespace MyWealthV2.Application.Reports.DueDiligenceRegister;

/// <summary>Due-diligence-file-and-register R44 to R48: the words of the register. The one place they are chosen; it
/// forms no figure and compares nothing: every count and share comes from the reader. No I/O.</summary>
public static class DueDiligenceRegisterReport
{
    public const string Title = "Due Diligence Register";

    public const string None = "None.";

    private const string Question71 = "7.1, customers the firm had a business relationship with during the year";

    private const string Question75 = "7.5, types of customers at the end of the year";

    private static readonly IReadOnlyDictionary<string, string> StatusWords = new Dictionary<string, string>
    {
        ["None"] = "No due diligence record",
        ["InPreparation"] = "In preparation",
        ["Submitted"] = "Waiting for a decision",
        ["Declined"] = "Declined",
        ["Approved"] = "Approved"
    };

    private static readonly IReadOnlyDictionary<string, string> ChangeWords = new Dictionary<string, string>
    {
        ["InPreparation"] = ", change in preparation",
        ["Submitted"] = ", change waiting for a decision",
        ["Declined"] = ", change declined"
    };

    private static readonly IReadOnlyDictionary<string, string> KindWords = new Dictionary<string, string>
    {
        [RegisterYearCounts.IndividualNewZealand] = "At the end of the year: an individual with an address in New Zealand",
        [RegisterYearCounts.IndividualOverseas] = "At the end of the year: an individual with an address outside New Zealand",
        [RegisterYearCounts.EntityNewZealand] = "At the end of the year: a company or a trust with an address in New Zealand",
        [RegisterYearCounts.EntityOverseas] = "At the end of the year: a company or a trust with an address outside New Zealand",
        [RegisterYearCounts.NotKnown] = "At the end of the year: not known, with no record or no address"
    };

    public static DueDiligenceRegisterContent Build(DueDiligenceRegisterRead read)
    {
        ArgumentNullException.ThrowIfNull(read);
        var at = Time(read.At);
        return new DueDiligenceRegisterContent(
            Title,
            [
                $"Tenant: {read.TenantName}",
                $"As at: {at}",
                $"Year counted: {Day(read.From)} to {Day(read.To)}",
                $"Record keeping: {read.RecordKeeping.RetentionYears} years after the end of a business relationship. Overdue for review after {read.RecordKeeping.ReviewOverdueDays} days.",
                "Times are UTC. A day is a UTC day."
            ],
            [
                new PerformanceSection("1. The firm today", FirmToday(read.Now)),
                new PerformanceSection($"2. The year {Day(read.From)} to {Day(read.To)}", Year(read)),
                new PerformanceSection("3. Customers", Customers(read.Lines)),
                new PerformanceSection("4. What to know about this report", WhatToKnow(read, at))
            ],
            read.TenantName,
            $"Due Diligence Register, {at}");
    }

    private static string Time(DateTimeOffset instant) =>
        instant.UtcDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC";

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Count(int count) => count.ToString(CultureInfo.InvariantCulture);

    private static string[] Row(string label, int count) => [label, Count(count)];

    // R45.
    private static List<PerformanceBlock> FirmToday(RegisterNowCounts now)
    {
        var byStatus = now.ByStatus.ToDictionary(row => row.Status, row => row.Count);
        var blocks = new List<PerformanceBlock>
        {
            new PerformanceTable(
                ["", "Count"],
                [
                    Row("Customers", now.Customers),
                    .. StatusWords.Keys.Select(status => Row(StatusWords[status], byStatus.GetValueOrDefault(status))),
                    Row("Approved, with a change that is not decided", now.WithChange)
                ],
                [4, 1]),
            new PerformanceTable(
                ["", "Low", "Medium", "High"],
                new[] { "Standard", "Enhanced" }
                    .Select(level => (IReadOnlyList<string>)new[] { level }
                        .Concat(new[] { "Low", "Medium", "High" }.Select(band =>
                            Count(now.Approved.Where(cell => cell.Level == level && cell.Band == band).Sum(cell => cell.Count))))
                        .ToList())
                    .ToList(),
                [2, 1, 1, 1]),
            new PerformanceTable(
                ["", "Count"],
                [
                    Row("Due for review", now.Due),
                    Row("Overdue for review", now.Overdue),
                    Row("Approved with no next review day", now.NoNextReview),
                    Row("Approved, resting on the due diligence of another firm", now.Reliance),
                    Row("… with verification records awaited", now.RelianceRecordsAwaited),
                    Row("Restricted", now.Restricted),
                    Row("With a hit to decide", now.WithHitToDecide),
                    Row("With an open alert", now.WithOpenAlert),
                    Row("Business relationship ended", now.Ended),
                    Row("Kept past the keep-until day", now.KeptPast)
                ],
                [4, 1])
        };
        if (now.KeptPast > 0)
        {
            blocks.Add(new PerformanceText("The platform removes nothing. Whether a record is kept longer is the firm's decision."));
        }

        return blocks;
    }

    // R46.
    private static List<PerformanceBlock> Year(DueDiligenceRegisterRead read)
    {
        var year = read.Year;
        var rows = new List<IReadOnlyList<string>>
        {
            new[] { Count(year.InYear), "Customers in the year", Question71 },
            new[] { Count(year.ApprovedByTo), $"… with a due diligence record approved on or before {Day(read.To)}", Question71 },
            new[] { Count(year.AccountWithoutApproval), "… with no such record, and an account opened on or before that day", Question71 },
            new[] { Count(year.Neither), "… with neither", Question71 },
            new[] { Count(year.PoliticallyExposed), "Politically exposed person: a match or the circumstance on the record", "7.2, politically exposed persons" },
            new[] { Count(year.PersonalAssetVehicle), "A trust, or a vehicle for holding personal assets", "7.3, trusts and other vehicles for holding personal assets" },
            new[] { Count(year.Overseas), "Address outside New Zealand", "7.4, non-residents" }
        };
        rows.AddRange(year.TopCountries.Select(country =>
            (IReadOnlyList<string>)new[] { Count(country.Count), $"Address in {country.Country}", "10.2, the countries of non-resident customers" }));
        rows.AddRange(year.Kinds.Select(kind => (IReadOnlyList<string>)new[]
        {
            $"{Count(kind.Count)} ({kind.Percent.ToString("0.0", CultureInfo.InvariantCulture)}%)", KindWords[kind.Kind], Question75
        }));
        rows.Add([Count(year.Created), "Customers created in the year", "8.1, new customers"]);
        rows.Add([Count(year.Ended), "Business relationships recorded as ended in the year", ""]);
        rows.Add([Count(year.AlertsRaised), "Alerts raised in the year", ""]);
        rows.Add([Count(year.AlertsExplained), "… closed as Explained", ""]);
        rows.Add([Count(year.AlertsUnexplained), "… closed as Unexplained", ""]);
        rows.Add([Count(year.AlertsOpen), "… still Open", ""]);
        return
        [
            new PerformanceTable(["Count", "What was counted", "Helps with"], rows, [1, 4, 4]),
            new PerformanceText("These are counts of what the platform holds. The answers of the annual report are the firm's."),
            new PerformanceText("The year is counted from the day a customer was created to the day a relationship was recorded as ended. The marks are those of the records as they are today, not as they were at the end of the year."),
            new PerformanceText("Not counted: overseas government bodies, how a customer came to the firm, and anything about transactions.")
        ];
    }

    // R47.
    private static List<PerformanceBlock> Customers(IReadOnlyList<RegisterLine> lines)
    {
        if (lines.Count == 0)
        {
            return [new PerformanceText(None)];
        }

        return
        [
            new PerformanceTable(
                ["Customer", "Kind", "Adviser", "Record", "Level and rating", "Approved", "Reviewed", "Review", "Marks", "Relationship"],
                lines.Select(Customer).ToList(),
                [2.2f, 0.9f, 1.3f, 2f, 1.6f, 1.4f, 1.6f, 1.3f, 2.2f, 1.9f])
        ];
    }

    private static IReadOnlyList<string> Customer(RegisterLine line)
    {
        var customer = line.Name;
        if (line.LegalName is { } legal && !string.Equals(legal, line.Name, StringComparison.OrdinalIgnoreCase))
        {
            customer += "\n" + legal;
        }

        if (line.UserStatus == "Disabled")
        {
            customer += "\n(disabled)";
        }

        var record = StatusWords.GetValueOrDefault(line.RecordStatus, line.RecordStatus)
                     + (line.Since is { } since ? " " + Day(DateOnly.FromDateTime(since.UtcDateTime)) : string.Empty)
                     + (line.Change is { } change ? ChangeWords.GetValueOrDefault(change, $", change {change}") : string.Empty);
        var approved = line.Approved;
        var review = line.Review;
        var marks = new List<string>();
        if (line.Marks.PoliticallyExposed)
        {
            marks.Add("PEP");
        }

        if (line.Marks.PersonalAssetVehicle)
        {
            marks.Add("Trust or vehicle");
        }

        if (line.Marks.Residence == RegisterMarks.Overseas)
        {
            marks.Add($"Overseas ({line.Marks.Country})");
        }

        if (line.Restricted)
        {
            marks.Add("Restricted");
        }

        if (line.Screening.HitsToDecide > 0)
        {
            marks.Add($"Hits to decide: {Count(line.Screening.HitsToDecide)}");
        }

        if (approved is not null && !line.Screening.Screened)
        {
            marks.Add("Not screened");
        }

        if (line.OpenAlerts > 0)
        {
            marks.Add($"Open alerts: {Count(line.OpenAlerts)}");
        }

        // Due-diligence-reliance R31.
        if (line.Reliance is { } reliance)
        {
            marks.Add($"Reliance: {string.Join("; ", reliance.Firms)}");
            if (reliance.RecordsAwaited)
            {
                marks.Add("Records awaited");
            }
        }

        return
        [
            customer,
            line.HolderKind ?? string.Empty,
            line.Adviser,
            record,
            approved is null ? string.Empty : $"{approved.Level}, {approved.RiskRatingName} ({approved.RiskRatingBand})",
            approved is null ? string.Empty : Day(approved.FirstOn) + (approved.On != approved.FirstOn ? $" to {Day(approved.On)}" : string.Empty),
            review is null
                ? string.Empty
                : Day(review.LastReviewedOn) + (review.NextReviewOn is { } next ? $"; next {Day(next)}" : "; no next review day"),
            review switch
            {
                { Overdue: true, DueDays: { } days } => $"Overdue, due for {Count(days)} days",
                { Due: true, DueSince: { } dueSince } => $"Due since {Day(DateOnly.FromDateTime(dueSince.UtcDateTime))}",
                _ => string.Empty
            },
            string.Join(", ", marks),
            line.Relationship is { } relationship
                ? $"Ended {Day(relationship.EndedOn)}. Keep until {Day(relationship.KeepUntil)}"
                : string.Empty
        ];
    }

    // R48.
    private static List<PerformanceBlock> WhatToKnow(DueDiligenceRegisterRead read, string at) =>
    [
        new PerformanceText($"Each line is what the platform held about a customer at {at}. The level, the rating and the days of approval are those of the approved submission of the record."),
        new PerformanceText($"A record is due for review while it has an open review reason, and overdue when it has been due for more than {read.RecordKeeping.ReviewOverdueDays} days. Neither stops anything on an account."),
        new PerformanceText("PEP means that a person of the firm marked a screening hit as a match, or named the circumstance on the record. Trust or vehicle means that the customer is a trust, or that the record names the circumstance. Overseas is the country of the address the record holds for the customer. None of the three is a finding of the platform."),
        new PerformanceText("Reliance means that a person of the firm recorded that another firm verified the customer, or a person behind the customer. The firm approved and rated the customer itself."),
        new PerformanceText("Keep until is the day through which the firm keeps the records of a customer whose relationship it recorded as ended, under its own setting. The platform removes nothing on that day."),
        new PerformanceText("This report names every customer of the firm. It is the firm's own record. It does not say that the firm has met a requirement of the law.")
    ];
}
