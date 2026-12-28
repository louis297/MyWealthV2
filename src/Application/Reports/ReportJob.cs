using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Reports;
using MyWealthV2.Domain.Valuations;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports;

public sealed class ReportJob(
    IApplicationDbContext db,
    IReportGeneratorRegistry generators,
    IReportRequestsRegistry registry,
    IReportFileStore files,
    IReportScheduler scheduler,
    ITenantIdAccessor tenantIds,
    TimeProvider time)
{
    public async Task Execute(Guid executionId)
    {
        var execution = await db.ReportExecutions
            .SingleOrDefaultAsync(row => row.PublicId == executionId);
        if (execution is null || execution.Status is "Succeeded" or "Failed")
        {
            return;
        }

        tenantIds.Engage(execution.TenantId);

        execution.MarkRunning();
        await db.SaveChangesAsync(CancellationToken.None);

        var report = await db.Reports.AsNoTracking()
            .SingleAsync(row => row.Id == execution.ReportId);
        var generator = generators.Find(report.Code);
        if (generator is null)
        {
            execution.Fail("Report generator is not available.", ReportFailureKinds.Faulted);
            await db.SaveChangesAsync(CancellationToken.None);
            return;
        }

        string? writtenKey = null;
        try
        {
            var pdf = await generator.GenerateAsync(execution, CancellationToken.None);
            var tenantPublicId = await db.Tenants.AsNoTracking()
                .Where(row => row.Id == execution.TenantId)
                .Select(row => row.PublicId)
                .SingleAsync();
            writtenKey = $"{tenantPublicId:D}/{execution.PublicId:D}.pdf";
            await files.SaveAsync(writtenKey, pdf, CancellationToken.None);
            execution.Succeed(writtenKey);
            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception exception)
        {
            if (writtenKey is not null)
            {
                try
                {
                    await files.DeleteIfExistsAsync(writtenKey, CancellationToken.None);
                }
                catch (Exception)
                {
                    // Recording the generation failure still has to succeed.
                }
            }

            execution.Fail(FailureMessage(exception), FailureKind(exception));
            await db.SaveChangesAsync(CancellationToken.None);
        }
    }

    /// <summary>
    /// Report-schedule-period R24: a refusal, a validation failure of a binder or of a read, is stored as its messages
    /// joined by a space; any other failure as the message of its exception.
    /// </summary>
    private static string FailureMessage(Exception exception) =>
        exception is ValidationException validation && validation.Errors.Count > 0
            ? string.Join(" ", validation.Errors.Values.SelectMany(messages => messages))
            : exception.Message;

    /// <summary>Report-batches R15: a refusal is <c>Refused</c>, so its message can be shown; anything else is
    /// <c>Faulted</c>.</summary>
    private static string FailureKind(Exception exception) =>
        exception is ValidationException ? ReportFailureKinds.Refused : ReportFailureKinds.Faulted;

    public async Task RunScheduled(Guid scheduleId)
    {
        var schedule = await db.ReportSchedules
            .SingleOrDefaultAsync(row => row.PublicId == scheduleId);
        if (schedule is null)
        {
            return;
        }

        tenantIds.Engage(schedule.TenantId);

        if (!schedule.IsActive)
        {
            return;
        }

        var report = await db.Reports.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == schedule.ReportId);
        var requests = report is null ? null : registry.FindScheduled(report.Code);
        if (report is null
            || requests is null
            || !report.IsActive
            || !TenantReportGrantDto.ParseTriggers(report.AllowedTriggers)
                .Contains("scheduled", StringComparer.Ordinal))
        {
            return;
        }

        var granted = await db.TenantReports.AsNoTracking()
            .AnyAsync(row => row.TenantId == schedule.TenantId && row.ReportId == report.Id);
        if (!granted)
        {
            return;
        }

        // Report-batches R21: a schedule for every Customer makes a batch of the days of its period, and its job.
        if (schedule.EveryCustomer)
        {
            await QueueBatchAsync(schedule, report);
            return;
        }

        ScheduledRun? run;
        try
        {
            var parameters = JsonSerializer.Deserialize<JsonElement>(schedule.ParametersJson);
            run = await requests.PrepareScheduledRunAsync(parameters, schedule.TenantId, CancellationToken.None);
        }
        catch (ValidationException)
        {
            return;
        }
        catch (JsonException)
        {
            return;
        }

        if (run is null)
        {
            return;
        }

        var execution = ReportExecution.Queue(
            schedule.TenantId,
            report.Id,
            ReportTriggerKinds.Scheduled,
            run.SnapshotJson,
            triggeredByUserId: null,
            run.AsOf,
            schedule.Id);
        execution.CreatedBy = "system";
        db.ReportExecutions.Add(execution);
        await db.SaveChangesAsync(CancellationToken.None);
        scheduler.Enqueue(execution.PublicId);
    }

    /// <summary>
    /// Report-batches R21: the batch of a run of a schedule for every Customer, with the days of the schedule period
    /// before the run day. No check of the valuation runs and none against a Customer: an execution that cannot be made
    /// fails with its reason, and a person retries the batch.
    /// </summary>
    private async Task QueueBatchAsync(ReportSchedule schedule, Report report)
    {
        var requests = registry.FindPeriodBatch(report.Code);
        if (requests is null)
        {
            return;
        }

        string snapshotJson;
        try
        {
            var parameters = JsonSerializer.Deserialize<JsonElement>(schedule.ParametersJson);
            snapshotJson = requests.BatchRunSnapshot(parameters, LedgerDay.Of(time.GetUtcNow()));
        }
        catch (ValidationException)
        {
            return;
        }
        catch (JsonException)
        {
            return;
        }

        var batch = ReportBatch.Queue(schedule.TenantId, report.Id, ReportTriggerKinds.Scheduled, snapshotJson, triggeredByUserId: null, schedule.Id);
        batch.CreatedBy = "system";
        db.ReportBatches.Add(batch);
        await db.SaveChangesAsync(CancellationToken.None);
        scheduler.EnqueueBatch(batch.PublicId);
    }
}
