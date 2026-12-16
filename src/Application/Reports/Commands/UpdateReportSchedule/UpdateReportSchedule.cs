using System.Text.Json;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.Commands.UpdateReportSchedule;

[Authorize(Policy = Policies.ReportsCustomerCreate + "," + Policies.ReportsBookCreate + "," + Policies.ReportsTenantCreate + "," + Policies.DueDiligenceRegister)]
public class UpdateReportScheduleCommand : IRequest
{
    public Guid Id { get; set; }

    public Guid ReportId { get; set; }

    public JsonElement Parameters { get; set; }

    public string? Cron { get; set; }

    public bool? IsActive { get; set; }

    public string? RowVersion { get; set; }

    /// <summary>Report-batches R19: may be left out; a value that differs from the stored one is refused.</summary>
    public bool? EveryCustomer { get; set; }
}

public class UpdateReportScheduleCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IReportScheduler scheduler,
    IReportRequestsRegistry registry)
    : IRequestHandler<UpdateReportScheduleCommand>
{
    public async Task Handle(UpdateReportScheduleCommand request, CancellationToken cancellationToken)
    {
        ReportScheduleRules.EnsureShape(request.ReportId, request.Parameters, request.Cron, request.IsActive);
        if (string.IsNullOrWhiteSpace(request.RowVersion))
        {
            throw new ValidationException([
                new ValidationFailure("rowVersion", "rowVersion is required.")
            ]);
        }

        var tenantId = currentUser.TenantId ?? throw new ForbiddenAccessException();
        var schedule = await db.ReportSchedules
                           .SingleOrDefaultAsync(
                               row => row.PublicId == request.Id && row.TenantId == tenantId,
                               cancellationToken)
                       ?? throw new NotFoundException("ReportSchedule", request.Id);
        await ReportScheduleRules.EnsureRowShownAsync(db, currentUser, schedule, cancellationToken);

        // Report-batches R19: a schedule stays for one Customer or for every Customer.
        if (request.EveryCustomer is { } everyCustomer && everyCustomer != schedule.EveryCustomer)
        {
            throw new ValidationException([
                new ValidationFailure("everyCustomer", "A schedule stays for one customer or for every customer.")
            ]);
        }

        var expected = Convert.ToBase64String(schedule.RowVersion ?? []);
        if (!string.Equals(expected, request.RowVersion, StringComparison.Ordinal))
        {
            throw new ConcurrencyException();
        }

        var scheduled = await ReportScheduleRules.EnsureAvailableAsync(
            db, currentUser, registry, request.ReportId, cancellationToken);
        if (scheduled.Report.Id != schedule.ReportId)
        {
            throw new NotFoundException("Report", request.ReportId);
        }

        var snapshotJson = schedule.EveryCustomer
            ? ReportScheduleRules.EnsureEveryCustomer(scheduled, registry).BindBatchSchedule(request.Parameters)
            : await scheduled.Requests.BindScheduleAsync(request.Parameters, schedule, scheduled.Caller, cancellationToken);

        schedule.Revise(snapshotJson, request.IsActive!.Value, request.Cron!);
        await db.SaveChangesAsync(cancellationToken);
        scheduler.AddOrUpdateRecurring(schedule.PublicId, schedule.Cron);
    }
}
