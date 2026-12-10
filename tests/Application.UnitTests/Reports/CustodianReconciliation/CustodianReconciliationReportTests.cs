using MyWealthV2.Application.CustodianReconciliations;
using MyWealthV2.Application.Reports.CustodianReconciliation;
using MyWealthV2.Application.Reports.CustomerPerformance;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Application.UnitTests.Reports.CustodianReconciliation.CustodianReportFixture;

namespace MyWealthV2.Application.UnitTests.Reports.CustodianReconciliation;

/// <summary>Custodian-reconciliation-report R10–R15, on the content of the report, with §1.1 as the fixture.</summary>
public class CustodianReconciliationReportTests
{
    internal static readonly string[] SectionTitles =
        ["1. Summary", "2. Breaks", "3. Timing differences", "4. Agreed", "5. What to know about this report"];

    internal static readonly string[] BreakColumns =
    [
        "Symbol", "Instrument", "At the custodian", "On the platform", "Difference", "Arrived, not processed", "Trades not settled",
        "In suspense", "Delivered, not booked", "Not explained"
    ];

    private const string Units =
        "A quantity is a number of units of an instrument. Nothing on this report is an amount of money. Times are UTC.";

    private static PerformanceSection Section(CustodianReconciliationContent content, string title)
    {
        content.Sections.Select(section => section.Title).ShouldContain(title);
        return content.Sections.Single(section => section.Title == title);
    }

    private static List<string> Texts(PerformanceSection section) =>
        section.Blocks.OfType<PerformanceText>().Select(text => text.Text).ToList();

    private static PerformanceTable Table(PerformanceSection section) => section.Blocks.OfType<PerformanceTable>().Single();

    private static string[] Row(params string[] cells) => cells;

    [Test]
    public void TheHeaderAndTheFooter_OfTheExample_AreThoseOfTheSpec()
    {
        var content = Build();

        content.Title.ShouldBe("Custodian Reconciliation Report");
        content.Header.ShouldBe(
        [
            "Tenant: Demo Advisory",
            "Safekeeping account: Simulator Custody, Demo Advisory Nominees, SIM-DEMO-CUSTODY-USD, USD",
            "Run: 2026-11-24 02:00 UTC, by Avery Admin",
            $"Run id: {RunId}",
            "Status: 1 break",
            "Positions as at: 2026-11-24 01:59 UTC",
            "Generated: 2026-11-24 02:05 UTC",
            Units
        ]);
        content.TenantName.ShouldBe("Demo Advisory");
        content.FooterTitle.ShouldBe("Custodian Reconciliation Report, SIM-DEMO-CUSTODY-USD, run of 2026-11-24 02:00 UTC");
        content.Sections.Select(section => section.Title).ShouldBe(SectionTitles);
    }

    [Test]
    public void TheHeader_NamesTheDailyRun_AnInactiveAccount_AndEachStatus()
    {
        var daily = Build(With(Example, trigger: "Scheduled"));
        daily.Header.Count.ShouldBe(8);
        var inactive = Build(With(Example, account: Account with { IsActive = false }));
        var breaks = Build(With(Example, breakCount: 3));
        var agreed = Build(With(Example, status: "Agreed", breakCount: 0));
        var none = Build(NoPositions);

        daily.Header[2].ShouldBe("Run: 2026-11-24 02:00 UTC, by the daily run");
        inactive.Header[1].ShouldBe("Safekeeping account: Simulator Custody, Demo Advisory Nominees, SIM-DEMO-CUSTODY-USD, USD (inactive)");
        breaks.Header[4].ShouldBe("Status: 3 breaks");
        agreed.Header[4].ShouldBe("Status: Agreed");
        none.Header[4].ShouldBe("Status: No positions yet");
        none.Header.ShouldNotContain(line => line.StartsWith("Positions as at", StringComparison.Ordinal));
        none.Header[5].ShouldBe("Generated: 2026-11-24 02:05 UTC");
    }

