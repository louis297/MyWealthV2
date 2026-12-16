using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Application.DueDiligence.File;
using MyWealthV2.Application.Users;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;
using UglyToad.PdfPig;
using static MyWealthV2.Application.UnitTests.DueDiligence.DueDiligenceFileFixture;

namespace MyWealthV2.Application.UnitTests.DueDiligence;

/// <summary>Due-diligence-file-and-register R21 to R24: the header, the summary and the submissions of a file, on the
/// content records.</summary>
public class DueDiligenceFileTests
{
    [Test]
    public void TheHeader_NamesTheTenant_TheCustomer_WhoMadeIt_ForWhat_AndSaysItIsNotForTheCustomer()
    {
        var content = Build();

        content.Title.ShouldBe("Due diligence file");
        content.Header.ShouldBe([
            "Tenant: North Advisory",
            "Customer: Casey Ngata",
            $"Customer id: {CustomerId}",
            "Made: 2027-06-03 03:12 UTC by Taylor Admin",
            "Made for: Notice of the supervisor of 3 June 2027.",
            "Without copies",
            "This file holds what the firm has decided and noted about the customer. It is not for the customer.",
            "Times are UTC. Document numbers are masked."
        ]);
        content.FirmName.ShouldBe("North Advisory");
        content.FooterText.ShouldBe($"Due diligence file, customer {CustomerId}, made 2027-06-03 03:12 UTC");
    }

    [Test]
    public void TheHeader_PrintsTheFirmDetails_WhenTheyAreSet_AndTheCopiesOfAnArchive()
    {
        var items = Items(firmDetails: new FirmDetails("North Advisory Limited", "1 Quay Street\nAuckland", "0800 000 000", null));

        var content = Build(items, new FileArchiveCopies(new HashSet<Guid> { PassportCopyId }, 1));

        content.Header.Take(3).ShouldBe(["North Advisory Limited", "1 Quay Street", "Auckland"]);
        content.Header.ShouldContain("0800 000 000");
        content.Header.ShouldContain("With copies: 1 in this archive, 1 left out");
        content.Header.ShouldNotContain("Tenant: North Advisory");
        content.FirmName.ShouldBe("North Advisory Limited");
    }

    [Test]
    public void TheNineSections_AreNumberedAndTitled_InTheirOrder()
    {
        Build().Sections.Select(section => (section.Number, section.Title)).ShouldBe([
            (1, "Summary"),
            (2, "Submissions"),
            (3, "Parties and evidence"),
            (4, "Screening"),
            (5, "Review"),
            (6, "Restrictions and the business relationship"),
            (7, "Account monitoring"),
            (8, "Files made before"),
            (9, "What to know about this file")
        ]);
    }

    [Test]
    public void TheSummary_OfAnApprovedRecord_PrintsWhatHoldsToday()
    {
        Fields(Build(), 1).ShouldBe([
            ("Kind of holder", "Individual"),
            ("Legal name", "Casey Ngata"),
            ("Login", "Active"),
            ("Adviser", "Adviser A"),
            ("Record", "Approved, since 2027-03-22 04:00 UTC"),
            ("Approved", "Submission 2, 2027-03-22, Enhanced, Medium (Medium)"),
            ("First approved", "2026-12-16"),
            ("Last reviewed", "2027-03-22"),
            ("Next review", "2028-03-22"),
            ("Review", "Not due"),
            ("Screening", "Answered; screened: Yes; hits to decide: 0; matches: None"),
            ("Indicators", "None"),
            ("Link open", "No"),
            ("Restricted", "No"),
            ("Tax residency", "NewZealand"),
            ("Business relationship", "Not ended")
        ]);
    }

