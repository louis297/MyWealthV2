using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AccountMonitoring;


/// <summary>Account-monitoring R34: <c>GET /monitoring-alerts</c>, the alerts of the caller's Tenant, the one raised
/// first at the top. <see cref="Status"/> and <see cref="Rule"/> are comma-separated names, or null for all;
/// <see cref="CustomerId"/> keeps the alerts of one Customer.</summary>
[Authorize(Policy = Policies.MonitoringAlertsManage)]
public sealed record GetMonitoringAlertsQuery(
    string? Status = null, string? Rule = null, Guid? CustomerId = null, int Page = 1, int PageSize = 20)
    : IRequest<PagedList<MonitoringAlertDto>>;

public class GetMonitoringAlertsQueryValidator : AbstractValidator<GetMonitoringAlertsQuery>
{
    public const string StatusMessage = "Status must name one or more of Open and Closed, comma-separated.";

    public const string RuleMessage =
        "Rule must name one or more of PayerName, ExpectedDeposits, InAndOut, NewPayee, OwnerChange and RaisedByPerson, comma-separated.";

    public GetMonitoringAlertsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.Status)
            .Must(status => ScreeningHitFilters.Names<MonitoringAlertStatus>(status) is not null)
            .WithMessage(StatusMessage);
        RuleFor(query => query.Rule)
            .Must(rule => ScreeningHitFilters.Names<MonitoringRule>(rule) is not null)
            .WithMessage(RuleMessage);
    }
}

public class GetMonitoringAlertsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetMonitoringAlertsQuery, PagedList<MonitoringAlertDto>>
{
    public async Task<PagedList<MonitoringAlertDto>> Handle(GetMonitoringAlertsQuery request, CancellationToken cancellationToken)
    {
        var statuses = ScreeningHitFilters.Names<MonitoringAlertStatus>(request.Status)
                       ?? throw new ValidationException([new ValidationFailure("Status", GetMonitoringAlertsQueryValidator.StatusMessage)]);
        var rules = ScreeningHitFilters.Names<MonitoringRule>(request.Rule)
                    ?? throw new ValidationException([new ValidationFailure("Rule", GetMonitoringAlertsQueryValidator.RuleMessage)]);

        // R9: by Tenant; an id that is no Customer of the Tenant gives an empty list.
        var query = MonitoringAlertReads.OfTenant(db, currentUser)
            .Where(alert => statuses.Contains(alert.Status) && rules.Contains(alert.Rule));
        if (request.CustomerId is { } customerId)
        {
            query = query.Where(alert => db.Users.Any(user =>
                user.Id == alert.CustomerId && user.PublicId == customerId && user.Role == UserRole.Customer));
        }

        var total = await query.CountAsync(cancellationToken);
        var alerts = await query
            .OrderBy(alert => alert.RaisedAt).ThenBy(alert => alert.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);
        var items = await MonitoringAlertReads.ItemsAsync(db, currentUser, alerts, cancellationToken);
        return new PagedList<MonitoringAlertDto>
        {
            Items = items,
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = total
        };
    }
}

/// <summary>Account-monitoring R34: <c>GET /monitoring-alerts/{id}</c>.</summary>
[Authorize(Policy = Policies.MonitoringAlertsManage)]
public sealed record GetMonitoringAlertByIdQuery(Guid Id) : IRequest<MonitoringAlertDto>;

public class GetMonitoringAlertByIdQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetMonitoringAlertByIdQuery, MonitoringAlertDto>
{
    public async Task<MonitoringAlertDto> Handle(GetMonitoringAlertByIdQuery request, CancellationToken cancellationToken)
    {
        var alert = await MonitoringAlertReads.OfTenant(db, currentUser)
                        .SingleOrDefaultAsync(row => row.PublicId == request.Id, cancellationToken)
                    ?? throw new NotFoundException("Monitoring alert", request.Id);
        return (await MonitoringAlertReads.ItemsAsync(db, currentUser, [alert], cancellationToken))[0];
    }
}

/// <summary>The reads of alerts that every route shares.</summary>
internal static class MonitoringAlertReads
{
    /// <summary>R9: the alerts of the caller's Tenant.</summary>
    public static IQueryable<MonitoringAlert> OfTenant(IApplicationDbContext db, ICurrentUser currentUser) =>
        db.MonitoringAlerts.AsNoTracking().Where(alert => alert.TenantId == currentUser.TenantId);

    public static async Task<IReadOnlyList<MonitoringAlertDto>> ItemsAsync(
        IApplicationDbContext db, ICurrentUser currentUser, IReadOnlyList<MonitoringAlert> alerts, CancellationToken cancellationToken)
    {
        var view = await MonitoringAlertView.CreateAsync(db, alerts, cancellationToken);
        var items = alerts.Select(view.Item).ToList();
        if (currentUser.Role is not { } role || !RolePermissions.Has(role, Policies.SuspicionRecordsManage))
        {
            return items;
        }

        // R28: the records that name each alert, for a caller who holds suspicion-records.manage only.
        var alertIds = alerts.Select(alert => alert.Id).ToList();
        var named = (await db.SuspicionRecordAlerts.AsNoTracking()
                .Where(row => alertIds.Contains(row.AlertId))
                .Join(db.SuspicionRecords.AsNoTracking(), row => row.SuspicionRecordId, record => record.Id,
                    (row, record) => new { row.AlertId, record.PublicId, record.Id })
                .ToListAsync(cancellationToken))
            .GroupBy(row => row.AlertId)
            .ToDictionary(group => group.Key, group => group.OrderBy(row => row.Id).Select(row => row.PublicId).ToList());
        return alerts.Select((alert, index) => new MonitoringAlertDto
        {
            Id = items[index].Id,
            Customer = items[index].Customer,
            AccountId = items[index].AccountId,
            Rule = items[index].Rule,
            Status = items[index].Status,
            RaisedAt = items[index].RaisedAt,
            RaisedBy = items[index].RaisedBy,
            Note = items[index].Note,
            Subject = items[index].Subject,
            Band = items[index].Band,
            Detail = items[index].Detail,
            Closed = items[index].Closed,
            ReviewReason = items[index].ReviewReason,
            SuspicionRecords = named.TryGetValue(alert.Id, out var records) ? records : []
        }).ToList();
    }
}
