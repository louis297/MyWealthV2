using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Reports;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.Queries.GetReportExecutions;

[Authorize(Policy = Policies.ReportsCustomerRead + "," + Policies.ReportsBookRead + "," + Policies.ReportsTenantRead + "," + Policies.DueDiligenceRegister + ","
                    + Policies.AdviceRead)]
public record GetReportExecutionsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Scope = null,
    Guid? ReportId = null,
    Guid? CustomerId = null,
    string? TriggerKind = null) : IRequest<PagedList<ReportExecutionDto>>;

public class GetReportExecutionsQueryValidator : AbstractValidator<GetReportExecutionsQuery>
{
    public GetReportExecutionsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}

public class GetReportExecutionsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetReportExecutionsQuery, PagedList<ReportExecutionDto>>
{
    public async Task<PagedList<ReportExecutionDto>> Handle(
        GetReportExecutionsQuery request,
        CancellationToken cancellationToken)
    {
        var role = currentUser.Role ?? throw new UnauthorizedAccessException();
        var tenantId = currentUser.TenantId ?? throw new NotFoundException("Tenant", "current");
        var scopes = ReadableScopes(currentUser.Holds, request.Scope);
        var triggerKinds = TriggerKinds(request.TriggerKind);

        var rows = await (
            from execution in db.ReportExecutions.AsNoTracking()
            join report in db.Reports.AsNoTracking() on execution.ReportId equals report.Id
            where execution.TenantId == tenantId
                && scopes.Contains(report.Scope)
                && triggerKinds.Contains(execution.TriggerKind)
                && (request.ReportId == null || report.PublicId == request.ReportId)
            orderby execution.Created descending, execution.Id descending
            select new
            {
                execution.PublicId,
                ReportPublicId = report.PublicId,
                ReportName = report.Name,
                report.Code,
                report.Scope,
                execution.Status,
                execution.TriggerKind,
                execution.Created,
                execution.ParametersJson,
                execution.AsOf
            }).ToListAsync(cancellationToken);

        var customers = await db.Users.AsNoTracking()
            .Where(row => row.TenantId == tenantId && row.Role == UserRole.Customer)
            .Select(row => new { row.PublicId, row.AdviserId })
            .ToDictionaryAsync(row => row.PublicId, row => row.AdviserId, cancellationToken);

        var items = new List<ReportExecutionDto>();
        foreach (var row in rows)
        {
            if (!currentUser.Holds(ReportPermissions.ReadPolicy(row.Code, row.Scope)))
            {
                continue;
            }

            if (!ReportExecutionVisibility.TryReadParameters(row.ParametersJson, out var parameters))
            {
                continue;
            }

            if (!ReportExecutionVisibility.IsVisible(row.Scope, parameters, role, currentUser, customers))
            {
                continue;
            }

            // R18: the runs of one Customer, inside what the caller can see and before paging.
            if (request.CustomerId is { } customerId
                && (!ReportExecutionVisibility.TryReadCustomerId(parameters, out var runCustomerId) || runCustomerId != customerId))
            {
                continue;
            }

            items.Add(new ReportExecutionDto
            {
                Id = row.PublicId,
                ReportId = row.ReportPublicId,
                ReportName = row.ReportName,
                Status = row.Status,
                TriggerKind = row.TriggerKind,
                Created = row.Created,
                Parameters = parameters,
                AsOf = row.AsOf
            });
        }

        return new PagedList<ReportExecutionDto>
        {
            Items = items
                .Skip((request.Page - 1) * request.PageSize)
                .Take(request.PageSize)
                .ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = items.Count
        };
    }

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
                new ValidationFailure(nameof(GetReportExecutionsQuery.Scope), ReportScopes.InvalidMessage)
            ]);
        }

        if (!ReportPermissions.ReadsSomeOf(scope, holds))
        {
            throw new ForbiddenAccessException();
        }

        return [scope];
    }

    public const string InvalidTriggerKindMessage = "Trigger kind must be one or more of Manual, Scheduled and Event, comma-separated.";

    /// <summary>
    /// Trade-confirmation R26: the trigger kinds to keep. Not sent, <c>Manual</c> and <c>Scheduled</c>: an execution made
    /// by an event is left off. The kinds are part of the query, so those executions are not loaded.
    /// </summary>
    private static IReadOnlyList<string> TriggerKinds(string? triggerKind)
    {
        if (triggerKind is null)
        {
            return [ReportTriggerKinds.Manual, ReportTriggerKinds.Scheduled];
        }

        var kinds = triggerKind.Split(',', StringSplitOptions.TrimEntries);
        if (kinds.Any(kind => kind is not (ReportTriggerKinds.Manual or ReportTriggerKinds.Scheduled or ReportTriggerKinds.Event)))
        {
            throw new ValidationException([
                new ValidationFailure(nameof(GetReportExecutionsQuery.TriggerKind), InvalidTriggerKindMessage)
            ]);
        }

        return kinds.Distinct(StringComparer.Ordinal).ToList();
    }

}
