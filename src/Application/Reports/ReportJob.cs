using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Application.Reports.AdviserBalances;
using MyWealthV2.Application.Reports.BankReconciliation;
using MyWealthV2.Application.Reports.CustomerTransactions;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports;

public sealed class ReportJob(
    IApplicationDbContext db,
    IReportGeneratorRegistry generators,
    IReportFileStore files,
    IReportScheduler scheduler,
    TimeProvider time,
    ITenantIdAccessor tenantIds)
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
            execution.Fail("Report generator is not available.");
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

            execution.Fail(exception.Message);
            await db.SaveChangesAsync(CancellationToken.None);
        }
    }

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
        if (report is null
            || !report.IsActive
            || report.Code is not (CustomerTransactionsBinder.Code or AdviserBalancesBinder.Code or BankReconciliationBinder.Code)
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

        DateTimeOffset? asOf = null;
        try
        {
            var parameters = JsonSerializer.Deserialize<JsonElement>(schedule.ParametersJson);
            if (report.Code == CustomerTransactionsBinder.Code)
            {
                var customerId = CustomerTransactionsBinder.Bind(parameters).CustomerId;
                var customerExists = await db.Users.AsNoTracking().AnyAsync(row =>
                    row.PublicId == customerId
                    && row.TenantId == schedule.TenantId
                    && row.Role == UserRole.Customer);
                if (!customerExists)
                {
                    return;
                }
            }
            else if (report.Code == BankReconciliationBinder.Code)
            {
                var clientMoneyAccountId = BankReconciliationBinder.Bind(parameters).ClientMoneyAccountId;
                var accountExists = await db.ClientMoneyAccounts.AsNoTracking().AnyAsync(row =>
                    row.PublicId == clientMoneyAccountId && row.TenantId == schedule.TenantId);
                if (!accountExists)
                {
                    return;
                }
            }
            else
            {
                var adviserId = AdviserBalancesBinder.Bind(parameters, UserRole.TenantAdmin, callerPublicId: null, AdviserBalancesBindMode.Snapshot)
                    .AdviserId;
                var adviserExists = await db.Users.AsNoTracking().AnyAsync(row =>
                    row.PublicId == adviserId
                    && row.TenantId == schedule.TenantId
                    && row.Role == UserRole.Adviser);
                if (!adviserExists)
                {
                    return;
                }

                asOf = time.GetUtcNow();
            }
        }
        catch (ValidationException)
        {
            return;
        }
        catch (JsonException)
        {
            return;
        }

        var execution = ReportExecution.Queue(
            schedule.TenantId,
            report.Id,
            "Scheduled",
            schedule.ParametersJson,
            triggeredByUserId: null,
            asOf,
            schedule.Id);
        execution.CreatedBy = "system";
        db.ReportExecutions.Add(execution);
        await db.SaveChangesAsync(CancellationToken.None);
        scheduler.Enqueue(execution.PublicId);
    }
}
