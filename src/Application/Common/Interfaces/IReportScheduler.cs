namespace MyWealthV2.Application.Common.Interfaces;

public interface IReportScheduler
{
    void Enqueue(Guid executionId);

    /// <summary>Report-batches R10: queues the job of a batch, which makes its reports one after another.</summary>
    void EnqueueBatch(Guid batchId);

    void AddOrUpdateRecurring(Guid scheduleId, string cron);

    void RemoveRecurring(Guid scheduleId);
}
