using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>
/// Two hosts (webapi and worker) run the applicator at start-up against the same database (ADR 0008 amendment
/// 2026-11-19). On an empty database both must succeed, and each script must run once.
/// </summary>
public class SchemaApplicatorLockTests
{
    private static readonly SchemaScript[] Scripts =
    [
        new("0001_schema_versions.sql", """
            CREATE TABLE [SchemaVersions] (
                [Id] int NOT NULL IDENTITY,
                [ScriptName] nvarchar(200) NOT NULL,
                [AppliedAt] datetimeoffset NOT NULL,
                CONSTRAINT [PK_SchemaVersions] PRIMARY KEY ([Id]),
                CONSTRAINT [UQ_SchemaVersions_ScriptName] UNIQUE ([ScriptName])
            );
            """),
        new("0002_probe.sql", "CREATE TABLE [Probe] ([Id] int NOT NULL);"),
    ];

    [Test]
    public async Task TwoApplicatorsStartingTogetherOnAnEmptyDatabaseBothSucceed()
    {
        await using var database = await ScratchSchemaDatabase.CreateAsync("SchemaApplicatorLock");
        // Each applicator waits after reading SchemaVersions until the other has read it too (or a short
        // timeout passes), so without a lock both see every script as pending.
        var bothRead = new Rendezvous(parties: 2, timeout: TimeSpan.FromSeconds(3));

        SchemaApplicator Applicator() => new(
            new FixedScripts(Scripts),
            new RendezvousVersionStore(new SqlSchemaVersionStore(database.ConnectionString), bothRead),
            new SqlBatchExecutor(database.ConnectionString));

        var first = Applicator();
        var second = Applicator();

        await Should.NotThrowAsync(() => Task.WhenAll(
            Task.Run(() => first.ApplyAsync(CancellationToken.None)),
            Task.Run(() => second.ApplyAsync(CancellationToken.None))));

        var applied = await database.ReadAsync("SELECT [ScriptName] FROM [SchemaVersions] ORDER BY [ScriptName]");
        applied.Select(row => (string)row[0]).ShouldBe(["0001_schema_versions.sql", "0002_probe.sql"]);
    }

    private sealed class FixedScripts(IReadOnlyList<SchemaScript> scripts) : ISchemaScriptSource
    {
        public IReadOnlyList<SchemaScript> GetScripts() => scripts;
    }

    private sealed class RendezvousVersionStore(ISchemaVersionStore inner, Rendezvous rendezvous) : ISchemaVersionStore
    {
        public Task<IAsyncDisposable> AcquireApplyLockAsync(CancellationToken cancellationToken) =>
            inner.AcquireApplyLockAsync(cancellationToken);

        public async Task<IReadOnlySet<string>> GetAppliedNamesAsync(CancellationToken cancellationToken)
        {
            var names = await inner.GetAppliedNamesAsync(cancellationToken);
            await rendezvous.ArriveAndWaitAsync();
            return names;
        }

        public Task MarkAppliedAsync(string scriptName, CancellationToken cancellationToken) =>
            inner.MarkAppliedAsync(scriptName, cancellationToken);
    }

    private sealed class Rendezvous(int parties, TimeSpan timeout)
    {
        private readonly TaskCompletionSource _all = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _arrived;

        public async Task ArriveAndWaitAsync()
        {
            if (Interlocked.Increment(ref _arrived) >= parties)
            {
                _all.TrySetResult();
            }

            await Task.WhenAny(_all.Task, Task.Delay(timeout));
        }
    }
}
