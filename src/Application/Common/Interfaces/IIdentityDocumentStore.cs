namespace MyWealthV2.Application.Common.Interfaces;

/// <summary>
/// Due-diligence-evidence §7.1: the store of the copies of identity documents, on <c>webapi</c> only. A port of its
/// own beside <see cref="IReportFileStore"/>, sharing nothing with it. A key is <c>{tenantPublicId}/{filePublicId}</c>,
/// two ids in the <c>D</c> format: it names no person, no Customer, no document type and no file name.
/// </summary>
public interface IIdentityDocumentStore
{
    Task SaveAsync(string key, byte[] content, CancellationToken cancellationToken);

    /// <summary>The bytes under <paramref name="key"/>, or <c>null</c> when it holds none.</summary>
    Task<byte[]?> OpenReadAsync(string key, CancellationToken cancellationToken);

    Task DeleteIfExistsAsync(string key, CancellationToken cancellationToken);
}