    /// <summary>R12: only when no run was named and the run is of a day before the day of generation.</summary>
    [Test]
    public void TheLineOfARunNotOfTheDay_IsThereOnlyForTheNewestRunOfAnEarlierDay()
    {
        var nextDay = new DateTimeOffset(2026, 11, 25, 0, 30, 0, TimeSpan.Zero);

        Build(generatedAt: nextDay).NotOfTheDay
            .ShouldBe("No reconciliation of this account was run on 2026-11-25. This is the newest run.");
        Build().NotOfTheDay.ShouldBeNull();
        Build(generatedAt: new DateTimeOffset(2026, 11, 24, 23, 59, 0, TimeSpan.Zero)).NotOfTheDay.ShouldBeNull();
        Build(snapshot: Named, generatedAt: nextDay).NotOfTheDay.ShouldBeNull();
    }

    [Test]
    public void TheSummary_HasTheSixLinesOfTheRun()
    {
        var table = Table(Section(Build(), "1. Summary"));

        table.Rows.ShouldBe(
        [
            Row("Instruments with a break", "1"),
            Row("Instruments with a timing difference", "1"),
            Row("Instruments that agree", "1"),
            Row("In-kind transfers sent to the custodian and not completed", "0"),
            Row("Trades booked and not delivered by the custodian", "1"),
            Row("Custodian feed", "Read 2026-11-24 01:59 UTC")
        ]);
    }

    [TestCase(null, null, null, "Never read")]
    [TestCase("2026-11-24T01:59:00Z", "2026-11-23T01:00:00Z", "Timeout", "Read 2026-11-24 01:59 UTC")]
    [TestCase(null, "2026-11-24T01:30:00Z", "Unreachable", "Failing since 2026-11-24 01:30 UTC: Custodian not reachable")]
    [TestCase("2026-11-23T01:59:00Z", "2026-11-24T01:30:00Z", "Timeout", "Failing since 2026-11-24 01:30 UTC: Custodian did not answer in time")]
    [TestCase(null, "2026-11-24T01:30:00Z", "Unauthorized", "Failing since 2026-11-24 01:30 UTC: Custodian refused the key")]
    [TestCase(null, "2026-11-24T01:30:00Z", "Unavailable", "Failing since 2026-11-24 01:30 UTC: Custodian unavailable")]
    [TestCase(null, "2026-11-24T01:30:00Z", "UnknownAccount", "Failing since 2026-11-24 01:30 UTC: The custodian does not know this account")]
    [TestCase(null, "2026-11-24T01:30:00Z", "BadResponse", "Failing since 2026-11-24 01:30 UTC: Custodian answer not understood")]
    [TestCase(null, "2026-11-24T01:30:00Z", "InvalidItem", "Failing since 2026-11-24 01:30 UTC: The custodian sent an item the platform could not store")]
    public void TheFeedLine_HasEachForm(string? succeeded, string? failed, string? failure, string expected)
    {
        var feed = new CustodianReconciliationFeedDto(
            succeeded is null ? null : DateTimeOffset.Parse(succeeded, System.Globalization.CultureInfo.InvariantCulture),
            failed is null ? null : DateTimeOffset.Parse(failed, System.Globalization.CultureInfo.InvariantCulture),
            failure);

        Table(Section(Build(With(Example, feed: feed)), "1. Summary")).Rows[^1].ShouldBe(Row("Custodian feed", expected));
    }

    [Test]
    public void EachClass_HasItsColumns_AndAComponentOf0IsAnEmptyCell()
    {
        var content = Build();

        var breaks = Table(Section(content, "2. Breaks"));
        breaks.Columns.ShouldBe(BreakColumns);
        breaks.Rows.ShouldBe([Row("VTI", "Vanguard Total Stock Market ETF", "0", "1200", "-1200", "", "", "", "", "-1200")]);

        var timing = Table(Section(content, "3. Timing differences"));
        timing.Columns.ShouldBe(BreakColumns.Take(7));
        timing.Rows.ShouldBe([Row("BETA.SIM", "Beta Simulated", "50", "60", "-10", "", "-10")]);

        var agreed = Section(content, "4. Agreed");
        Texts(agreed).ShouldBe(["The custodian and the platform hold the same quantity of each of these instruments."]);
        Table(agreed).Columns.ShouldBe(BreakColumns.Take(4));
        Table(agreed).Rows.ShouldBe([Row("ACME.SIM", "Acme Simulated", "100", "100")]);
    }

