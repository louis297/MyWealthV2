namespace MyWealthV2.Schema;

public interface ISchemaVersionStore
{
    /// <summary>
    /// Waits for the database's apply lock and holds it until the result is disposed, so only one applicator
    /// reads and applies the pending scripts at a time.
    /// </summary>
    Task<IAsyncDisposable> AcquireApplyLockAsync(CancellationToken cancellationToken);

    Task<IReadOnlySet<string>> GetAppliedNamesAsync(CancellationToken cancellationToken);

    Task MarkAppliedAsync(string scriptName, CancellationToken cancellationToken);
}
