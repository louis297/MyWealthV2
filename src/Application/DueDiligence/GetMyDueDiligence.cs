using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-records R24: <c>GET /users/me/due-diligence</c>, the caller's own particulars and what is
/// missing when the caller is a Customer; any other role → 404.</summary>
[Authorize(Policy = Policies.UsersMe)]
public record GetMyDueDiligenceQuery : IRequest<MyDueDiligenceDto>;

public class GetMyDueDiligenceQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetMyDueDiligenceQuery, MyDueDiligenceDto>
{
    public async Task<MyDueDiligenceDto> Handle(GetMyDueDiligenceQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.Role != UserRole.Customer || currentUser.Person is not { } person)
        {
            throw new NotFoundException("Due diligence record", currentUser.PublicId ?? Guid.Empty);
        }

        var record = await DueDiligenceReader.RecordAsync(db, person.Id, tracked: false, cancellationToken);
        if (record is null)
        {
            return new MyDueDiligenceDto(null, [], DueDiligenceReader.Names(DueDiligenceRecord.MissingWithoutRecord), null);
        }

        var submission = record.CurrentSubmission;
        var partyIds = record.Parties.Select(party => party.Id).ToList();
        var verifications = await EvidenceReader.VerificationsAsync(db, partyIds, cancellationToken);
        var documents = await db.IdentityDocuments.AsNoTracking()
            .Where(row => partyIds.Contains(row.PartyId) && row.RemovedAt == null)
            .OrderBy(row => row.RecordedAt).ThenBy(row => row.Id)
            .Select(row => new { row.PartyId, row.Type, row.RecordedAt })
            .ToListAsync(cancellationToken);
        return new MyDueDiligenceDto(
            record.HolderKind.ToString(),
            record.Parties
                .Select(party => new MyDueDiligencePartyDto(
                    party.Kind.ToString(),
                    party.Role.ToString(),
                    DueDiligenceReader.Person(submission.ParticularsOf(party)),
                    EvidenceReader.Unverified(party, submission, verifications),
                    documents
                        .Where(document => document.PartyId == party.Id)
                        .Select(document => new MyIdentityDocumentDto(document.Type.ToString(), document.RecordedAt))
                        .ToList()))
                .ToList(),
            DueDiligenceReader.Names(record.Missing()),
            submission.UpdatedAt);
    }
}
