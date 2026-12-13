using System.Security.Cryptography;
using System.Text.Json.Serialization;
using FluentValidation.Results;
using Microsoft.Extensions.Options;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-evidence R1, R15 to R18: <c>POST …/due-diligence/documents/{documentId}/files</c>. The body is the
/// bytes of one file; no file name arrives. A class whose <see cref="ToString"/> names the Customer and the document
/// only, never a byte (R38).
/// </summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
public class UploadIdentityDocumentFileCommand : IRequest<Guid>
{
    public Guid CustomerId { get; init; }

    public Guid DocumentId { get; init; }

    /// <summary>The <c>Content-Type</c> header as sent, or <c>null</c>.</summary>
    [JsonIgnore]
    public string? ContentType { get; init; }

    /// <summary>The body. The handler reads it up to the limit and stops.</summary>
    [JsonIgnore]
    public Stream Content { get; init; } = Stream.Null;

    public override string ToString() =>
        $"{nameof(UploadIdentityDocumentFileCommand)} {{ CustomerId = {CustomerId}, DocumentId = {DocumentId} }}";
}

public class UploadIdentityDocumentFileCommandHandler
    : IRequestHandler<UploadIdentityDocumentFileCommand, Guid>
{
    public Task<Guid> Handle(UploadIdentityDocumentFileCommand request, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }
}
