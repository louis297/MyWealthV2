using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-evidence R1, R32, R34: <c>GET …/due-diligence/documents/{documentId}</c>, the one response that holds a
/// full document number. A query, because it returns what the caller asked for; the row it writes is the platform's own
/// record of the asking, committed before anything is returned.
/// </summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
public record GetIdentityDocumentQuery(Guid CustomerId, Guid DocumentId) : IRequest<IdentityDocumentDto>;

public class GetIdentityDocumentQueryHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<GetIdentityDocumentQuery, IdentityDocumentDto>
{
    public async Task<IdentityDocumentDto> Handle(GetIdentityDocumentQuery request, CancellationToken cancellationToken)
    {
        var (customer, document) = await EvidenceReader.DocumentAsync(
            db, currentUser, request.CustomerId, request.DocumentId, tracked: false, cancellationToken);
        db.DocumentReads.Add(DocumentRead.OfNumber(
            customer.TenantId!.Value, document.Id, currentUser.Person!.Id, timeProvider.GetUtcNow()));
        await db.SaveChangesAsync(cancellationToken);

        var inEvidence = await EvidenceReader.InEvidenceAsync(db, document.Id, cancellationToken);
        var people = await EvidenceReader.PeopleAsync(db, EvidenceReader.PeopleOf(document), cancellationToken);
        var sameNumber = await EvidenceReader.SameNumberAsync(db, currentUser, customer, [document], cancellationToken);
        return EvidenceReader.Document(
            document,
            fullNumber: true,
            inEvidence,
            sameNumber.GetValueOrDefault(document.Id, SameNumberDto.None),
            people,
            EvidenceReader.Today(timeProvider));
    }
}