    [TestCase("2027-05-01", "Due since 2027-05-01")]
    [TestCase("2027-05-04", "Due since 2027-05-04")]
    [TestCase("2027-05-03", "Overdue, due since 2027-05-03, 31 days")]
    public void TheReview_IsDue_OrOverdueAfter30Days(string dueSince, string expected)
    {
        var since = new DateTimeOffset(DateOnly.Parse(dueSince), new TimeOnly(9, 0), TimeSpan.Zero);
        var today = DateOnly.Parse(dueSince).AddDays(dueSince == "2027-05-03" ? 31 : 30);
        var review = new DueDiligenceReviewStateWithNextDto(true, since, ApprovedAt, ["ScheduledReview"], new DateOnly(2028, 3, 22));

        var fields = Fields(Build(Items(record: Record(review: review), today: today)), 1);

        fields.ShouldContain(("Review", expected));
    }

    [Test]
    public void TheSummary_SaysWhatIsOpen_AndTheEndOfTheRelationship()
    {
        var items = Items(
            record: Record(indicators: ["Overseas", "PoliticallyExposed"], linkOpen: true),
            customer: Customer(new CustomerRelationshipDto(new DateOnly(2027, 8, 14), new DateOnly(2032, 8, 14)), status: "disabled"),
            restrictions:
            [
                new MyWealthV2.Application.Users.Restrictions.CustomerRestrictionDto(
                    Guid.NewGuid(), "Reason.", new MyWealthV2.Application.Users.Restrictions.RestrictionPersonDto(Taylor.Id, Taylor.Name),
                    new DateTimeOffset(2027, 5, 2, 1, 0, 0, TimeSpan.Zero), null)
            ],
            taxResidency: null);

        var fields = Fields(Build(items), 1);

        fields.ShouldContain(("Login", "Disabled"));
        fields.ShouldContain(("Indicators", "Overseas, PoliticallyExposed"));
        fields.ShouldContain(("Link open", "Yes: Casey Ngata"));
        fields.ShouldContain(("Restricted", "Yes, since 2027-05-02"));
        fields.ShouldContain(("Tax residency", "Not provided"));
        fields.ShouldContain(("Business relationship", "Ended 2027-08-14. Keep until 2032-08-14"));
    }

    [Test]
    public void TheSummary_OfACustomerWithNoRecord_SaysSoOnTheLinesOfTheRecord()
    {
        var record = new DueDiligenceDto(
            null, [], new DueDiligenceRelationshipDto(null, null, null, null, null), ["FamilyName"], "None",
            null, null, false, null, null, null, null, null);
        var items = Items(record: record, submissions: [], review: new DueDiligenceReviewWithNextDto(null, false, null, null, null, null, [], []));

        var fields = Fields(Build(items), 1);

        foreach (var label in new[] { "Kind of holder", "Legal name", "Record", "Approved", "First approved", "Last reviewed", "Next review", "Review", "Screening", "Indicators", "Link open" })
        {
            fields.ShouldContain((label, "No due diligence record"), label);
        }

        fields.ShouldContain(("Adviser", "Adviser A"));
        Texts(Build(items), 2).ShouldBe(["None."]);
    }

    [Test]
    public void TheSummary_OfARecordNeverApproved_SaysSo()
    {
        var record = Record() with
        {
            Status = "InPreparation",
            Approved = null,
            Submission = new DueDiligenceCurrentSubmissionDto(1, "InPreparation", null, null, null, null)
        };
        var items = Items(
            record: record with { Review = null },
            submissions: [Submissions()[0] with { Status = "InPreparation", Decision = null, SubmittedBy = null, SubmittedAt = null }],
            review: new DueDiligenceReviewWithNextDto(null, false, null, null, null, null, [], []));

        var fields = Fields(Build(items), 1);

        fields.ShouldContain(("Approved", "Never approved"));
        fields.ShouldContain(("First approved", "Never approved"));
        fields.ShouldContain(("Next review", "None set"));
        fields.ShouldContain(("Review", "Not due"));
        fields.ShouldContain(("Record", "InPreparation, since 2027-03-22 04:00 UTC"));
    }

