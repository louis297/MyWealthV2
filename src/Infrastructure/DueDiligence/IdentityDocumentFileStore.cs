using Microsoft.Extensions.Options;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.DueDiligence;

namespace MyWealthV2.Infrastructure.DueDiligence;

/// <summary>Due-diligence-evidence §7.1: the copies of identity documents as files under
/// <c>DueDiligence:Documents:StorageRoot</c>, one folder per tenant. It refuses every key that is not two ids, so no
/// path it touches names a person. It logs nothing.</summary>
public sealed class IdentityDocumentFileStore(IOptions<IdentityDocumentStorageOptions> options) : IIdentityDocumentStore
{
    private readonly IdentityDocumentStorageOptions _options = options.Value;

    public async Task SaveAsync(string key, byte[] content, CancellationToken cancellationToken)
    {
        var path = Resolve(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await stream.WriteAsync(content, cancellationToken);
    }

    public async Task<byte[]?> OpenReadAsync(string key, CancellationToken cancellationToken)
    {
        var path = Resolve(key);
        try
        {
            return await File.ReadAllBytesAsync(path, cancellationToken);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    public Task DeleteIfExistsAsync(string key, CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        var path = Resolve(key);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    private string Resolve(string key)
    {
        if (string.IsNullOrWhiteSpace(_options.StorageRoot))
        {
            throw new InvalidOperationException($"{IdentityDocumentStorageOptions.StorageRootKey} is not configured.");
        }

        var parts = key.Split('/');
        if (parts.Length != 2
            || parts[0].Length != 36
            || parts[1].Length != 36
            || !Guid.TryParseExact(parts[0], "D", out var tenant)
            || !Guid.TryParseExact(parts[1], "D", out var file))
        {
            throw new ArgumentException("The key is not a key of the document store.", nameof(key));
        }

        return Path.Combine(_options.StorageRoot, tenant.ToString("D"), file.ToString("D"));
    }
}
