using System.Text.Json;
using MyWealthV2.Application.AccountMonitoring;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Application.DueDiligence.File;
using MyWealthV2.Application.Users;
using MyWealthV2.Application.Users.RelationshipEnds;
using MyWealthV2.Application.Users.Restrictions;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.ValueObjects;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.DueDiligence;

/// <summary>
/// The items of the file of the worked example of due-diligence-file-and-register §1.1: Casey Ngata, an individual of
/// Adviser A, approved first on 16 December 2026 with the rating Low and again on 22 March 2027 at the level Enhanced with
/// the rating Medium; a passport with two copies and a verification; a screening with no hit; a review reason that was
/// answered; two alerts; a restriction that was lifted; and a file made before. Every person is invented.
/// </summary>
internal static class DueDiligenceFileFixture
{
    public static readonly Guid CustomerId = Guid.Parse("c0c0c0c0-0000-4000-8000-000000000001");
    public static readonly Guid PartyId = Guid.Parse("c0c0c0c0-0000-4000-8000-000000000002");
    public static readonly Guid DocumentId = Guid.Parse("c0c0c0c0-0000-4000-8000-000000000003");
    public static readonly Guid PassportCopyId = Guid.Parse("e4a20000-0000-4000-8000-000000000004");
    public static readonly Guid AgreementCopyId = Guid.Parse("91c70000-0000-4000-8000-000000000005");
    public static readonly Guid VerificationId = Guid.Parse("c0c0c0c0-0000-4000-8000-000000000006");
    public static readonly Guid ReasonId = Guid.Parse("c0c0c0c0-0000-4000-8000-000000000007");
    public static readonly Guid AlertId = Guid.Parse("c0c0c0c0-0000-4000-8000-000000000008");
    public static readonly Guid AgreementId = Guid.Parse("c0c0c0c0-0000-4000-8000-000000000009");

    public static readonly DateTimeOffset MadeAt = new(2027, 6, 3, 3, 12, 0, TimeSpan.Zero);
    public static readonly DateTimeOffset FirstApprovedAt = new(2026, 12, 16, 2, 0, 0, TimeSpan.Zero);
    public static readonly DateTimeOffset ApprovedAt = new(2027, 3, 22, 4, 0, 0, TimeSpan.Zero);

    public static readonly DueDiligencePersonRefDto Taylor = new(Guid.Parse("a0000000-0000-4000-8000-00000000000a"), "Taylor Admin");
    public static readonly DueDiligencePersonRefDto Riley = new(Guid.Parse("a0000000-0000-4000-8000-00000000000b"), "Riley Admin");
    public static readonly DueDiligencePersonRefDto AdviserA = new(Guid.Parse("a0000000-0000-4000-8000-00000000000c"), "Adviser A");

    public static readonly DueDiligenceAddressDto Address = new(["12 Harbour Road", "Wellington 6011"], "NZ", "New Zealand");

    public static readonly DueDiligencePersonDto Casey = new("Casey", null, "Ngata", new DateOnly(1988, 4, 2), Address);

    public static CustomerDto Customer(CustomerRelationshipDto? relationship = null, string status = "active") => new()
    {
        Id = CustomerId,
        TenantId = Guid.Parse("70000000-0000-4000-8000-000000000001"),
        AdviserId = AdviserA.Id,
        Name = "Casey Ngata",
        Email = "casey@example.invalid",
        Status = status,
        IsActive = status == "active",
        RowVersion = "AAAAAAAAAAE=",
        Created = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
        DueDiligence = new CustomerDueDiligenceDto("Approved", null, ApprovedAt),
        Restricted = false,
        Relationship = relationship
    };

    public static DueDiligenceRatedDecisionDto Decision(
        DateTimeOffset at, string level, string rating, string band, string? note = null) =>
        new("Approved", Riley, at, AdviserA, level, note, new DueDiligenceRiskRatingDto(rating, band), $"Rated {rating} by the programme.")
        {
            Indicators = [],
            Screened = true
        };

    public static DueDiligenceDto Record(
        DueDiligenceReviewStateDto? review = null,
        IReadOnlyList<string>? indicators = null,
        bool linkOpen = false) =>
        new(
            "Individual",
            [new DueDiligencePartyDto(PartyId, "Person", "Customer", Casey, null, []) { UnderDueDiligence = true, LinkOpen = linkOpen }],
            new DueDiligenceRelationshipDto("Saving for a house.", "Salary", new DueDiligenceAmountDto(200000m, "NZD"), "Monthly deposits.", "Inheritance"),
            [],
            "Approved",
            null,
            ApprovedAt,
            false,
            new DueDiligenceCurrentSubmissionDto(2, "Approved", Taylor, ApprovedAt.AddDays(-1), null, Decision(ApprovedAt, "Enhanced", "Medium", "Medium")),
            new DueDiligenceApprovedDto(2, Decision(ApprovedAt, "Enhanced", "Medium", "Medium"), false),
            Taylor.ToUpdatedBy(),
            ApprovedAt,
            "AAAAAAAAAAE=")
        {
            Level = "Enhanced",
            Indicators = indicators ?? [],
            Screening = new DueDiligenceScreeningDetailDto("Answered", true, true, 0, []),
            Review = review ?? new DueDiligenceReviewStateWithNextDto(false, null, ApprovedAt, [], new DateOnly(2028, 3, 22))
        };

