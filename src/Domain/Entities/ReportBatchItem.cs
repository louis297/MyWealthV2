namespace MyWealthV2.Domain.Entities;

/// <summary>
/// One Customer of a report batch (docs/features/report-batches.md R3, R8): the execution made for that Customer. A
/// retry names the new execution (R13).
/// </summary>
public class ReportBatchItem
{
    private ReportBatchItem()
    {
    }

    public long Id { get; private set; }

    public int TenantId { get; private set; }

    public int BatchId { get; private set; }

    public int CustomerId { get; private set; }

    public int ExecutionId { get; private set; }

    /// <summary>The execution the item names now; set on create and on a retry, so that a new execution gets its id
    /// when it is saved with the item.</summary>
    public ReportExecution? Execution { get; private set; }

    public static ReportBatchItem Create(int tenantId, int batchId, int customerId, ReportExecution execution)
    {
        var item = new ReportBatchItem { TenantId = tenantId, BatchId = batchId, CustomerId = customerId };
        item.Replace(execution);
        return item;
    }

    /// <summary>R13: the item names the new execution of a retry. The execution it named before is not changed.</summary>
    public void Replace(ReportExecution execution)
    {
        ArgumentNullException.ThrowIfNull(execution);
        if (execution.TenantId != TenantId)
        {
            throw new ArgumentException("The execution of an item is of the Tenant of its batch.", nameof(execution));
        }

        Execution = execution;

        // A new execution gets its id when it is saved with the item.
        if (execution.Id != 0)
        {
            ExecutionId = execution.Id;
        }
    }
}
