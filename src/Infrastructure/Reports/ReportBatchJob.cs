using MyWealthV2.Application.Reports;

namespace MyWealthV2.Infrastructure.Reports;

/// <summary>
/// The job of one report batch on the queue <c>reports</c> (docs/features/report-batches.md R10): it holds the lock of
/// its batch while <see cref="ReportBatchRunner"/> runs, so that a second job for the same batch ends at once.
/// </summary>
public sealed class ReportBatchJob(ReportBatchRunner runner)
{
    public static string LockName(Guid batchId) => $"report-batch:{batchId:D}";

    public Task Run(Guid batchId, CancellationToken cancellationToken)
    {
        _ = runner;
        throw new NotImplementedException();
    }
}
