using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.Reports.Commands.DisableReportSchedule;

[Authorize(Policy = Policies.ReportsCustomerCreate + "," + Policies.ReportsBookCreate + "," + Policies.ReportsTenantCreate + "," + Policies.DueDiligenceRegister)]
public record DisableReportScheduleCommand(Guid Id) : IRequest;

public class DisableReportScheduleCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IReportScheduler scheduler,
    IReportRequestsRegistry registry)
    : IRequestHandler<DisableReportScheduleCommand>
{
    public async Task Handle(DisableReportScheduleCommand request, CancellationToken cancellationToken)
    {
        var tenantId = currentUser.TenantId ?? throw new ForbiddenAccessException();
        var schedule = await db.ReportSchedules
                           .SingleOrDefaultAsync(
                               row => row.PublicId == request.Id && row.TenantId == tenantId,
                               cancellationToken)
                       ?? throw new NotFoundException("ReportSchedule", request.Id);
        await ReportScheduleRules.EnsureRowShownAsync(db, currentUser, schedule, cancellationToken);
        var reportId = await db.Reports.AsNoTracking()
            .Where(row => row.Id == schedule.ReportId)
            .Select(row => row.PublicId)
            .SingleAsync(cancellationToken);

        var scheduled = await ReportScheduleRules.EnsureAvailableAsync(
            db, currentUser, registry, reportId, cancellationToken);
        if (schedule.EveryCustomer)
        {
            // Report-batches R19: a schedule for every Customer names no Customer to check the scope of.
            ReportScheduleRules.EnsureEveryCustomer(scheduled, registry);
        }
        else
        {
            await scheduled.Requests.EnsureScheduleInScopeAsync(schedule, scheduled.Caller, cancellationToken);
        }

        schedule.Disable();
        await db.SaveChangesAsync(cancellationToken);
        scheduler.RemoveRecurring(schedule.PublicId);
    }
}