    [Test]
    public void TheSubmissions_AreOldestFirst_EachWithItsDecisionAndItsContent()
    {
        var texts = Texts(Build(), 2);

        texts.Where(text => text.StartsWith("Submission ", StringComparison.Ordinal))
            .ShouldBe(["Submission 1, Approved", "Submission 2, Approved"]);
        texts.ShouldContain("Submitted: 2026-12-15 02:00 UTC by Taylor Admin");
        texts.ShouldContain("Decision: Approved");
        texts.ShouldContain("Decided: 2026-12-16 02:00 UTC by Riley Admin");
        texts.ShouldContain("Adviser of the day: Adviser A");
        texts.ShouldContain("Level: Standard");
        texts.ShouldContain("Risk rating: Low (Low)");
        texts.ShouldContain("Reason for the rating: Rated Low by the programme.");
        texts.ShouldContain("Note: First approval.");
        texts.ShouldContain("Indicators kept: None");
        texts.ShouldContain("Screened at the decision: Yes");
        texts.ShouldContain("Party: Casey Ngata, Person, Customer");
        texts.ShouldContain("Date of birth: 1988-04-02");
        texts.ShouldContain("Address: 12 Harbour Road, Wellington 6011, New Zealand");
        texts.ShouldContain("Expected deposits: 50,000.00 NZD");
        texts.ShouldContain("Expected deposits: 200,000.00 NZD");
        texts.ShouldContain("Source of wealth: Not provided");
        texts.ShouldContain("Circumstances: UnusualTransactions");
        texts.ShouldContain("Examines: Funds");
        texts.ShouldContain("Risk mitigated: Sale agreement seen.");
        texts.ShouldContain("Rests on: V1");
        texts.ShouldContain("Answers: R1");
        texts.ShouldContain("Missing: None");
        texts.ShouldContain("Unverified (Casey Ngata): None");
    }

    [Test]
    public void ADiscardedSubmission_SaysItsContentWasCleared()
    {
        var discarded = Submissions()[1] with
        {
            Number = 3,
            Status = "Discarded",
            Decision = null,
            SubmittedBy = null,
            SubmittedAt = null,
            Discarded = new DueDiligenceDiscardedDto(Taylor, new DateTimeOffset(2027, 4, 2, 0, 0, 0, TimeSpan.Zero))
        };

        var texts = Texts(Build(Items(submissions: [.. Submissions(), discarded])), 2);

        texts.ShouldContain("Submission 3, Discarded");
        texts.ShouldContain("Discarded: 2027-04-02 00:00 UTC by Taylor Admin");
        texts.ShouldContain("Discarded. Its content was cleared.");
    }

    [Test]
    public void ARelatedParty_PrintsWhatItIsToTheCustomer()
    {
        var trustee = new DueDiligenceSubmissionRelatedPartyDto(
            Guid.NewGuid(), "Person", "Related", new DueDiligencePersonDto("Jo", "Ann", "Trustee", new DateOnly(1970, 1, 1), null),
            null, ["Trustee"], ["Control"], true, "Deed of trust", true, null);
        var submission = Submissions()[1] with { Parties = [.. Submissions()[1].Parties, trustee] };

        var texts = Texts(Build(Items(submissions: [Submissions()[0], submission])), 2);

        texts.ShouldContain("Party: Jo Ann Trustee, Person, Related");
        texts.ShouldContain("Positions: Trustee");
        texts.ShouldContain("Beneficial owner: Control");
        texts.ShouldContain("Acts on behalf: Yes");
        texts.ShouldContain("Authority: Deed of trust");
        texts.ShouldContain("Holds the login: Yes");
        texts.ShouldContain("Note: Not provided");
        texts.ShouldContain("Address: Not provided");
    }

    [Test]
    public void TheRenderedPdf_HoldsTheHeaderAndTheSections()
    {
        var pdf = DueDiligenceFilePdf.Render(Build());

        pdf.ShouldNotBeEmpty();
        using var document = PdfDocument.Open(pdf);
        var text = string.Join(' ', document.GetPages().SelectMany(page => page.GetWords()).Select(word => word.Text));
        text.ShouldContain("Due diligence file");
        text.ShouldContain("Casey Ngata");
        text.ShouldContain("Summary");
        text.ShouldContain("What to know about this file");
        text.ShouldContain($"Page 1 of {document.NumberOfPages}");
    }
}
