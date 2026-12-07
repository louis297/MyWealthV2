using System.Data;
using Microsoft.Data.SqlClient;

namespace MyWealthV2.Schema;

/// <summary>
/// Reads and writes the <c>SchemaVersions</c> table of the database the connection string names.
/// Each call opens its own connection.
/// </summary>
public sealed class SqlSchemaVersionStore(string connectionString) : ISchemaVersionStore
{
    private const string ApplyLockName = "MyWealthV2.SchemaApplicator";

    /// <summary>How long a host waits for another host to finish applying the scripts.</summary>
    private static readonly TimeSpan ApplyLockTimeout = TimeSpan.FromMinutes(10);

    /// <summary>
    /// A SQL Server application lock (<c>sp_getapplock</c>, exclusive, session owner) held on its own connection.
    /// A second host waits for it, then finds nothing pending. Closing the session releases it too.
    /// </summary>
    public async Task<IAsyncDisposable> AcquireApplyLockAsync(CancellationToken cancellationToken)
    {
        var connection = new SqlConnection(connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = "sp_getapplock";
            command.CommandType = CommandType.StoredProcedure;
            // The lock timeout below decides how long to wait, not the command timeout.
            command.CommandTimeout = 0;
            command.Parameters.AddWithValue("@Resource", ApplyLockName);
            command.Parameters.AddWithValue("@LockMode", "Exclusive");
            command.Parameters.AddWithValue("@LockOwner", "Session");
            command.Parameters.AddWithValue("@LockTimeout", (int)ApplyLockTimeout.TotalMilliseconds);
            var result = command.Parameters.Add("@Result", SqlDbType.Int);
            result.Direction = ParameterDirection.ReturnValue;
            await command.ExecuteNonQueryAsync(cancellationToken);
            if ((int)result.Value < 0)
            {
                throw new InvalidOperationException(
                    $"Could not take the schema apply lock within {ApplyLockTimeout} (sp_getapplock returned {result.Value}).");
            }

            return new HeldApplyLock(connection);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    private sealed class HeldApplyLock(SqlConnection connection) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            try
            {
                await using var command = connection.CreateCommand();
                command.CommandText = "sp_releaseapplock";
                command.CommandType = CommandType.StoredProcedure;
                command.Parameters.AddWithValue("@Resource", ApplyLockName);
                command.Parameters.AddWithValue("@LockOwner", "Session");
                await command.ExecuteNonQueryAsync();
            }
            finally
            {
                await connection.DisposeAsync();
            }
        }
    }

    public async Task<IReadOnlySet<string>> GetAppliedNamesAsync(CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            IF OBJECT_ID(N'dbo.SchemaVersions', N'U') IS NULL
                SELECT CAST(NULL AS nvarchar(200)) AS ScriptName WHERE 1 = 0;
            ELSE
                SELECT [ScriptName] FROM [SchemaVersions];
            """;

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            names.Add(reader.GetString(0));
        }

        return names;
    }

    public async Task MarkAppliedAsync(string scriptName, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO [SchemaVersions] ([ScriptName], [AppliedAt])
            VALUES (@name, SYSUTCDATETIME());
            """;
        command.Parameters.AddWithValue("@name", scriptName);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
