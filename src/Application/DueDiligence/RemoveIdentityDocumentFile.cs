using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-evidence R1, R19: <c>DELETE …/documents/{documentId}/files/{fileId}</c>. The bytes are deleted
/// from the store first, then the copy is marked removed. It carries the ids of the path only (R38).</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
public record RemoveIdentityDocumentFileCommand(Guid CustomerId, Guid DocumentId, Guid FileId) : IRequest;

public class RemoveIdentityDocumentFileCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    IIdentityDocumentStore store)
    : IRequestHandler<RemoveIdentityDocumentFileCommand>
{
    public async Task Handle(RemoveIdentityDocumentFileCommand request, CancellationToken cancellationToken)
    {
        var (_, document) = await EvidenceReader.DocumentAsync(
            db, currentUser, request.CustomerId, request.DocumentId, tracked: true, cancellationToken);
        var file = document.Copies.SingleOrDefault(copy => copy.PublicId == request.FileId)
                   ?? throw new NotFoundException("Copy", request.FileId);

        if (await EvidenceReader.InEvidenceAsync(db, document.Id, cancellationToken))
        {
            throw new DocumentInEvidenceException();
        }

        await store.DeleteIfExistsAsync(file.StorageKey, cancellationToken);
        document.RemoveFile(file.PublicId, inEvidence: false, currentUser.Person!.Id, timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
    }
}
