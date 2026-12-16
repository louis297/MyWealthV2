using System.Security.Cryptography;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-evidence R1, R20, R34: <c>GET …/documents/{documentId}/files/{fileId}/content</c>. The read is recorded
/// first; then the bytes are read and their SHA-256 compared with the stored one. Works with the upload off.
/// </summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
public record DownloadIdentityDocumentFileQuery(Guid CustomerId, Guid DocumentId, Guid FileId)
    : IRequest<IdentityDocumentFileContent>;

/// <summary>R20: the bytes, their stored type and the name of the attachment, made of the copy's id.</summary>
public sealed record IdentityDocumentFileContent(byte[] Content, string ContentType, string FileName);

public class DownloadIdentityDocumentFileQueryHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    IIdentityDocumentStore store)
    : IRequestHandler<DownloadIdentityDocumentFileQuery, IdentityDocumentFileContent>
{
    public async Task<IdentityDocumentFileContent> Handle(
        DownloadIdentityDocumentFileQuery request,
        CancellationToken cancellationToken)
    {
        var (customer, document) = await EvidenceReader.DocumentAsync(
            db, currentUser, request.CustomerId, request.DocumentId, tracked: false, cancellationToken);
        var file = document.Copies.SingleOrDefault(copy => copy.PublicId == request.FileId)
                   ?? throw new NotFoundException("Copy", request.FileId);

        // R34: the read is committed before anything is returned.
        db.DocumentReads.Add(DocumentRead.OfCopy(
            customer.TenantId!.Value, document.Id, file.Id, currentUser.Person!.Id, timeProvider.GetUtcNow()));
        await db.SaveChangesAsync(cancellationToken);

        var bytes = await store.OpenReadAsync(file.StorageKey, cancellationToken);
        if (bytes is null || !SHA256.HashData(bytes).AsSpan().SequenceEqual(file.Sha256))
        {
            throw new DocumentCopyUnavailableException();
        }

        return new IdentityDocumentFileContent(
            bytes, file.ContentType, file.PublicId.ToString("D") + IdentityDocumentFile.ExtensionOf(file.ContentType));
    }
}