    private static DueDiligenceUpdatedByDto ToUpdatedBy(this DueDiligencePersonRefDto person) => new(person.Id, person.Name);

    public static IReadOnlyList<DueDiligenceSubmissionItemDto> Submissions() =>
    [
        new(
            1, "Approved", Taylor, FirstApprovedAt.AddDays(-1), null,
            Decision(FirstApprovedAt, "Standard", "Low", "Low", "First approval."), null,
            [new DueDiligenceSubmissionPartyDto(PartyId, "Person", "Customer", Casey, null)],
            new DueDiligenceRelationshipDto("Saving for a house.", "Salary", new DueDiligenceAmountDto(50000m, "NZD"), "Monthly deposits.", null),
            [VerificationId])
        {
            Level = "Standard"
        },
        new(
            2, "Approved", Taylor, ApprovedAt.AddDays(-1), null,
            Decision(ApprovedAt, "Enhanced", "Medium", "Medium"), null,
            [new DueDiligenceSubmissionPartyDto(PartyId, "Person", "Customer", Casey, null)],
            new DueDiligenceRelationshipDto("Saving for a house.", "Salary", new DueDiligenceAmountDto(200000m, "NZD"), "Monthly deposits.", "Inheritance"),
            [VerificationId])
        {
            Level = "Enhanced",
            Enhanced = new DueDiligenceEnhancedDto(["UnusualTransactions"], "Large deposits expected.", ["Funds"], "Sale agreement seen."),
            Answers = [ReasonId]
        }
    ];

    public static readonly EvidencePersonDto TaylorEvidence = new(Taylor.Id, Taylor.Name);

    public static CustomerEvidenceDto Evidence() => new(
        [
            new EvidencePartyDto(
                PartyId, "Person", "Customer", [],
                [
                    new IdentityDocumentDto(
                        DocumentId, "Passport", "Primary", null, "NZ", "New Zealand", "****4321",
                        new DateOnly(2020, 1, 10), new DateOnly(2030, 1, 10), false, null, true, SameNumberDto.None,
                        [new IdentityDocumentCopyDto(PassportCopyId, "image/jpeg", 120_000, "ab12cd", TaylorEvidence, FirstApprovedAt.AddDays(-2))],
                        TaylorEvidence, FirstApprovedAt.AddDays(-2)),
                    new IdentityDocumentDto(
                        AgreementId, "SaleAgreement", "Supporting", "Sale of a business", null, null, null,
                        null, null, null, null, true, SameNumberDto.None,
                        [new IdentityDocumentCopyDto(AgreementCopyId, "application/pdf", 300_000, "ef34ab", TaylorEvidence, ApprovedAt.AddDays(-2))],
                        TaylorEvidence, ApprovedAt.AddDays(-2))
                ],
                [
                    new IdentityVerificationDto(
                        VerificationId, "Documentary", ["Name", "DateOfBirth"],
                        new VerifiedParticularsDto("Casey", null, "Ngata", new DateOnly(1988, 4, 2), null, null, null),
                        true, [DocumentId], FirstApprovedAt.AddDays(-2).ToDay(), null, null, "Original sighted.",
                        TaylorEvidence, FirstApprovedAt.AddDays(-2), null)
                ])
        ],
        new EvidenceUploadDto(true, 10_000_000, ["image/jpeg", "image/png", "application/pdf"]));

    private static DateOnly ToDay(this DateTimeOffset instant) => DateOnly.FromDateTime(instant.UtcDateTime);

    public static ScreeningReadDto Screening() => new(
        new ScreeningProviderDto("simulator", "NZ", "New Zealand"), true, 30, true,
        [new ScreeningPartyDto(PartyId, true, null, null, []) { UnderDueDiligence = true }]);

    public static IReadOnlyList<ReviewReasonDto> Reasons() =>
    [
        new ReviewReasonDto(
            ReasonId, "ScheduledReview", "Closed", FirstApprovedAt.AddMonths(3), null, null, 1,
            new ScheduledReviewDetailDto(new DateOnly(2027, 3, 16)), 2,
            new ReviewClosedDto("Approval", new ReviewPersonDto(Riley.Id, Riley.Name), ApprovedAt, 2, null))
    ];

