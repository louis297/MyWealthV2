using Hangfire;
using Hangfire.Storage;
using Microsoft.Extensions.Logging;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Infrastructure.BankFeed;

namespace MyWealthV2.Infrastructure.IdentityChecks;

/// <summary>A run in which a send failed (docs/features/due-diligence-identity-checks.md R19).</summary>
public sealed class IdentityCheckSyncFailedException(string connection, int failed)
    : Exception($"Identity check sync failed for connection {connection}: {failed} check(s) not answered.");

/// <summary>
/// One run of <c>identity-check-sync:{connection}</c> (R17 to R19): send the checks that wait. One run of a connection
/// at a time; no automatic retries, the schedule is the retry (ADR 0021 rule 15).
/// </summary>
public sealed class IdentityCheckSyncJob(SendIdentityChecks send, SqlRunLock runLock, ILogger<IdentityCheckSyncJob> logger)
{
    public static string JobId(string connection) => $"identity-check-sync:{connection}";

    [AutomaticRetry(Attempts = 0, OnAttemptsExceeded = AttemptsExceededAction.Fail)]
    public Task Run(string connection, CancellationToken cancellationToken) =>
        throw new NotImplementedException($"{send}{runLock}{logger}");
}

/// <summary>Registers one recurring job per configured connection, on queue <c>identity-checks</c> (R17).</summary>
public static class IdentityCheckSyncRecurringJob
{
    public const string Queue = "identity-checks";

    /// <summary>Every <paramref name="pollMinutes"/> minutes from the hour, UTC; 60 is once an hour.</summary>
    public static string Cron(int pollMinutes) => BankStatementRecurringJob.Cron(pollMinutes);

    /// <summary>Adds or updates the job of every configured connection and removes the job of a connection that is no
    /// longer configured.</summary>
    public static void Register(IRecurringJobManager recurring, JobStorage storage, ConfiguredIdentityCheckConnections connections)
    {
    }
}
