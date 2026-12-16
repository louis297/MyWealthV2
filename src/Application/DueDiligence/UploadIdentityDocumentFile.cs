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
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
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

public class UploadIdentityDocumentFileCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    IIdentityDocumentStore store,
    IOptions<IdentityDocumentStorageOptions> storage)
    : IRequestHandler<UploadIdentityDocumentFileCommand, Guid>
{
    public async Task<Guid> Handle(UploadIdentityDocumentFileCommand request, CancellationToken cancellationToken)
    {
        var (customer, document) = await EvidenceReader.DocumentAsync(
            db, currentUser, request.CustomerId, request.DocumentId, tracked: true, cancellationToken);
        if (!storage.Value.UploadEnabled)
        {
            throw new DocumentUploadOffException();
        }

        var contentType = FileSignature.ContentTypeOf(request.ContentType) ?? throw new UnsupportedMediaTypeException();
        var bytes = await ReadAsync(request.Content, storage.Value.MaxFileBytes, cancellationToken);
        if (bytes.Length == 0)
        {
            throw Refused("Content", FileSignature.EmptyMessage);
        }

        if (!FileSignature.Matches(contentType, bytes))
        {
            throw Refused("Content", FileSignature.ContentMessage);
        }

        if (document.Copies.Count >= IdentityDocument.MaxFiles)
        {
            throw Refused("Files", IdentityDocument.FilesMessage);
        }

        var tenantPublicId = await db.Tenants.AsNoTracking()
            .Where(tenant => tenant.Id == customer.TenantId)
            .Select(tenant => tenant.PublicId)
            .SingleAsync(cancellationToken);
        var fileId = Guid.NewGuid();
        var key = IdentityDocumentStorageOptions.KeyOf(tenantPublicId, fileId);
        document.AddFile(
            fileId, contentType, bytes.Length, SHA256.HashData(bytes), key, currentUser.Person!.Id, timeProvider.GetUtcNow());

        // §7.1: the bytes first, then the row; the bytes go again when the row is not written.
        await store.SaveAsync(key, bytes, cancellationToken);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            await store.DeleteIfExistsAsync(key, CancellationToken.None);
            throw;
        }

        return fileId;
    }

    /// <summary>R16: reads at most <paramref name="limit"/> bytes, and stops at the first byte more.</summary>
    private static async Task<byte[]> ReadAsync(Stream content, int limit, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await content.ReadAsync(chunk.AsMemory(0, (int)Math.Min(chunk.Length, limit + 1L - buffer.Length)), cancellationToken)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > limit)
            {
                throw new PayloadTooLargeException();
            }
        }

        return buffer.ToArray();
    }

    private static Common.Exceptions.ValidationException Refused(string field, string message) =>
        new([new ValidationFailure(field, message)]);
}
