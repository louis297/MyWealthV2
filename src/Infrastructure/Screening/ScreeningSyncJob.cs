using Hangfire;
using Hangfire.Storage;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Infrastructure.BankFeed;

namespace MyWealthV2.Infrastructure.Screening;

/// <summary>A run in which a send failed (docs/features/due-diligence-screening.md R19).</summary>
public sealed class ScreeningSyncFailedException(string connection, int failed)
    : Exception($"Screening sync failed for connection {connection}: {failed} screening(s) not answered.");

/// <summary>
/// One run of <c>screening-sync:{connection}</c> (R17 to R19): send the screenings that wait. One run of a connection
/// at a time; no automatic retries, the schedule is the retry (ADR 0021 rule 15).
/// </summary>
public sealed class ScreeningSyncJob(SendScreenings send, SqlRunLock runLock)
{
    public (SendScreenings Send, SqlRunLock Lock) Parts { get; } = (send, runLock);

    public static string JobId(string connection) => $"screening-sync:{connection}";

    [AutomaticRetry(Attempts = 0, OnAttemptsExceeded = AttemptsExceededAction.Fail)]
    public Task Run(string connection, CancellationToken cancellationToken) => throw new NotImplementedException();
}

/// <summary>Registers one recurring job per configured connection, on queue <c>screening</c> (R17).</summary>
public static class ScreeningSyncRecurringJob
{
    public const string Queue = "screening";

    public static string Cron(int pollMinutes) => BankStatementRecurringJob.Cron(pollMinutes);

    public static void Register(IRecurringJobManager recurring, JobStorage storage, ConfiguredScreeningConnections connections)
    {
    }
}
