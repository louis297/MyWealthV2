using System.Text.Json;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Reports.Commands.CreateReportSchedule;

[Authorize(Policy = Policies.ReportsCustomerCreate + "," + Policies.ReportsBookCreate + "," + Policies.ReportsTenantCreate + "," + Policies.DueDiligenceRegister)]
public class CreateReportScheduleCommand : IRequest<Guid>
{
    public Guid ReportId { get; set; }

    public JsonElement Parameters { get; set; }

    public string? Cron { get; set; }

    public bool? IsActive { get; set; }

    /// <summary>Report-batches R18: true for a schedule for every Customer; omitted or false for one Customer.</summary>
    public bool? EveryCustomer { get; set; }
}

public class CreateReportScheduleCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IReportScheduler scheduler,
    IReportRequestsRegistry registry)
    : IRequestHandler<CreateReportScheduleCommand, Guid>
{
    public async Task<Guid> Handle(CreateReportScheduleCommand request, CancellationToken cancellationToken)
    {
        ReportScheduleRules.EnsureShape(request.ReportId, request.Parameters, request.Cron, request.IsActive);
        var tenantId = currentUser.TenantId ?? throw new ForbiddenAccessException();
        var scheduled = await ReportScheduleRules.EnsureAvailableAsync(
            db, currentUser, registry, request.ReportId, cancellationToken);
        var everyCustomer = request.EveryCustomer == true;

        // Report-batches R18: a schedule for every Customer binds { period } on the batch side of the report.
        var snapshotJson = everyCustomer
            ? ReportScheduleRules.EnsureEveryCustomer(scheduled, registry).BindBatchSchedule(request.Parameters)
            : await scheduled.Requests.BindScheduleAsync(request.Parameters, existing: null, scheduled.Caller, cancellationToken);

        var schedule = ReportSchedule.Create(
            tenantId,
            scheduled.Report.Id,
            snapshotJson,
            request.IsActive ?? false,
            request.Cron ?? string.Empty,
            everyCustomer);
        db.ReportSchedules.Add(schedule);
        await db.SaveChangesAsync(cancellationToken);
        scheduler.AddOrUpdateRecurring(schedule.PublicId, schedule.Cron);
        return schedule.PublicId;
    }
}
