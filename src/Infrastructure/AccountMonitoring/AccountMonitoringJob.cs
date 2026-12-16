using Hangfire;
using Microsoft.Extensions.Logging;
using MyWealthV2.Application.AccountMonitoring;
using MyWealthV2.Infrastructure.BankFeed;

namespace MyWealthV2.Infrastructure.AccountMonitoring;

/// <summary>A run of the monitoring check in which a Customer or a Tenant failed (docs/features/account-monitoring.md R18).</summary>
public sealed class AccountMonitoringFailedException(int failed)
    : Exception($"The account monitoring failed for {failed} customer(s) or tenant(s).");

/// <summary>The job <c>account-monitoring</c> (R18): runs the monitoring check of each Tenant that is not disabled. A run
/// that starts while another is still going ends at once; a run in which anything failed is reported to Hangfire as
/// failed after every Tenant was tried. No automatic retries: the next run reads the same facts again.</summary>
public sealed class AccountMonitoringJob(RunMonitoringChecks run, SqlRunLock runLock, ILogger<AccountMonitoringJob> logger)
{
    public const string JobId = "account-monitoring";

    [AutomaticRetry(Attempts = 0, OnAttemptsExceeded = AttemptsExceededAction.Fail)]
    public async Task Run(CancellationToken cancellationToken)
    {
        await using var held = await runLock.TryAcquireAsync(JobId, cancellationToken);
        if (held is null)
        {
            logger.LogInformation("Another run of {JobId} is still going; this run does nothing.", JobId);
            return;
        }

        var outcome = await run.RunAsync(cancellationToken);
        if (outcome.Failed > 0)
        {
            throw new AccountMonitoringFailedException(outcome.Failed);
        }
    }
}

/// <summary>Registers <c>account-monitoring</c>, every 15 minutes, UTC, on queue <c>due-diligence</c> (R18).</summary>
public static class AccountMonitoringRecurringJob
{
    public const string Queue = MyWealthV2.Infrastructure.DueDiligence.DueDiligenceReviewRecurringJob.Queue;

    public const string Cron = "*/15 * * * *";

    public static void Register(IRecurringJobManager recurring) =>
        recurring.AddOrUpdate<AccountMonitoringJob>(
            AccountMonitoringJob.JobId,
            Queue,
            job => job.Run(CancellationToken.None),
            Cron,
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });
}
