using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Application.DueDiligence.File;
using MyWealthV2.Application.DueDiligence.Reliance;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;
using UglyToad.PdfPig;
using static MyWealthV2.Application.UnitTests.DueDiligence.DueDiligenceFileFixture;

namespace MyWealthV2.Application.UnitTests.DueDiligence;

/// <summary>Due-diligence-reliance R25, R26: what a reliance file prints, from the items of a due diligence file that hold
/// a rating, a decision note, a note of a verification, an alert, a restriction and an earlier submission.</summary>
public class RelianceFileContentTests
{
    private static readonly Guid VerificationByRelianceId = Guid.Parse("c0c0c0c0-0000-4000-8000-00000000000b");
    private static readonly Guid ArrangementId = Guid.Parse("c0c0c0c0-0000-4000-8000-00000000000c");
    private static readonly Guid RelatedId = Guid.Parse("c0c0c0c0-0000-4000-8000-00000000000d");
    private static readonly DateTimeOffset MadeAtReliance = new(2027, 5, 5, 2, 40, 0, TimeSpan.Zero);

    /// <summary>The approved submission of the fixture, at the enhanced level, examining the source of funds.</summary>
    private static DueDiligenceSubmissionItemDto Approved() =>
        Submissions().Single(row => row.Number == 2) with { } is var approved
            ? new DueDiligenceSubmissionItemDto(
                approved.Number, approved.Status, approved.SubmittedBy, approved.SubmittedAt, approved.Returned,
                approved.Decision, approved.Discarded, approved.Parties, approved.Relationship,
                [VerificationId, VerificationByRelianceId])
            {
                Level = "Enhanced",
                Enhanced = new DueDiligenceEnhancedDto(["UnusualTransactions"], "Large deposits expected.", ["SourceOfFunds"], "Sale agreement seen."),
                Answers = approved.Answers
            }
            : throw new InvalidOperationException();

    /// <summary>The evidence of the fixture with a second verification, by reliance on Kauri, of the address.</summary>
    private static CustomerEvidenceDto EvidenceWithReliance()
    {
        var evidence = Evidence();
        var party = evidence.Parties.Single();
        var reliance = new IdentityVerificationDto(
            VerificationByRelianceId, "Reliance", ["Address"],
            new VerifiedParticularsDto(null, null, null, null, Address, null, null),
            true, [], new DateOnly(2027, 3, 2), null, "KW-004417", "Kauri's file of 2021.",
            TaylorEvidence, new DateTimeOffset(2027, 3, 2, 1, 0, 0, TimeSpan.Zero), null)
        {
            Reliance = new VerificationRelianceDto(new RelianceArrangementRefDto(ArrangementId, "Kauri Wealth Limited", "ReportingEntity", null))
            {
                Records = new RelianceRecordsDto("Requested", new DateOnly(2027, 3, 10), TaylorEvidence, null, null, null, [])
            }
        };
        return evidence with
        {
            Parties = [party with { Verifications = [.. party.Verifications, reliance] }]
        };
    }

    private static RelianceFileContent Content(DueDiligenceSubmissionItemDto? approved = null, CustomerEvidenceDto? evidence = null) =>
        RelianceFileReader.Project(
            "North Advisory", FirmDetails.None, CustomerId, "Individual", new DateOnly(2026, 12, 16),
            approved ?? Approved(), evidence ?? EvidenceWithReliance());

    private static DueDiligenceFileContent Build(FileArchiveCopies? copies = null) =>
        RelianceFile.Build(Content(), "Harbour Trustees Limited", MadeAtReliance, copies);

    private static string PdfText(DueDiligenceFileContent content)
    {
        using var document = PdfDocument.Open(DueDiligenceFilePdf.Render(content));
        return string.Join('\n', document.GetPages().Select(page => string.Join(' ', page.GetWords().Select(word => word.Text))));
    }

    [Test]
    public void TheContent_HoldsTheApprovalTheLevelTheParties_AndTheVerificationsItRestsOn_OldestFirst()
    {
        var content = Content();

        content.CustomerName.ShouldBe("Casey Ngata");
        content.HolderKind.ShouldBe("Individual");
        content.ApprovedOn.ShouldBe(DateOnly.FromDateTime(ApprovedAt.UtcDateTime));
        content.Level.ShouldBe("Enhanced");
        content.FirstApprovedOn.ShouldBe(new DateOnly(2026, 12, 16));
        content.Parties.Single().Person.ShouldBe(Casey);
        content.Sources.ShouldBe([new RelianceFileSource("SourceOfFunds", "Salary")]);
        content.Verifications.Select(row => row.Id).ShouldBe([VerificationId, VerificationByRelianceId]);
        content.Verifications[1].Reliance.ShouldBe(new RelianceFileReliance("Kauri Wealth Limited", "ReportingEntity", "Requested", new DateOnly(2027, 3, 10), null));
        content.Documents.Select(row => row.Id).ShouldBe([DocumentId]);
        content.Documents.Single().Number.ShouldBe("****4321");
        content.Documents.Single().Copies.Select(copy => (copy.Number, copy.Id)).ShouldBe([(1, PassportCopyId)]);
    }

    [Test]
    public void ADocumentNoPrintedVerificationRestsOn_IsNotInIt()
    {
        Content().Documents.Select(row => row.Id).ShouldNotContain(AgreementId);
    }

