using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-evidence R1, R14: <c>DELETE …/due-diligence/documents/{documentId}</c>. It carries the ids of
/// the path only, which is all the request log prints (R38).</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
public record RemoveIdentityDocumentCommand(Guid CustomerId, Guid DocumentId) : IRequest;

public class RemoveIdentityDocumentCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    IIdentityDocumentStore store)
    : IRequestHandler<RemoveIdentityDocumentCommand>
{
    public async Task Handle(RemoveIdentityDocumentCommand request, CancellationToken cancellationToken)
    {
        var (_, document) = await EvidenceReader.DocumentAsync(
            db, currentUser, request.CustomerId, request.DocumentId, tracked: true, cancellationToken);
        if (await EvidenceReader.InEvidenceAsync(db, document.Id, cancellationToken))
        {
            throw new DocumentInEvidenceException();
        }

        // R14: the bytes of every copy go from the store first.
        foreach (var file in document.Copies)
        {
            await store.DeleteIfExistsAsync(file.StorageKey, cancellationToken);
        }

        document.Remove(inEvidence: false, currentUser.Person!.Id, timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
    }
}
