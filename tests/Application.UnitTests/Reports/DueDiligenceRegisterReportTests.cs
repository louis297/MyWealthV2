using MyWealthV2.Application.Reports.CustomerPerformance;
using MyWealthV2.Application.Reports.DueDiligenceRegister;
using MyWealthV2.Domain.DueDiligence;
using NUnit.Framework;
using Shouldly;
using UglyToad.PdfPig;

namespace MyWealthV2.Application.UnitTests.Reports;

/// <summary>Due-diligence-file-and-register R44 to R48: the words of the Due Diligence Register, on the content records.</summary>
public class DueDiligenceRegisterReportTests
{
    private static readonly DateTimeOffset At = new(2027, 7, 1, 2, 0, 0, TimeSpan.Zero);

    private static RegisterLine Line(
        string name,
        string status = "Approved",
        string? change = null,
        RegisterApproved? approved = null,
        RegisterReview? review = null,
        RegisterMarks? marks = null,
        RegisterScreening? screening = null,
        bool restricted = false,
        int openAlerts = 0,
        RegisterRelationship? relationship = null,
        string userStatus = "Active",
        string? legalName = null,
        string? holderKind = "Individual",
        RegisterReliance? reliance = null) =>
        new(
            Guid.NewGuid(), name, userStatus, new DateOnly(2025, 1, 10), "Adviser A", holderKind, legalName ?? name, status, change,
            new DateTimeOffset(2027, 3, 22, 4, 0, 0, TimeSpan.Zero), approved, review, screening ?? new RegisterScreening(true, 0),
            marks ?? new RegisterMarks(false, false, "NewZealand", null), restricted, openAlerts, true, new DateOnly(2025, 2, 1), relationship,
            reliance);

    private static DueDiligenceRegisterRead Read(IReadOnlyList<RegisterLine>? lines = null, int keptPast = 0) => new(
        "North Advisory",
        RecordKeepingSettings.Starting,
        new DateOnly(2026, 7, 1),
        new DateOnly(2027, 6, 30),
        At,
        lines ??
        [
            Line(
                "Casey Ngata",
                approved: new RegisterApproved(2, new DateOnly(2027, 3, 22), "Enhanced", "Medium", "Medium", new DateOnly(2026, 12, 16)),
                review: new RegisterReview(new DateOnly(2027, 3, 22), new DateOnly(2028, 3, 22), true,
                    new DateTimeOffset(2027, 5, 1, 0, 0, 0, TimeSpan.Zero), true, 61),
                marks: new RegisterMarks(true, false, "Overseas", "AU"),
                openAlerts: 2),
            Line("jordan lee", status: "None", legalName: null, holderKind: null,
                relationship: new RegisterRelationship(new DateOnly(2027, 8, 14), new DateOnly(2032, 8, 14)), userStatus: "Disabled",
                marks: new RegisterMarks(false, false, "NotKnown", null), screening: new RegisterScreening(false, 0)),
            Line("Tui Trust", change: "Submitted", legalName: "The Tui Family Trust", holderKind: "Trust",
                approved: new RegisterApproved(1, new DateOnly(2027, 1, 5), "Standard", "Low", "Low", new DateOnly(2027, 1, 5)),
                review: new RegisterReview(new DateOnly(2027, 1, 5), null, false, null, false, null),
                marks: new RegisterMarks(false, true, "NewZealand", null), screening: new RegisterScreening(false, 2), restricted: true)
        ],
        new RegisterYearCounts(27, 21, 4, 2, 1, 3, 2, [("AU", 2)], 25,
        [
            new RegisterShare("IndividualNewZealand", 20, 80.0m), new RegisterShare("IndividualOverseas", 2, 8.0m),
            new RegisterShare("EntityNewZealand", 3, 12.0m), new RegisterShare("EntityOverseas", 0, 0m), new RegisterShare("NotKnown", 0, 0m)
        ], 5, 1, 7, 4, 2, 1),
        new RegisterNowCounts(30, [("None", 4), ("InPreparation", 2), ("Submitted", 1), ("Declined", 1), ("Approved", 22)], 3,
            [("Standard", "Low", 15), ("Standard", "Medium", 4), ("Standard", "High", 0), ("Enhanced", "Low", 0), ("Enhanced", "Medium", 2), ("Enhanced", "High", 1)],
            5, 2, 3, 1, 1, 6, 2, keptPast, 4, 1));