    [Test]
    public void TheHeader_TheFourSections_AndTheFooter()
    {
        var content = Build();

        content.Title.ShouldBe("Reliance file");
        content.Header.ShouldBe([
            "Tenant: North Advisory",
            "For: Harbour Trustees Limited",
            $"Customer id: {CustomerId}",
            "Made: 2027-05-05 02:40 UTC",
            "Without copies",
            "Times are UTC. Document numbers are masked."
        ]);
        content.Sections.Select(section => (section.Number, section.Title)).ShouldBe([
            (1, "The customer"),
            (2, "Identity information"),
            (3, "Verification"),
            (4, "What to know about this file")
        ]);
        content.FirmName.ShouldBe("North Advisory");
        content.FooterText.ShouldBe($"Reliance file, customer {CustomerId}, made 2027-05-05 02:40 UTC");
    }

    [Test]
    public void TheHeader_PrintsTheFirmDetails_AndTheCopiesOfAnArchive()
    {
        var content = RelianceFile.Build(
            Content() with { FirmDetails = new FirmDetails("North Advisory Limited", "1 Quay Street", null, null) },
            "Harbour Trustees Limited", MadeAtReliance, new FileArchiveCopies(new HashSet<Guid> { PassportCopyId }, 0));

        content.Header.Take(2).ShouldBe(["North Advisory Limited", "1 Quay Street"]);
        content.Header.ShouldContain("With copies: 1 in this archive, 0 left out");
        content.FirmName.ShouldBe("North Advisory Limited");
    }

    [Test]
    public void TheCustomerSection_PrintsTheKindTheNameTheApprovalAndTheFirstApproval()
    {
        Fields(Build(), 1).ShouldBe([
            ("Kind of holder", "Individual"),
            ("Customer", "Casey Ngata"),
            ("Approved", "2027-03-22, at the level Enhanced"),
            ("First approved", "2026-12-16")
        ]);
    }

    [Test]
    public void TheVerificationSection_NumbersTheVerifications_SaysReliance_AndNumbersTheDocuments()
    {
        var texts = Texts(Build(new FileArchiveCopies(new HashSet<Guid> { PassportCopyId }, 0)), 3);

        texts.ShouldContain("V1, Documentary");
        texts.ShouldContain("V2, Reliance");
        texts.ShouldContain("By reliance on: Kauri Wealth Limited, ReportingEntity");
        texts.ShouldContain("Verification records: Requested on 2027-03-10");
        texts.ShouldContain("Documents: 01");
        texts.ShouldContain("01, Passport");
        texts.ShouldContain("Number: ****4321");
        texts.ShouldContain($"Copy 01: image/jpeg, 120000 bytes, SHA-256 ab12cd; in the archive as copies/01-Passport-{PassportCopyId:D}.jpg");
    }

    [Test]
    public void TheLastSection_HasTheFourSentences()
    {
        Texts(Build(), 4).ShouldBe([
            "This file prints what the firm held to identify this customer on 2027-05-05 02:40 UTC, from the due diligence record it approved on 2027-03-22. It was made for Harbour Trustees Limited.",
            "A verification is the statement of a person of the firm. The platform judged no document and compared no name.",
            "Not in this file: what the firm decided about the customer beyond the approval and its level, and anything about the customer's accounts.",
            "A firm that relies on this file stays responsible for its own customer due diligence. This file does not say that either firm has met a requirement of the law."
        ]);
    }

    [Test]
    public void ARelatedParty_PrintsItsPositions_ItsOwnership_AndItsAuthority_ButNotItsLoginOrItsNote()
    {
        var trustee = new DueDiligencePersonDto("Robin", null, "Tane", new DateOnly(1970, 1, 2), Address);
        var approved = Approved();
        approved = approved with
        {
            Parties =
            [
                .. approved.Parties,
                new DueDiligenceSubmissionRelatedPartyDto(
                    RelatedId, "Person", "Related", trustee, null, ["Trustee"], ["Control"], true, "Deed of trust, clause 4.",
                    true, "Met at the office.")
            ]
        };

        var texts = Texts(RelianceFile.Build(Content(approved), "Harbour", MadeAtReliance, null), 2);

        texts.ShouldContain("Robin Tane, Person, Related");
        texts.ShouldContain("Positions: Trustee");
        texts.ShouldContain("Beneficial owner: Control");
        texts.ShouldContain("Acts on behalf: Yes, on the authority: Deed of trust, clause 4.");
        string.Join('\n', texts).ShouldNotContain("Met at the office.");
        string.Join('\n', texts).ShouldNotContain("login");
    }

    [Test]
    public void TheIdentityInformation_PrintsTheExaminedSourceAsTheSubmissionStatesIt()
    {
        Texts(Build(), 2).ShouldContain("Source of funds, as the firm examines it: Salary");
    }

    [Test]
    public void NothingTheFirmDecidedOrNoted_NoPersonOfTheFirm_AndNoFullNumber_IsInTheContentOrThePdf()
    {
        var content = Build();
        var text = AllText(content) + "\n" + PdfText(content);

        foreach (var absent in new[]
                 {
                     "Medium", "Rated Medium by the programme.", "First approval.", "Riley Admin", "Taylor Admin", "Adviser A",
                     "Original sighted.", "Kauri's file of 2021.", "Asked how to pay in cash.", "Saving for a house.", "Monthly deposits.",
                     "200,000", "Large deposits expected.", "UnusualTransactions", "Sale agreement seen.", "Looking at a large deposit.",
                     "suspicion", "Suspicion", "Inheritance", "Sale of a business"
                 })
        {
            text.ShouldNotContain(absent);
        }

        text.ShouldContain("Casey");
        text.ShouldContain("1988-04-02");
        text.ShouldContain("****4321");
    }
}
