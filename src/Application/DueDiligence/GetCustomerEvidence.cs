using Microsoft.Extensions.Options;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-evidence R1, R28, R30, R31: <c>GET /users/customers/{customerId}/due-diligence/evidence</c>.
/// Not recorded: it holds no full number and no copy.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
public record GetCustomerEvidenceQuery(Guid CustomerId) : IRequest<CustomerEvidenceDto>;

public class GetCustomerEvidenceQueryHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    IOptions<IdentityDocumentStorageOptions> storage)
    : IRequestHandler<GetCustomerEvidenceQuery, CustomerEvidenceDto>
{
    public async Task<CustomerEvidenceDto> Handle(GetCustomerEvidenceQuery request, CancellationToken cancellationToken)
    {
        var customer = await DueDiligenceReader.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var upload = new EvidenceUploadDto(
            storage.Value.UploadEnabled, storage.Value.MaxFileBytes, IdentityDocumentFile.ContentTypes);
        var record = await DueDiligenceReader.RecordAsync(db, customer.Id, tracked: false, cancellationToken);
        if (record is null)
        {
            return new CustomerEvidenceDto([], upload);
        }

        var partyIds = record.Parties.Select(party => party.Id).ToList();
        var documents = await db.IdentityDocuments.AsNoTracking()
            .Include(row => row.Files)
            .Where(row => partyIds.Contains(row.PartyId) && row.RemovedAt == null)
            .OrderBy(row => row.RecordedAt).ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);
        var people = await EvidenceReader.PeopleAsync(db, documents.SelectMany(EvidenceReader.PeopleOf), cancellationToken);
        var today = EvidenceReader.Today(timeProvider);

        return new CustomerEvidenceDto(
            record.Parties
                .Select(party => new EvidencePartyDto(
                    party.PublicId,
                    party.Kind.ToString(),
                    party.Role.ToString(),
                    EvidenceReader.Unverified(Enum.GetValues<VerifiedParticular>()),
                    documents
                        .Where(document => document.PartyId == party.Id)
                        .Select(document => EvidenceReader.Document(
                            document, fullNumber: false, inEvidence: false, SameNumberDto.None, people, today))
                        .ToList(),
                    []))
                .ToList(),
            upload);
    }
}