    private static PerformanceSection Section(DueDiligenceRegisterContent content, int index)
    {
        content.Sections.Count.ShouldBe(4);
        return content.Sections[index];
    }

    private static List<IReadOnlyList<string>> Rows(PerformanceSection section) =>
        section.Blocks.OfType<PerformanceTable>().SelectMany(table => table.Rows).ToList();

    private static List<string> Texts(PerformanceSection section) =>
        section.Blocks.OfType<PerformanceText>().Select(text => text.Text).ToList();

    [Test]
    public void TheHeader_NamesTheTenant_TheTime_TheYear_AndTheSettings()
    {
        var content = DueDiligenceRegisterReport.Build(Read());

        content.Title.ShouldBe("Due Diligence Register");
        content.Header.ShouldBe([
            "Tenant: North Advisory",
            "As at: 2027-07-01 02:00 UTC",
            "Year counted: 2026-07-01 to 2027-06-30",
            "Record keeping: 5 years after the end of a business relationship. Overdue for review after 30 days.",
            "Times are UTC. A day is a UTC day."
        ]);
        content.TenantName.ShouldBe("North Advisory");
        content.FooterTitle.ShouldBe("Due Diligence Register, 2027-07-01 02:00 UTC");
        content.Sections.Select(section => section.Title).ShouldBe([
            "1. The firm today", "2. The year 2026-07-01 to 2027-06-30", "3. Customers", "4. What to know about this report"
        ]);
    }

    [Test]
    public void TheFirmToday_PrintsTheCountsOfNow_WithTheTableOfLevelAndBand()
    {
        var section = Section(DueDiligenceRegisterReport.Build(Read()), 0);
        var rows = Rows(section);

        rows.ShouldContain(row => row.SequenceEqual(new[] { "Customers", "30" }));
        rows.ShouldContain(row => row.SequenceEqual(new[] { "No due diligence record", "4" }));
        rows.ShouldContain(row => row.SequenceEqual(new[] { "In preparation", "2" }));
        rows.ShouldContain(row => row.SequenceEqual(new[] { "Waiting for a decision", "1" }));
        rows.ShouldContain(row => row.SequenceEqual(new[] { "Declined", "1" }));
        rows.ShouldContain(row => row.SequenceEqual(new[] { "Approved", "22" }));
        rows.ShouldContain(row => row.SequenceEqual(new[] { "Approved, with a change that is not decided", "3" }));
        rows.ShouldContain(row => row.SequenceEqual(new[] { "Standard", "15", "4", "0" }));
        rows.ShouldContain(row => row.SequenceEqual(new[] { "Enhanced", "0", "2", "1" }));
        rows.ShouldContain(row => row.SequenceEqual(new[] { "Due for review", "5" }));
        rows.ShouldContain(row => row.SequenceEqual(new[] { "Overdue for review", "2" }));
        rows.ShouldContain(row => row.SequenceEqual(new[] { "Approved with no next review day", "3" }));
        rows.ShouldContain(row => row.SequenceEqual(new[] { "Restricted", "1" }));
        rows.ShouldContain(row => row.SequenceEqual(new[] { "With a hit to decide", "1" }));
        rows.ShouldContain(row => row.SequenceEqual(new[] { "With an open alert", "6" }));
        rows.ShouldContain(row => row.SequenceEqual(new[] { "Business relationship ended", "2" }));
        rows.ShouldContain(row => row.SequenceEqual(new[] { "Kept past the keep-until day", "0" }));
        section.Blocks.OfType<PerformanceTable>().ShouldContain(table => table.Columns.SequenceEqual(new[] { "", "Low", "Medium", "High" }));
        Texts(section).ShouldNotContain("The platform removes nothing. Whether a record is kept longer is the firm's decision.");
        Texts(Section(DueDiligenceRegisterReport.Build(Read(keptPast: 1)), 0))
            .ShouldContain("The platform removes nothing. Whether a record is kept longer is the firm's decision.");
    }

    [Test]
    public void TheFirmToday_CountsTheRecordsThatRestOnAnotherFirm_AndThoseThatAwaitRecords_AfterTheNextReviewDay()
    {
        var rows = Rows(Section(DueDiligenceRegisterReport.Build(Read()), 0)).Select(row => row[0]).ToList();
        var counts = Rows(Section(DueDiligenceRegisterReport.Build(Read()), 0));

        counts.ShouldContain(row => row.SequenceEqual(new[] { "Approved, resting on the due diligence of another firm", "4" }));
        counts.ShouldContain(row => row.SequenceEqual(new[] { "… with verification records awaited", "1" }));
        rows.IndexOf("Approved, resting on the due diligence of another firm").ShouldBe(rows.IndexOf("Approved with no next review day") + 1);
    }

