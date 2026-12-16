using System.Text.Json;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.Queries.GetReportSchedules;

[Authorize(Policy = Policies.ReportsCustomerRead + "," + Policies.ReportsBookRead + "," + Policies.ReportsTenantRead + "," + Policies.DueDiligenceRegister)]
public record GetReportSchedulesQuery(string? Scope, Guid? CustomerId = null, bool? EveryCustomer = null)
    : IRequest<IReadOnlyList<ReportScheduleDto>>;

public class GetReportSchedulesQueryHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IReportRequestsRegistry registry)
    : IRequestHandler<GetReportSchedulesQuery, IReadOnlyList<ReportScheduleDto>>
{
    public async Task<IReadOnlyList<ReportScheduleDto>> Handle(
        GetReportSchedulesQuery request,
        CancellationToken cancellationToken)
    {
        var role = currentUser.Role ?? throw new UnauthorizedAccessException();
        var tenantId = currentUser.TenantId ?? throw new NotFoundException("Tenant", "current");
        var scopes = ReadableScopes(currentUser.Holds, request.Scope);

        var rows = await (
            from schedule in db.ReportSchedules.AsNoTracking()
            join report in db.Reports.AsNoTracking() on schedule.ReportId equals report.Id
            where schedule.TenantId == tenantId && scopes.Contains(report.Scope)
                  && (request.EveryCustomer == null || schedule.EveryCustomer == request.EveryCustomer)
            orderby schedule.Created, schedule.Id
            select new
            {
                schedule.PublicId,
                ReportPublicId = report.PublicId,
                ReportName = report.Name,
                report.Code,
                report.Scope,
                schedule.ParametersJson,
                schedule.Cron,
                schedule.IsActive,
                schedule.RowVersion,
                schedule.EveryCustomer
            }).ToListAsync(cancellationToken);

        var customerAdvisers = await db.Users.AsNoTracking()
            .Where(row => row.TenantId == tenantId && row.Role == UserRole.Customer)
            .ToDictionaryAsync(row => row.PublicId, row => row.AdviserId, cancellationToken);

        var caller = new ReportCaller(currentUser, tenantId, role);
        var items = new List<ReportScheduleDto>();
        foreach (var row in rows)
        {
            if (!currentUser.Holds(ReportPermissions.ReadPolicy(row.Code, row.Scope)))
            {
                continue;
            }

            var parameters = JsonSerializer.Deserialize<JsonElement>(row.ParametersJson);
            // Report-batches R20: a schedule for every Customer is the firm's, listed for a TenantAdmin only.
            var visible = row.EveryCustomer
                ? currentUser.Holds(Policies.ReportsTenantRead)
                : registry.FindScheduled(row.Code) is { } requests
                    ? requests.IsScheduleVisible(parameters, caller, customerAdvisers)
                    : role != UserRole.Customer;
            if (visible)
            {
                items.Add(ToDto(row.PublicId, row.ReportPublicId, row.ReportName, parameters, row.Cron, row.IsActive, row.RowVersion,
                    row.EveryCustomer));
            }
        }

        // R18: the schedules of one Customer, inside what the caller can see.
        return request.CustomerId is { } customerId
            ? items
                .Where(item => ReportExecutionVisibility.TryReadCustomerId(item.Parameters, out var id) && id == customerId)
                .ToList()
            : items;
    }

    private static ReportScheduleDto ToDto(
        Guid id,
        Guid reportId,
        string reportName,
        JsonElement parameters,
        string cron,
        bool isActive,
        byte[] rowVersion,
        bool everyCustomer) =>
        new()
        {
            Id = id,
            ReportId = reportId,
            ReportName = reportName,
            Parameters = parameters,
            Cron = cron,
            IsActive = isActive,
            RowVersion = Convert.ToBase64String(rowVersion ?? []),
            EveryCustomer = everyCustomer
        };

    private static IReadOnlyList<string> ReadableScopes(Func<string, bool> holds, string? scope)
    {
        if (string.IsNullOrWhiteSpace(scope))
        {
            return ReportScopes.All
                .Where(item => ReportPermissions.ReadsSomeOf(item, holds))
                .ToList();
        }

        if (!ReportScopes.IsKnown(scope))
        {
            throw new ValidationException([
                new ValidationFailure(nameof(GetReportSchedulesQuery.Scope), ReportScopes.InvalidMessage)
            ]);
        }

        if (!ReportPermissions.ReadsSomeOf(scope, holds))
        {
            throw new ForbiddenAccessException();
        }

        return [scope];
    }

}