    [Test]
    public void EveryLine_IsPrintedInItsStoredOrder()
    {
        var lines = Enumerable.Range(1, 120)
            .Select(i => Line($"S{i:000}", $"Stock {i}", 0m, i, "Break", unexplained: -i))
            .ToList();

        var rows = Table(Section(Build(With(Example, lines: lines)), "2. Breaks")).Rows;

        rows.Select(row => row[0]).ShouldBe(lines.Select(line => line.Symbol));
    }

    [Test]
    public void ALineWithNoInstrument_SaysItIsNotInTheCatalog_AndASectionWithNoLineSaysNone()
    {
        var content = Build(With(Example, lines: [Line("OTHER", null, 3m, 0m, "Break", unexplained: 3m)]));

        Table(Section(content, "2. Breaks")).Rows.ShouldBe([Row("OTHER", "Not in your catalog", "3", "0", "3", "", "", "", "", "3")]);
        Section(content, "3. Timing differences").Blocks.ShouldBe([new PerformanceText("None.")]);
        Section(content, "4. Agreed").Blocks.ShouldBe([new PerformanceText("None.")]);
    }

    [Test]
    public void AQuantity_HasUpTo8DecimalPlaces_AndNoTrailingZeros()
    {
        var content = Build(With(Example, lines:
        [
            Line("FRAC", "Fraction", 1.123456789m, 1.10000000m, "Break", unsettledTrades: -0.5m, suspense: 0.523456789m)
        ]));

        Table(Section(content, "2. Breaks")).Rows.ShouldBe(
            [Row("FRAC", "Fraction", "1.12345679", "1.1", "0.02345679", "", "-0.5", "0.52345679", "", "")]);
    }

    [Test]
    public void ARunWithNoPositions_SaysSo_AndHasNoTablesOfLines()
    {
        var content = Build(NoPositions);

        content.Sections.Select(section => section.Title).ShouldBe(["1. Summary", "5. What to know about this report"]);
        var summary = Section(content, "1. Summary");
        summary.Blocks[0].ShouldBe(
            new PerformanceText("The custodian's positions of this account have never been read, so nothing was compared."));
        Table(summary).Rows[^1].ShouldBe(Row("Custodian feed", "Never read"));
        Texts(Section(content, "5. What to know about this report"))[0].ShouldBe(
            "On the platform is the quantity of each instrument quoted in USD on every account held on the platform, at 2026-11-24 02:00 UTC. Accounts held elsewhere are not counted.");
    }

    [Test]
    public void WhatToKnow_HasTheSixParagraphsInOrder()
    {
        Texts(Section(Build(), "5. What to know about this report")).ShouldBe(
        [
            "At the custodian is the position the custodian reported for this account, for the movements the platform had stored at 2026-11-24 01:59 UTC. On the platform is the quantity of each instrument quoted in USD on every account held on the platform, at 2026-11-24 02:00 UTC. Accounts held elsewhere are not counted.",
            "Difference is the custodian's quantity less the platform's. Each column after it is the part of the difference that has that cause, and the parts add up to the difference.",
            "Arrived, not processed: movements the custodian reported that the platform had not processed yet. Trades not settled: trades booked on the platform that the custodian had not delivered yet. In suspense: movements the platform could not match, which wait for a decision. Delivered, not booked: deliveries of trades the platform could not book. Not explained: what is left.",
            "An instrument is a break when a quantity is in suspense, delivered and not booked, or not explained. With only the first two causes it is a timing difference, which clears by itself.",
            "A stored reconciliation is never changed. A break is put right by its cause, and the next reconciliation shows the result.",
            "This report is the platform's own record of one reconciliation. It is not a report under a regulation and it is not an assurance report. It does not say that the custodian's own records are right."
        ]);
    }
}
