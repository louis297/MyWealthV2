using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-evidence R1, R31: every use case loads the Customer in the caller's scope first, through the load of
/// KY1, and gets the same 404; a party, a document or a copy that does not belong to that Customer is 404 too.
/// </summary>
internal static class EvidenceReader
{
    /// <summary>The Customer, its record and the party <paramref name="partyId"/> of it; else 404.</summary>
    public static async Task<(User Customer, DueDiligenceRecord Record, DueDiligenceParty Party)> PartyAsync(
        IApplicationDbContext db,
        ICurrentUser currentUser,
        Guid customerId,
        Guid partyId,
        CancellationToken cancellationToken)
    {
        var customer = await DueDiligenceReader.CustomerAsync(db, currentUser, customerId, cancellationToken);
        var record = await DueDiligenceReader.RecordAsync(db, customer.Id, tracked: false, cancellationToken);
        var party = record?.Parties.SingleOrDefault(row => row.PublicId == partyId)
                    ?? throw new NotFoundException("Party", partyId);
        return (customer, record!, party);
    }

    /// <summary>The document <paramref name="documentId"/> of a party of the Customer's record, with its copies; a
    /// removed one only when <paramref name="includeRemoved"/>; else 404.</summary>
    public static async Task<(User Customer, IdentityDocument Document)> DocumentAsync(
        IApplicationDbContext db,
        ICurrentUser currentUser,
        Guid customerId,
        Guid documentId,
        bool tracked,
        CancellationToken cancellationToken,
        bool includeRemoved = false)
    {
        var customer = await DueDiligenceReader.CustomerAsync(db, currentUser, customerId, cancellationToken);
        var partyIds = PartyIdsOf(db, customer.Id);
        var documents = tracked ? db.IdentityDocuments : db.IdentityDocuments.AsNoTracking();
        var document = await documents
            .Include(row => row.Files)
            .SingleOrDefaultAsync(row => row.PublicId == documentId && partyIds.Contains(row.PartyId), cancellationToken);
        if (document is null || (document.IsRemoved && !includeRemoved))
        {
            throw new NotFoundException("Identity document", documentId);
        }

        return (customer, document);
    }

    /// <summary>The ids of the parties of the Customer's record.</summary>
    public static IQueryable<int> PartyIdsOf(IApplicationDbContext db, int customerId) =>
        db.DueDiligenceRecords
            .Where(record => record.CustomerId == customerId)
            .SelectMany(record => record.Parties)
            .Select(party => party.Id);

    /// <summary>R14, R19: whether a verification, withdrawn or not, rests on the document.</summary>
    public static Task<bool> InEvidenceAsync(IApplicationDbContext db, int documentId, CancellationToken cancellationToken) =>
        db.IdentityVerificationDocuments.AnyAsync(row => row.DocumentId == documentId, cancellationToken);

    /// <summary><c>{ id, name }</c> of each user of <paramref name="userIds"/>.</summary>
    public static async Task<IReadOnlyDictionary<int, EvidencePersonDto>> PeopleAsync(
        IApplicationDbContext db,
        IEnumerable<int> userIds,
        CancellationToken cancellationToken)
    {
        var ids = userIds.Distinct().ToList();
        return await db.Users.AsNoTracking().IgnoreQueryFilters()
            .Where(user => ids.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => new EvidencePersonDto(user.PublicId, user.Name), cancellationToken);
    }

    /// <summary>The user ids a document item names.</summary>
    public static IEnumerable<int> PeopleOf(IdentityDocument document) =>
        document.Copies.Select(file => file.UploadedByUserId).Append(document.RecordedByUserId);

    /// <summary>R31, R32: the item of a document; <paramref name="fullNumber"/> only for the read of R32.</summary>
    public static IdentityDocumentDto Document(
        IdentityDocument document,
        bool fullNumber,
        bool inEvidence,
        SameNumberDto sameNumber,
        IReadOnlyDictionary<int, EvidencePersonDto> people,
        DateOnly today) => new(
        document.PublicId,
        document.Type.ToString(),
        document.Description,
        document.IssuingCountry,
        document.IssuingCountry is { } code ? CountryName(code) : null,
        fullNumber ? document.Number : document.MaskedNumber(),
        document.IssueDate,
        document.ExpiryDate,
        document.IsExpired(today),
        document.Certification is { } certification
            ? new DocumentCertificationDto(certification.CertifierName, certification.Capacity, certification.CertifiedOn)
            : null,
        inEvidence,
        sameNumber,
        document.Copies
            .Select(file => new IdentityDocumentCopyDto(
                file.PublicId,
                file.ContentType,
                file.SizeBytes,
                Convert.ToHexStringLower(file.Sha256),
                people[file.UploadedByUserId],
                file.UploadedAt))
            .ToList(),
        people[document.RecordedByUserId],
        document.RecordedAt);

    /// <summary>The verifications of <paramref name="partyIds"/>, withdrawn ones too, with their documents, oldest
    /// first.</summary>
    public static async Task<List<IdentityVerification>> VerificationsAsync(
        IApplicationDbContext db,
        IReadOnlyCollection<int> partyIds,
        CancellationToken cancellationToken) =>
        await db.IdentityVerifications.AsNoTracking()
            .Include(row => row.Documents)
            .Where(row => partyIds.Contains(row.PartyId))
            .OrderBy(row => row.RecordedAt).ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);

    /// <summary>R28: the names of what no verification of <paramref name="party"/> covers in
    /// <paramref name="submission"/>, the submission in preparation.</summary>
    public static IReadOnlyList<string> Unverified(
        DueDiligenceParty party,
        DueDiligenceSubmission submission,
        IEnumerable<IdentityVerification> verifications) =>
        IdentityVerification
            .Unverified(verifications.Where(row => row.PartyId == party.Id), submission.ParticularsOf(party))
            .Select(particular => particular.ToString())
            .ToList();

    /// <summary>R31: a verification as it was written.</summary>
    public static IdentityVerificationDto Verification(
        IdentityVerification verification,
        PersonParticulars now,
        IReadOnlyDictionary<int, Guid> documentIds,
        IReadOnlyDictionary<int, EvidencePersonDto> people) => new(
        verification.PublicId,
        verification.Method.ToString(),
        verification.Verifies.Select(particular => particular.ToString()).ToList(),
        new VerifiedParticularsDto(
            verification.FirstName, verification.MiddleNames, verification.FamilyName, verification.DateOfBirth),
        verification.MatchesParticulars(now),
        verification.Documents.Select(document => documentIds[document.DocumentId]).ToList(),
        verification.VerifiedOn,
        verification.Source,
        verification.SourceReference,
        verification.Note,
        new EvidencePersonDto(people[verification.VerifiedByUserId].Id, verification.VerifiedByName),
        verification.RecordedAt,
        verification is { WithdrawnByUserId: { } by, WithdrawnAt: { } at, WithdrawalReason: { } reason }
            ? new VerificationWithdrawalDto(people[by], at, reason)
            : null);

    /// <summary>The user ids a verification item names.</summary>
    public static IEnumerable<int> PeopleOf(IdentityVerification verification) =>
        verification.WithdrawnByUserId is { } by ? [verification.VerifiedByUserId, by] : [verification.VerifiedByUserId];

    public static DateOnly Today(TimeProvider time) => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

    private static string CountryName(string code) =>
        Domain.Instruments.Countries.All.FirstOrDefault(country => country.Code == code)?.Name ?? code;
}
