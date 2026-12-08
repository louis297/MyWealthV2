namespace MyWealthV2.Domain.Reports;

/// <summary>The status of a report batch (docs/features/report-batches.md R11). It is read, never stored.</summary>
public enum ReportBatchStatus
{
    Queued = 0,
    Running = 1,
    Completed = 2,
    CompletedWithFailures = 3,
    Failed = 4
}

/// <summary>R11: the items of a batch counted by the status of the execution each names now.</summary>
public sealed record ReportBatchCounts(int Queued, int Running, int Succeeded, int Failed)
{
    public int Customers => Queued + Running + Succeeded + Failed;

    /// <summary>Counts <paramref name="executionStatuses"/>, one per item.</summary>
    public static ReportBatchCounts Of(IEnumerable<string> executionStatuses)
    {
        ArgumentNullException.ThrowIfNull(executionStatuses);
        int queued = 0, running = 0, succeeded = 0, failed = 0;
        foreach (var status in executionStatuses)
        {
            switch (status)
            {
                case "Queued": queued++; break;
                case "Running": running++; break;
                case "Succeeded": succeeded++; break;
                case "Failed": failed++; break;
                default: throw new ArgumentException($"Unknown execution status '{status}'.", nameof(executionStatuses));
            }
        }

        return new ReportBatchCounts(queued, running, succeeded, failed);
    }
}

public static class ReportBatchStatuses
{
    /// <summary>R11: the status of a batch from its start state and the counts of its items.</summary>
    public static ReportBatchStatus Of(bool started, bool startFailed, ReportBatchCounts counts)
    {
        ArgumentNullException.ThrowIfNull(counts);
        if (!started)
        {
            return startFailed ? ReportBatchStatus.Failed : ReportBatchStatus.Queued;
        }

        if (counts.Queued + counts.Running > 0)
        {
            return ReportBatchStatus.Running;
        }

        return counts.Failed > 0 ? ReportBatchStatus.CompletedWithFailures : ReportBatchStatus.Completed;
    }
}