    [Test]
    public void TheMarks_NameTheFirmsOfAReliance_AndThatRecordsAreAwaited()
    {
        var lines = new[]
        {
            Line("Robin Tane", reliance: new RegisterReliance(["Harbour Trustees Limited", "Kauri Wealth Limited"], true),
                approved: new RegisterApproved(1, new DateOnly(2027, 3, 2), "Standard", "Low", "Low", new DateOnly(2027, 3, 2))),
            Line("Sam Rivers", reliance: new RegisterReliance(["Kauri Wealth Limited"], false),
                approved: new RegisterApproved(1, new DateOnly(2027, 3, 2), "Standard", "Low", "Low", new DateOnly(2027, 3, 2)))
        };

        var rows = Rows(Section(DueDiligenceRegisterReport.Build(Read(lines)), 2));

        rows[0][8].ShouldBe("Reliance: Harbour Trustees Limited; Kauri Wealth Limited, Records awaited");
        rows[1][8].ShouldBe("Reliance: Kauri Wealth Limited");
    }

    [Test]
    public void TheYear_PrintsEachCount_WhatWasCounted_AndTheQuestionItHelpsWith()
    {
        var section = Section(DueDiligenceRegisterReport.Build(Read()), 1);
        var table = section.Blocks.OfType<PerformanceTable>().ShouldHaveSingleItem();

        table.Columns.ShouldBe(["Count", "What was counted", "Helps with"]);
        table.Rows.ShouldContain(row => row.SequenceEqual(new[] { "27", "Customers in the year", "7.1, customers the firm had a business relationship with during the year" }));
        table.Rows.ShouldContain(row => row.SequenceEqual(new[] { "21", "… with a due diligence record approved on or before 2027-06-30", "7.1, customers the firm had a business relationship with during the year" }));
        table.Rows.ShouldContain(row => row.SequenceEqual(new[] { "4", "… with no such record, and an account opened on or before that day", "7.1, customers the firm had a business relationship with during the year" }));
        table.Rows.ShouldContain(row => row.SequenceEqual(new[] { "2", "… with neither", "7.1, customers the firm had a business relationship with during the year" }));
        table.Rows.ShouldContain(row => row.SequenceEqual(new[] { "1", "Politically exposed person: a match or the circumstance on the record", "7.2, politically exposed persons" }));
        table.Rows.ShouldContain(row => row.SequenceEqual(new[] { "3", "A trust, or a vehicle for holding personal assets", "7.3, trusts and other vehicles for holding personal assets" }));
        table.Rows.ShouldContain(row => row.SequenceEqual(new[] { "2", "Address outside New Zealand", "7.4, non-residents" }));
        table.Rows.ShouldContain(row => row.SequenceEqual(new[] { "2", "Address in AU", "10.2, the countries of non-resident customers" }));
        table.Rows.ShouldContain(row => row.SequenceEqual(new[] { "20 (80.0%)", "At the end of the year: an individual with an address in New Zealand", "7.5, types of customers at the end of the year" }));
        table.Rows.ShouldContain(row => row.SequenceEqual(new[] { "0 (0.0%)", "At the end of the year: not known, with no record or no address", "7.5, types of customers at the end of the year" }));
        table.Rows.ShouldContain(row => row.SequenceEqual(new[] { "5", "Customers created in the year", "8.1, new customers" }));
        table.Rows.ShouldContain(row => row.SequenceEqual(new[] { "1", "Business relationships recorded as ended in the year", "" }));
        table.Rows.ShouldContain(row => row.SequenceEqual(new[] { "7", "Alerts raised in the year", "" }));
        table.Rows.ShouldContain(row => row.SequenceEqual(new[] { "4", "… closed as Explained", "" }));
        table.Rows.ShouldContain(row => row.SequenceEqual(new[] { "2", "… closed as Unexplained", "" }));
        table.Rows.ShouldContain(row => row.SequenceEqual(new[] { "1", "… still Open", "" }));
        Texts(section).ShouldBe([
            "These are counts of what the platform holds. The answers of the annual report are the firm's.",
            "The year is counted from the day a customer was created to the day a relationship was recorded as ended. The marks are those of the records as they are today, not as they were at the end of the year.",
            "Not counted: overseas government bodies, how a customer came to the firm, and anything about transactions."
        ]);
    }

