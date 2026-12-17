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

    /// <summary>Due-diligence-identity-checks R26: whether a pending identity check names the document.</summary>
    public static Task<bool> NamedByPendingCheckAsync(IApplicationDbContext db, int documentId, CancellationToken cancellationToken) =>
        db.DueDiligenceIdentityChecks.AnyAsync(
            check => check.DocumentId == documentId && check.Status == IdentityCheckStatus.Pending, cancellationToken);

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

    /// <summary>
    /// R30: for each of <paramref name="documents"/>, the other Customers of the Tenant with a document of the same type,
    /// issuing country and normalised number that is not removed. A TenantAdmin reads every one; an Adviser reads their
    /// own, and learns only that another exists. A document with no number matches nothing.
    /// </summary>
    public static async Task<IReadOnlyDictionary<int, SameNumberDto>> SameNumberAsync(
        IApplicationDbContext db,
        ICurrentUser currentUser,
        User customer,
        IReadOnlyCollection<IdentityDocument> documents,
        CancellationToken cancellationToken)
    {
        var numbers = documents
            .Select(document => document.NumberNormalized)
            .OfType<string>()
            .Where(number => number.Length > 0)
            .Distinct()
            .ToList();
        if (numbers.Count == 0)
        {
            return new Dictionary<int, SameNumberDto>();
        }

        var tenantId = customer.TenantId;
        var matches = await (
                from document in db.IdentityDocuments.AsNoTracking()
                where document.TenantId == tenantId
                      && document.RemovedAt == null
                      && document.NumberNormalized != null
                      && numbers.Contains(document.NumberNormalized)
                from record in db.DueDiligenceRecords
                where record.CustomerId != customer.Id && record.Parties.Any(party => party.Id == document.PartyId)
                join user in db.Users on record.CustomerId equals user.Id
                select new
                {
                    document.Type,
                    document.IssuingCountry,
                    document.NumberNormalized,
                    user.Id,
                    user.PublicId,
                    user.Name,
                    user.AdviserId
                })
            .ToListAsync(cancellationToken);
        var assignedAdviserId = Users.CustomerScope.AssignedAdviserInternalId(currentUser);
        return documents.ToDictionary(
            document => document.Id,
            document =>
            {
                var same = matches
                    .Where(match => match.Type == document.Type
                                    && match.IssuingCountry == document.IssuingCountry
                                    && match.NumberNormalized == document.NumberNormalized
                                    && !string.IsNullOrEmpty(document.NumberNormalized))
                    .DistinctBy(match => match.Id)
                    .ToList();
                var readable = same.Where(match => assignedAdviserId is null || match.AdviserId == assignedAdviserId).ToList();
                return new SameNumberDto(
                    readable.OrderBy(match => match.Name, StringComparer.Ordinal).ThenBy(match => match.Id)
                        .Select(match => new EvidencePersonDto(match.PublicId, match.Name))
                        .ToList(),
                    readable.Count < same.Count);
            });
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
        document.Group.ToString(),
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
            .Include(row => row.IdentityChecks)
            .Where(row => partyIds.Contains(row.PartyId))
            .OrderBy(row => row.RecordedAt).ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);

    /// <summary>Due-diligence-enhanced R23: the relationship a verification of <paramref name="party"/> reads, which is
    /// the Customer party's only.</summary>
    public static DueDiligenceRelationship? RelationshipOf(DueDiligenceParty party, DueDiligenceSubmission submission) =>
        party.Role == PartyRole.Customer ? submission.Relationship : null;

    /// <summary>R28; due-diligence-enhanced R17: the names of what the level of <paramref name="submission"/>, the
    /// current one, asks for on <paramref name="party"/> and no verification covers.</summary>
    public static IReadOnlyList<string> Unverified(
        DueDiligenceParty party,
        DueDiligenceSubmission submission,
        IEnumerable<IdentityVerification> verifications) =>
        IdentityVerification
            .Unverified(
                verifications.Where(row => row.PartyId == party.Id),
                submission.PartyParticularsOf(party),
                submission.AsksFor(party),
                RelationshipOf(party, submission))
            .Select(particular => particular.ToString())
            .ToList();

    /// <summary>Due-diligence-reliance R32, R33: a verification by reliance in force covers something of
    /// <paramref name="party"/>, as <paramref name="submission"/> holds it.</summary>
    public static bool ReliedOn(
        DueDiligenceParty party,
        DueDiligenceSubmission submission,
        IEnumerable<IdentityVerification> verifications)
    {
        var now = submission.PartyParticularsOf(party);
        var relationship = RelationshipOf(party, submission);
        return ByRelianceCovering(party, now, relationship, verifications).Any();
    }

    /// <summary>Due-diligence-reliance R32: the verifications by reliance in force of <paramref name="party"/> that
    /// cover something of it.</summary>
    public static IEnumerable<IdentityVerification> ByRelianceCovering(
        DueDiligenceParty party,
        PartyParticulars now,
        DueDiligenceRelationship? relationship,
        IEnumerable<IdentityVerification> verifications) =>
        verifications.Where(row => row.PartyId == party.Id
                                   && row.Method == VerificationMethod.Reliance
                                   && row.IsInForce
                                   && row.Verifies.Any(particular => row.Covers(particular, now, relationship)));

    /// <summary>Due-diligence-reliance R32: the arrangements that <paramref name="verifications"/> name, under the
    /// tenant filter.</summary>
    public static async Task<IReadOnlyDictionary<int, RelianceArrangement>> ArrangementsAsync(
        IApplicationDbContext db,
        IEnumerable<IdentityVerification> verifications,
        CancellationToken cancellationToken)
    {
        var ids = verifications.Select(row => row.RelianceArrangementId).OfType<int>().Distinct().ToList();
        return ids.Count == 0
            ? new Dictionary<int, RelianceArrangement>()
            : await db.RelianceArrangements.AsNoTracking()
                .Where(arrangement => ids.Contains(arrangement.Id))
                .ToDictionaryAsync(arrangement => arrangement.Id, cancellationToken);
    }

    /// <summary>Due-diligence-reliance R32: the arrangement of a verification by reliance with the firm name it kept,
    /// and the basis and the end of the arrangement now; null for another method.</summary>
    public static VerificationRelianceDto? Reliance(
        IdentityVerification verification,
        IReadOnlyDictionary<int, RelianceArrangement> arrangements,
        IReadOnlyDictionary<int, Guid> documentIds,
        IReadOnlyDictionary<int, EvidencePersonDto> people) =>
        verification.RelianceArrangementId is { } id && arrangements[id] is var arrangement
            ? new VerificationRelianceDto(new RelianceArrangementRefDto(
                arrangement.PublicId, verification.RelianceFirmName!, arrangement.Basis.ToString(), arrangement.EndedOn))
            {
                Records = new RelianceRecordsDto(
                    verification.RecordsState!.Value.ToString(),
                    verification.RecordsRequestedOn,
                    verification.RecordsRequestedByUserId is { } requestedBy
                        ? new EvidencePersonDto(people[requestedBy].Id, verification.RecordsRequestedByName!)
                        : null,
                    verification.RecordsReceivedOn,
                    verification.RecordsReceivedByUserId is { } receivedBy
                        ? new EvidencePersonDto(people[receivedBy].Id, verification.RecordsReceivedByName!)
                        : null,
                    verification.RecordsNote,
                    verification.Documents.Where(document => document.WithRecords)
                        .Select(document => documentIds[document.DocumentId])
                        .ToList())
            }
            : null;

    /// <summary>Due-diligence-reliance R32, R33: such a verification of <paramref name="party"/> has verification
    /// records that are requested and have not come.</summary>
    public static bool RelianceRecordsAwaited(
        DueDiligenceParty party,
        DueDiligenceSubmission submission,
        IEnumerable<IdentityVerification> verifications) =>
        ByRelianceCovering(party, submission.PartyParticularsOf(party), RelationshipOf(party, submission), verifications)
            .Any(row => row.RecordsState == RelianceRecordsState.Requested);

    /// <summary>Due-diligence-identity-checks R30: whether <paramref name="party"/> has an open link, as the current
    /// submission holds it; the staff read and the evidence read call it.</summary>
    public static bool LinkOpen(
        DueDiligenceParty party,
        DueDiligenceSubmission submission,
        IEnumerable<IdentityVerification> verifications) =>
        VerificationLinks.LinkOpen(
            verifications.Where(row => row.PartyId == party.Id),
            submission.PartyParticularsOf(party),
            RelationshipOf(party, submission));

    /// <summary>Due-diligence-identity-checks R27 to R29, §8.1: the link of a verification, with what its completion
    /// kept; <paramref name="transactions"/> gives the PublicId of a receipt.</summary>
    public static VerificationLinkDto? Link(
        IdentityVerification verification,
        IReadOnlyDictionary<int, EvidencePersonDto> people,
        IReadOnlyDictionary<int, Guid> transactions) =>
        verification.Link is { } link
            ? new VerificationLinkDto(
                link.Mechanism.ToString(),
                link.Note,
                link.IsOpen,
                link.Completed is { } completed
                    ? new LinkCompletionDto(
                        completed.On,
                        new EvidencePersonDto(people[completed.ByUserId].Id, completed.ByName),
                        completed.At,
                        completed.Note,
                        completed.Receipt is { } receipt
                            ? new LinkReceiptDto(
                                transactions[receipt.TransactionId], receipt.ValueDate, receipt.PayerName, receipt.PayerAccount)
                            : null)
                    : null)
            : null;

    /// <summary>The PublicIds of the receipts the links of <paramref name="verifications"/> name.</summary>
    public static async Task<IReadOnlyDictionary<int, Guid>> ReceiptIdsAsync(
        IApplicationDbContext db,
        IEnumerable<IdentityVerification> verifications,
        CancellationToken cancellationToken)
    {
        var ids = verifications.Select(row => row.LinkReceiptTransactionId).OfType<int>().Distinct().ToList();
        return ids.Count == 0
            ? new Dictionary<int, Guid>()
            : await db.Transactions.AsNoTracking()
                .Where(transaction => ids.Contains(transaction.Id))
                .ToDictionaryAsync(transaction => transaction.Id, transaction => transaction.PublicId, cancellationToken);
    }

    /// <summary>R31; due-diligence-enhanced R36: a verification as it was written, with the address and the sources it
    /// kept.</summary>
    public static IdentityVerificationDto Verification(
        IdentityVerification verification,
        PartyParticulars now,
        DueDiligenceRelationship? relationship,
        IReadOnlyDictionary<int, Guid> documentIds,
        IReadOnlyDictionary<int, EvidencePersonDto> people,
        IReadOnlyDictionary<int, Guid> identityCheckIds,
        IReadOnlyDictionary<int, Guid> receiptIds,
        IReadOnlyDictionary<int, RelianceArrangement> arrangements) => new(
        verification.PublicId,
        verification.Method.ToString(),
        verification.Verifies.Select(particular => particular.ToString()).ToList(),
        new VerifiedParticularsDto(
            verification.FirstName,
            verification.MiddleNames,
            verification.FamilyName,
            verification.DateOfBirth,
            verification.VerifiedAddress is { } address
                ? new DueDiligenceAddressDto(address.Lines, address.Country, CountryName(address.Country))
                : null,
            verification.SourceOfWealth,
            verification.SourceOfFunds)
        {
            LegalName = verification.LegalName,
            RegistrationNumber = verification.RegistrationNumber,
            LegalForm = verification.LegalForm,
            Country = verification.Country,
            CountryName = verification.Country is { } country ? CountryName(country) : null,
            FormedOn = verification.FormedOn,
            Structure = verification.Structure,
            Authority = verification.Authority
        },
        verification.MatchesParticulars(now, relationship),
        verification.Documents.Select(document => documentIds[document.DocumentId]).ToList(),
        verification.VerifiedOn,
        verification.Source,
        verification.SourceReference,
        verification.Note,
        new EvidencePersonDto(people[verification.VerifiedByUserId].Id, verification.VerifiedByName),
        verification.RecordedAt,
        verification is { WithdrawnByUserId: { } by, WithdrawnAt: { } at, WithdrawalReason: { } reason }
            ? new VerificationWithdrawalDto(people[by], at, reason)
            : null)
    {
        IdentityChecks = verification.IdentityChecks.Select(check => identityCheckIds[check.IdentityCheckId]).ToList(),
        Link = Link(verification, people, receiptIds),
        Reliance = Reliance(verification, arrangements, documentIds, people)
    };

    /// <summary>The user ids a verification item names.</summary>
    public static IEnumerable<int> PeopleOf(IdentityVerification verification) =>
        new[]
        {
            verification.VerifiedByUserId, verification.WithdrawnByUserId, verification.LinkCompletedByUserId,
            verification.RecordsRequestedByUserId, verification.RecordsReceivedByUserId
        }.OfType<int>();

    /// <summary>Due-diligence-identity-checks R32: the identity checks of <paramref name="partyIds"/>, with their
    /// results, oldest first.</summary>
    public static async Task<List<DueDiligenceIdentityCheck>> IdentityChecksAsync(
        IApplicationDbContext db,
        IReadOnlyCollection<int> partyIds,
        CancellationToken cancellationToken) =>
        await db.DueDiligenceIdentityChecks.AsNoTracking()
            .Include(row => row.Results)
            .Where(row => partyIds.Contains(row.PartyId))
            .OrderBy(row => row.RequestedAt).ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);

    /// <summary>Due-diligence-identity-checks R11, R26: the documents <paramref name="checks"/> name, removed ones
    /// too.</summary>
    public static async Task<IReadOnlyDictionary<int, IdentityCheckDocumentDto>> IdentityCheckDocumentsAsync(
        IApplicationDbContext db,
        IEnumerable<DueDiligenceIdentityCheck> checks,
        CancellationToken cancellationToken)
    {
        var ids = checks.Select(check => check.DocumentId).OfType<int>().Distinct().ToList();
        return await db.IdentityDocuments.AsNoTracking()
            .Where(document => ids.Contains(document.Id))
            .Select(document => new { document.Id, document.PublicId, document.Type, document.IssuingCountry, document.RemovedAt })
            .ToDictionaryAsync(
                document => document.Id,
                document => new IdentityCheckDocumentDto(
                    document.PublicId,
                    document.Type.ToString(),
                    document.RemovedAt == null ? document.IssuingCountry : null,
                    document.RemovedAt != null),
                cancellationToken);
    }

    /// <summary>The user ids an identity check item names.</summary>
    public static IEnumerable<int> PeopleOf(DueDiligenceIdentityCheck check) =>
        check.CancelledByUserId is { } by ? [check.RequestedByUserId, by] : [check.RequestedByUserId];

    /// <summary>Due-diligence-identity-checks R32, §8.1: the item of a check. <paramref name="now"/> is what the
    /// current submission holds of its party, for <c>matchesParticulars</c> (R15).</summary>
    public static IdentityCheckDto IdentityCheck(
        DueDiligenceIdentityCheck check,
        int submissionNumber,
        PersonParticulars now,
        IReadOnlyDictionary<int, IdentityCheckDocumentDto> documents,
        IReadOnlyDictionary<int, EvidencePersonDto> people,
        bool inEvidence) => new(
        check.PublicId,
        check.Status.ToString(),
        new IdentityCheckCheckedDto(check.FirstName, check.MiddleNames, check.FamilyName, check.DateOfBirth),
        submissionNumber,
        check.IsOf(now),
        check.DocumentId is { } documentId ? documents[documentId] : null,
        new IdentityCheckConsentDto(check.ConsentGivenOn, check.ConsentHow),
        check.Connection,
        check.ProviderCountry,
        Domain.Instruments.Countries.NameOf(check.ProviderCountry),
        new EvidencePersonDto(people[check.RequestedByUserId].Id, check.RequestedByName),
        check.RequestedAt,
        check.Attempts,
        check.LastAttemptAt,
        check.LastFailure?.ToString(),
        check.AnsweredAt,
        check.Reference,
        check.Results
            .OrderBy(result => result.Position)
            .Select(result => new IdentityCheckResultDto(
                result.Source,
                result.Name.ToString(),
                result.DateOfBirth.ToString(),
                result.Document.ToString(),
                result.Detail))
            .ToList(),
        check is { CancelledByUserId: { } by, CancelledByName: { } name, CancelledAt: { } at }
            ? new IdentityCheckCancelledDto(new EvidencePersonDto(people[by].Id, name), at)
            : null,
        inEvidence);

    /// <summary>Due-diligence-identity-checks R32: the Tenant's connection with its country, or null when the Tenant
    /// has none or this host does not know it.</summary>
    public static async Task<IdentityCheckProviderDto?> IdentityCheckProviderAsync(
        IApplicationDbContext db,
        IIdentityCheckConnections connections,
        int? tenantId,
        CancellationToken cancellationToken)
    {
        var connection = await db.Tenants.AsNoTracking()
            .Where(tenant => tenant.Id == tenantId)
            .Select(tenant => tenant.IdentityCheckConnection)
            .SingleOrDefaultAsync(cancellationToken);
        return connections.Find(connection) is { } found
            ? new IdentityCheckProviderDto(found.Name, found.Country, Domain.Instruments.Countries.NameOf(found.Country))
            : null;
    }

    public static DateOnly Today(TimeProvider time) => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

    private static string CountryName(string code) =>
        Domain.Instruments.Countries.All.FirstOrDefault(country => country.Code == code)?.Name ?? code;
}
