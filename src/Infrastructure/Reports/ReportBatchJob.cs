using Hangfire;
using Microsoft.Extensions.Logging;
using MyWealthV2.Application.Reports;
using MyWealthV2.Infrastructure.BankFeed;

namespace MyWealthV2.Infrastructure.Reports;

/// <summary>
/// The job of one report batch on the queue <c>reports</c> (docs/features/report-batches.md R10): it holds the lock of
/// its batch while <see cref="ReportBatchRunner"/> runs, so that a second job for the same batch ends at once. No
/// automatic retry: a retry is asked for by a person (R13).
/// </summary>
public sealed class ReportBatchJob(ReportBatchRunner runner, SqlRunLock runLock, ILogger<ReportBatchJob> logger)
{
    public static string LockName(Guid batchId) => $"report-batch:{batchId:D}";

    [AutomaticRetry(Attempts = 0, OnAttemptsExceeded = AttemptsExceededAction.Fail)]
    public async Task Run(Guid batchId, CancellationToken cancellationToken)
    {
        await using var held = await runLock.TryAcquireAsync(LockName(batchId), cancellationToken);
        if (held is null)
        {
            logger.LogInformation("Another job of report batch {BatchId} is still going; this job does nothing.", batchId);
            return;
        }

        await runner.RunAsync(batchId);
    }
}
