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
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
public record DownloadIdentityDocumentFileQuery(Guid CustomerId, Guid DocumentId, Guid FileId)
    : IRequest<IdentityDocumentFileContent>;

/// <summary>R20: the bytes, their stored type and the name of the attachment, made of the copy's id.</summary>
public sealed record IdentityDocumentFileContent(byte[] Content, string ContentType, string FileName);

public class DownloadIdentityDocumentFileQueryHandler
    : IRequestHandler<DownloadIdentityDocumentFileQuery, IdentityDocumentFileContent>
{
    public Task<IdentityDocumentFileContent> Handle(
        DownloadIdentityDocumentFileQuery request,
        CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }
}
