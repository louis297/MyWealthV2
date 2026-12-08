using System.Text;
using System.Text.Json;
using Cronos;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports;

public static class ReportScheduleRules
{
    public const int MaxParametersBytes = 8 * 1024;

    public const int MaxCronLength = 100;

    public static void EnsureShape(Guid reportId, JsonElement parameters, string? cron, bool? isActive)
    {
        if (reportId == Guid.Empty)
        {
            throw new ValidationException([
                new ValidationFailure("reportId", "reportId is required.")
            ]);
        }

        if (parameters.ValueKind != JsonValueKind.Object)
        {
            throw new ValidationException([
                new ValidationFailure("parameters", "parameters must be an object.")
            ]);
        }

        if (Encoding.UTF8.GetByteCount(parameters.GetRawText()) > MaxParametersBytes)
        {
            throw new ValidationException([
                new ValidationFailure("parameters", "parameters must be 8 KB or smaller.")
            ]);
        }

        if (string.IsNullOrWhiteSpace(cron))
        {
            throw new ValidationException([
                new ValidationFailure("cron", "cron is required.")
            ]);
        }

        if (cron.Length > MaxCronLength)
        {
            throw new ValidationException([
                new ValidationFailure("cron", "cron must be 100 characters or fewer.")
            ]);
        }

        if (!IsStandardCron(cron))
        {
            throw new ValidationException([
                new ValidationFailure("cron", "cron must be a 5-field expression.")
            ]);
        }

        if (isActive is null)
        {
            throw new ValidationException([
                new ValidationFailure("isActive", "isActive is required.")
            ]);
        }
    }

    /// <summary>
    /// The catalog report a schedule may name: granted, active, allowing <c>scheduled</c>, inside the caller's create
    /// policy, and with a schedule side. Returns it with that side and the checked caller.
    /// </summary>
    public static async Task<ScheduledReport> EnsureAvailableAsync(
        IApplicationDbContext db,
        ICurrentUser currentUser,
        IReportRequestsRegistry registry,
        Guid reportId,
        CancellationToken cancellationToken)
    {
        var role = currentUser.Role ?? throw new UnauthorizedAccessException();
        if (role == UserRole.Customer)
        {
            throw new ForbiddenAccessException();
        }

        var tenantId = currentUser.TenantId ?? throw new ForbiddenAccessException();
        var report = await db.Reports.AsNoTracking()
                         .SingleOrDefaultAsync(row => row.PublicId == reportId, cancellationToken)
                     ?? throw new NotFoundException("Report", reportId);

        var granted = await db.TenantReports.AsNoTracking()
            .AnyAsync(row => row.TenantId == tenantId && row.ReportId == report.Id, cancellationToken);
        var allowsScheduled = TenantReportGrantDto.ParseTriggers(report.AllowedTriggers)
            .Contains("scheduled", StringComparer.Ordinal);
        if (!report.IsActive || !granted || !allowsScheduled)
        {
            throw new NotFoundException("Report", report.PublicId);
        }

        var createPolicy = ReportScopes.CreatePolicy(report.Scope);
        if (!RolePermissions.Has(role, createPolicy))
        {
            throw new ForbiddenAccessException();
        }

        var requests = registry.FindScheduled(report.Code) ?? throw new NotFoundException("Report", report.PublicId);
        return new ScheduledReport(report, requests, new ReportCaller(currentUser, tenantId, role));
    }

    /// <summary>
    /// Report-batches R18, R19: a schedule for every Customer takes <c>reports.tenant.create</c> as well as the policy of
    /// the report's scope, so an Adviser gets 403; its report must have a batch side, or 404.
    /// </summary>
    public static IBatchReportRequests EnsureEveryCustomer(ScheduledReport scheduled, IReportRequestsRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(scheduled);
        ArgumentNullException.ThrowIfNull(registry);
        if (!RolePermissions.Has(scheduled.Caller.Role, Policies.ReportsTenantCreate))
        {
            throw new ForbiddenAccessException();
        }

        return registry.FindBatch(scheduled.Report.Code) ?? throw new NotFoundException("Report", scheduled.Report.PublicId);
    }

    public static bool IsStandardCron(string cron)
    {
        try
        {
            _ = CronExpression.Parse(cron, CronFormat.Standard);
            return true;
        }
        catch (CronFormatException)
        {
            return false;
        }
    }
}

public sealed record ScheduledReport(Report Report, IScheduledReportRequests Requests, ReportCaller Caller);
