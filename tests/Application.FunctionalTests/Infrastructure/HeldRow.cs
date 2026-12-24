using Microsoft.Data.SqlClient;

namespace MyWealthV2.Application.FunctionalTests.Infrastructure;

/// <summary>
/// The lock on one row, held on a connection of its own, for a test of what a request checks after it waited for that lock. The
/// test starts the request, waits until it stands at the lock, writes what another caller would have written, and commits.
/// </summary>
internal sealed class HeldRow : IAsyncDisposable
{
    private static readonly TimeSpan Longest = TimeSpan.FromSeconds(20);

    private readonly SqlConnection _connection;
    private readonly SqlTransaction _transaction;

    private HeldRow(SqlConnection connection, SqlTransaction transaction) => (_connection, _transaction) = (connection, transaction);

    /// <summary>Locks the row of <paramref name="table"/> as the platform locks an Account.</summary>
    public static async Task<HeldRow> OfAsync(string table, Guid publicId)
    {
        var connection = new SqlConnection(FunctionalTestSetup.ConnectionString);
        await connection.OpenAsync();
        var row = new HeldRow(connection, (SqlTransaction)await connection.BeginTransactionAsync());
        var id = await row.ScalarAsync($"SELECT [Id] FROM [{table}] WHERE [PublicId] = @id", publicId);
        (await row.ScalarAsync($"SELECT 1 FROM [{table}] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = @id", id)).ShouldBe(1);
        return row;
    }

    /// <summary>Returns when a request waits for the row, or when <paramref name="request"/> ended and never waited.</summary>
    public async Task WaitedForAsync(Task request)
    {
        var from = DateTimeOffset.UtcNow;
        while (!request.IsCompleted
               && (int)(await ScalarAsync("SELECT COUNT(*) FROM sys.dm_exec_requests WHERE blocking_session_id = @@SPID"))! == 0)
        {
            (DateTimeOffset.UtcNow - from).ShouldBeLessThan(Longest, "The request neither ended nor waited for the row.");
            await Task.Delay(50);
        }
    }

    /// <summary>Writes one row in the transaction that holds the lock.</summary>
    public async Task WriteAsync(string sql, object id)
    {
        await using var command = Command(sql, id);
        (await command.ExecuteNonQueryAsync()).ShouldBe(1);
    }

    /// <summary>Commits what was written and lets the row go.</summary>
    public Task CommitAsync() => _transaction.CommitAsync();

    public async ValueTask DisposeAsync()
    {
        await _transaction.DisposeAsync();
        await _connection.DisposeAsync();
    }

    private async Task<object?> ScalarAsync(string sql, object? id = null)
    {
        await using var command = Command(sql, id);
        return await command.ExecuteScalarAsync();
    }

    private SqlCommand Command(string sql, object? id)
    {
        var command = _connection.CreateCommand();
        command.Transaction = _transaction;
        command.CommandText = sql;
        if (id is not null)
        {
            command.Parameters.AddWithValue("@id", id);
        }

        return command;
    }
}
