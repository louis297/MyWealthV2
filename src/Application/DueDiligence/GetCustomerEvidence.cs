using Microsoft.Extensions.Options;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-evidence R1, R28, R30, R31: <c>GET /users/customers/{customerId}/due-diligence/evidence</c>.
/// Not recorded: it holds no full number and no copy.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
public record GetCustomerEvidenceQuery(Guid CustomerId) : IRequest<CustomerEvidenceDto>;

public class GetCustomerEvidenceQueryHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    IOptions<IdentityDocumentStorageOptions> storage,
    IIdentityCheckConnections identityCheckConnections)
    : IRequestHandler<GetCustomerEvidenceQuery, CustomerEvidenceDto>
{
    public async Task<CustomerEvidenceDto> Handle(GetCustomerEvidenceQuery request, CancellationToken cancellationToken)
    {
        var customer = await DueDiligenceReader.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var upload = new EvidenceUploadDto(
            storage.Value.UploadEnabled, storage.Value.MaxFileBytes, IdentityDocumentFile.ContentTypes);
        var provider = await EvidenceReader.IdentityCheckProviderAsync(
            db, identityCheckConnections, customer.TenantId, cancellationToken);
        var record = await DueDiligenceReader.RecordAsync(db, customer.Id, tracked: false, cancellationToken);
        if (record is null)
        {
            return new CustomerEvidenceDto([], upload) { IdentityCheckProvider = provider };
        }

        var partyIds = record.Parties.Select(party => party.Id).ToList();
        var documents = await db.IdentityDocuments.AsNoTracking()
            .Include(row => row.Files)
            .Where(row => partyIds.Contains(row.PartyId) && row.RemovedAt == null)
            .OrderBy(row => row.RecordedAt).ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);
        var verifications = await EvidenceReader.VerificationsAsync(db, partyIds, cancellationToken);
        var documentIds = await db.IdentityDocuments.AsNoTracking()
            .Where(row => partyIds.Contains(row.PartyId))
            .ToDictionaryAsync(row => row.Id, row => row.PublicId, cancellationToken);
        var inEvidence = verifications.SelectMany(row => row.Documents).Select(row => row.DocumentId).ToHashSet();
        var checks = await EvidenceReader.IdentityChecksAsync(db, partyIds, cancellationToken);
        var checkDocuments = await EvidenceReader.IdentityCheckDocumentsAsync(db, checks, cancellationToken);
        var checkIds = checks.ToDictionary(check => check.Id, check => check.PublicId);
        var checksInEvidence = verifications.SelectMany(row => row.IdentityChecks).Select(row => row.IdentityCheckId).ToHashSet();
        var receiptIds = await EvidenceReader.ReceiptIdsAsync(db, verifications, cancellationToken);
        var arrangements = await EvidenceReader.ArrangementsAsync(db, verifications, cancellationToken);
        var submissionNumbers = record.Submissions.ToDictionary(row => row.Id, row => row.Number);
        var people = await EvidenceReader.PeopleAsync(
            db,
            documents.SelectMany(EvidenceReader.PeopleOf)
                .Concat(verifications.SelectMany(EvidenceReader.PeopleOf))
                .Concat(checks.SelectMany(EvidenceReader.PeopleOf)),
            cancellationToken);
        var today = EvidenceReader.Today(timeProvider);
        var submission = record.CurrentSubmission;
        var sameNumber = await EvidenceReader.SameNumberAsync(db, currentUser, customer, documents, cancellationToken);

        return new CustomerEvidenceDto(
            record.PartiesIn(submission).Concat(record.FormerParties)
                .Select(party => new EvidencePartyDto(
                    party.PublicId,
                    party.Kind.ToString(),
                    party.Role.ToString(),
                    EvidenceReader.Unverified(party, submission, verifications),
                    documents
                        .Where(document => document.PartyId == party.Id)
                        .Select(document => EvidenceReader.Document(
                            document,
                            fullNumber: false,
                            inEvidence.Contains(document.Id),
                            sameNumber.GetValueOrDefault(document.Id, SameNumberDto.None),
                            people,
                            today))
                        .ToList(),
                    verifications
                        .Where(verification => verification.PartyId == party.Id)
                        .Select(verification => EvidenceReader.Verification(
                            verification,
                            submission.PartyParticularsOf(party),
                            EvidenceReader.RelationshipOf(party, submission),
                            documentIds,
                            people,
                            checkIds,
                            receiptIds,
                            arrangements))
                        .ToList())
                {
                    IdentityChecks = checks
                        .Where(check => check.PartyId == party.Id)
                        .Select(check => EvidenceReader.IdentityCheck(
                            check,
                            submissionNumbers[check.SubmissionId],
                            submission.ParticularsOf(party),
                            checkDocuments,
                            people,
                            checksInEvidence.Contains(check.Id)))
                        .ToList(),
                    LinkOpen = submission.Holds(party) && EvidenceReader.LinkOpen(party, submission, verifications),
                    Former = !submission.Holds(party),
                    Name = submission.Holds(party) ? null : FormerName(record, party),
                    UnderDueDiligence = submission.Holds(party) ? record.UnderDueDiligence(party) : null,
                    ReliedOn = submission.Holds(party) && EvidenceReader.ReliedOn(party, submission, verifications),
                    RelianceRecordsAwaited = submission.Holds(party)
                                             && EvidenceReader.RelianceRecordsAwaited(party, submission, verifications)
                })
                .ToList(),
            upload)
        {
            IdentityCheckProvider = provider
        };
    }

    /// <summary>Due-diligence-entities R43: the name of a former party in the latest submission that holds it, a
    /// person's names with one space between them or an entity's legal name, as the due diligence file prints it; null
    /// when no submission holds it or it has no name there.</summary>
    private static string? FormerName(DueDiligenceRecord record, DueDiligenceParty party)
    {
        var latest = record.Submissions.Where(row => row.Holds(party)).MaxBy(row => row.Number);
        if (latest is null)
        {
            return null;
        }

        if (party.Kind == PartyKind.Entity)
        {
            return latest.EntityOf(party)?.LegalName;
        }

        var person = latest.ParticularsOf(party);
        var name = string.Join(' ', new[] { person.FirstName, person.MiddleNames, person.FamilyName }
            .Where(part => !string.IsNullOrWhiteSpace(part)));
        return name.Length == 0 ? null : name;
    }
}
