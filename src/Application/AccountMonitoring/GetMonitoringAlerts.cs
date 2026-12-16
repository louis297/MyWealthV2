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
        await Task.CompletedTask;
        _ = (db, currentUser);
        throw new NotImplementedException();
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
        await Task.CompletedTask;
        _ = (db, currentUser);
        throw new NotImplementedException();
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
        return alerts.Select(view.Item).ToList();
    }
}
