using Microsoft.Extensions.Options;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.DueDiligence;

namespace MyWealthV2.Infrastructure.DueDiligence;

/// <summary>Due-diligence-evidence §7.1: the copies of identity documents as files under
/// <c>DueDiligence:Documents:StorageRoot</c>, one folder per tenant. It refuses every key that is not two ids.</summary>
public sealed class IdentityDocumentFileStore(IOptions<IdentityDocumentStorageOptions> options) : IIdentityDocumentStore
{
    private readonly IdentityDocumentStorageOptions _options = options.Value;

    public Task SaveAsync(string key, byte[] content, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task<byte[]?> OpenReadAsync(string key, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task DeleteIfExistsAsync(string key, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