    [Test]
    public void TheCustomers_AreOneRowEach_InTenColumns_WithTheWordsOfEachState()
    {
        var table = Section(DueDiligenceRegisterReport.Build(Read()), 2).Blocks.OfType<PerformanceTable>().ShouldHaveSingleItem();

        table.Columns.ShouldBe(["Customer", "Kind", "Adviser", "Record", "Level and rating", "Approved", "Reviewed", "Review", "Marks", "Relationship"]);
        table.Rows[0].ShouldBe([
            "Casey Ngata", "Individual", "Adviser A", "Approved 2027-03-22", "Enhanced, Medium (Medium)", "2026-12-16 to 2027-03-22",
            "2027-03-22; next 2028-03-22", "Overdue, due for 61 days", "PEP, Overseas (AU), Open alerts: 2", ""
        ]);
        table.Rows[1].ShouldBe([
            "jordan lee\n(disabled)", "", "Adviser A", "No due diligence record 2027-03-22", "", "", "", "", "",
            "Ended 2027-08-14. Keep until 2032-08-14"
        ]);
        table.Rows[2].ShouldBe([
            "Tui Trust\nThe Tui Family Trust", "Trust", "Adviser A", "Approved 2027-03-22, change waiting for a decision",
            "Standard, Low (Low)", "2027-01-05", "2027-01-05; no next review day", "",
            "Trust or vehicle, Restricted, Hits to decide: 2, Not screened", ""
        ]);
    }

    [Test]
    public void ADueRecord_SaysSince_AndATenantWithNoCustomer_PrintsNone()
    {
        var due = Line("Ari", approved: new RegisterApproved(1, new DateOnly(2027, 1, 5), "Standard", "Low", "Low", new DateOnly(2027, 1, 5)),
            review: new RegisterReview(new DateOnly(2027, 1, 5), null, true, new DateTimeOffset(2027, 6, 20, 0, 0, 0, TimeSpan.Zero), false, 11));

        Section(DueDiligenceRegisterReport.Build(Read([due])), 2).Blocks.OfType<PerformanceTable>().Single().Rows[0][7]
            .ShouldBe("Due since 2027-06-20");
        var empty = Section(DueDiligenceRegisterReport.Build(Read([])), 2);
        empty.Blocks.OfType<PerformanceTable>().ShouldBeEmpty();
        Texts(empty).ShouldBe(["None."]);
    }

    [Test]
    public void WhatToKnow_PrintsTheSixSentencesInTheirOrder()
    {
        Texts(Section(DueDiligenceRegisterReport.Build(Read()), 3)).ShouldBe([
            "Each line is what the platform held about a customer at 2027-07-01 02:00 UTC. The level, the rating and the days of approval are those of the approved submission of the record.",
            "A record is due for review while it has an open review reason, and overdue when it has been due for more than 30 days. Neither stops anything on an account.",
            "PEP means that a person of the firm marked a screening hit as a match, or named the circumstance on the record. Trust or vehicle means that the customer is a trust, or that the record names the circumstance. Overseas is the country of the address the record holds for the customer. None of the three is a finding of the platform.",
            "Reliance means that a person of the firm recorded that another firm verified the customer, or a person behind the customer. The firm approved and rated the customer itself.",
            "Keep until is the day through which the firm keeps the records of a customer whose relationship it recorded as ended, under its own setting. The platform removes nothing on that day.",
            "This report names every customer of the firm. It is the firm's own record. It does not say that the firm has met a requirement of the law."
        ]);
    }

    [Test]
    public void ThePdf_IsLandscape_AndHoldsTheSections()
    {
        var pdf = DueDiligenceRegisterPdf.Render(DueDiligenceRegisterReport.Build(Read()));

        pdf.ShouldNotBeEmpty();
        using var document = PdfDocument.Open(pdf);
        var page = document.GetPage(1);
        page.Width.ShouldBeGreaterThan(page.Height);
        var text = string.Join(' ', document.GetPages().SelectMany(p => p.GetWords()).Select(word => word.Text));
        text.ShouldContain("Due Diligence Register");
        text.ShouldContain("Casey Ngata");
        text.ShouldContain("What to know about this report");
    }
}