    public static IReadOnlyList<MonitoringAlertDto> Alerts() =>
    [
        new()
        {
            Id = AlertId,
            Customer = new MonitoringPersonDto(CustomerId, "Casey Ngata"),
            AccountId = null,
            Rule = "RaisedByPerson",
            Status = "Closed",
            RaisedAt = new DateTimeOffset(2027, 1, 20, 0, 0, 0, TimeSpan.Zero),
            RaisedBy = new MonitoringPersonDto(AdviserA.Id, AdviserA.Name),
            Note = "Asked how to pay in cash.",
            Subject = null,
            Band = null,
            Detail = null,
            Closed = new AlertClosingDto("Explained", new MonitoringPersonDto(Taylor.Id, Taylor.Name), new DateTimeOffset(2027, 1, 25, 0, 0, 0, TimeSpan.Zero), "Talked to the customer."),
            ReviewReason = null,
            SuspicionRecords = [Guid.Parse("5e5e5e5e-0000-4000-8000-000000000001")]
        }
    ];

    public static IReadOnlyList<CustomerRestrictionDto> Restrictions() =>
    [
        new CustomerRestrictionDto(
            Guid.NewGuid(), "Looking at a large deposit.", new RestrictionPersonDto(Taylor.Id, Taylor.Name),
            new DateTimeOffset(2027, 2, 1, 0, 0, 0, TimeSpan.Zero),
            new RestrictionLiftDto(new RestrictionPersonDto(Riley.Id, Riley.Name), new DateTimeOffset(2027, 2, 3, 0, 0, 0, TimeSpan.Zero), "Source confirmed."))
    ];

    public static IReadOnlyList<DueDiligenceFileExportDto> Exports() =>
    [
        new DueDiligenceFileExportDto(
            Guid.NewGuid(), new FileExportPersonDto(Riley.Id, Riley.Name), new DateTimeOffset(2027, 4, 1, 0, 0, 0, TimeSpan.Zero),
            "Annual audit.", false, 0, 0)
    ];

    public static DueDiligenceFileItems Items(
        DueDiligenceDto? record = null,
        IReadOnlyList<DueDiligenceSubmissionItemDto>? submissions = null,
        CustomerDto? customer = null,
        IReadOnlyList<RelationshipEndDto>? ends = null,
        IReadOnlyList<CustomerRestrictionDto>? restrictions = null,
        FirmDetails? firmDetails = null,
        DueDiligenceReviewWithNextDto? review = null,
        string? taxResidency = "NewZealand",
        DateOnly? today = null) =>
        new(
            "North Advisory",
            firmDetails ?? FirmDetails.None,
            RecordKeepingSettings.Starting,
            customer ?? Customer(),
            AdviserA.Name,
            taxResidency,
            record ?? Record(),
            submissions ?? Submissions(),
            Evidence(),
            Screening(),
            [],
            review ?? new DueDiligenceReviewWithNextDto(2, false, null, ApprovedAt, new DateOnly(2028, 3, 22), MadeAt.AddHours(-3), [], []),
            Reasons(),
            [],
            restrictions ?? Restrictions(),
            Alerts(),
            ends ?? [],
            Exports(),
            new Dictionary<string, int> { ["NZD"] = 2, ["JPY"] = 0 },
            today ?? new DateOnly(2027, 6, 3));

    public static DueDiligenceFileContent Build(DueDiligenceFileItems? items = null, FileArchiveCopies? copies = null) =>
        DueDiligenceFile.Build(items ?? Items(), "Taylor Admin", MadeAt, "Notice of the supervisor of 3 June 2027.", copies);

    /// <summary>The fields of a section as label and value.</summary>
    public static List<(string Label, string Value)> Fields(DueDiligenceFileContent content, int section) =>
        Section(content, section).Lines
            .Where(line => line.Kind == FileLineKind.Field)
            .Select(line => (line.Text, line.Value!))
            .ToList();

    /// <summary>Every text of a section: headings, sentences, and "label: value" of each field.</summary>
    public static List<string> Texts(DueDiligenceFileContent content, int section) =>
        Section(content, section).Lines
            .Select(line => line.Kind == FileLineKind.Field ? $"{line.Text}: {line.Value}" : line.Text)
            .ToList();

    /// <summary>The section numbered <paramref name="number"/>, which must be there.</summary>
    public static FileSection Section(DueDiligenceFileContent content, int number)
    {
        content.Sections.Select(section => section.Number).ShouldContain(number);
        return content.Sections.Single(section => section.Number == number);
    }

    /// <summary>Every text of the file.</summary>
    public static string AllText(DueDiligenceFileContent content) =>
        string.Join('\n', content.Header
            .Concat(content.Sections.SelectMany(section =>
                new[] { $"{section.Number}. {section.Title}" }.Concat(Texts(content, section.Number))))
            .Append(content.FooterText));

    public static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();
}
