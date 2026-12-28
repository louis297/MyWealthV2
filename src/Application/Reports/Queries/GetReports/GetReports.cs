using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.Queries.GetReports;

[Authorize(Policy = Policies.ReportsCustomerRead + "," + Policies.ReportsBookRead + "," + Policies.ReportsTenantRead + "," + Policies.DueDiligenceRegister + ","
                    + Policies.AdviceRead)]
public record GetReportsQuery(string? Scope) : IRequest<IReadOnlyList<ReportCatalogDto>>;

public class GetReportsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, IReportRequestsRegistry registry)
    : IRequestHandler<GetReportsQuery, IReadOnlyList<ReportCatalogDto>>
{
    public async Task<IReadOnlyList<ReportCatalogDto>> Handle(
        GetReportsQuery request,
        CancellationToken cancellationToken)
    {
        var role = currentUser.Role ?? throw new UnauthorizedAccessException();
        var tenantId = currentUser.TenantId ?? throw new NotFoundException("Tenant", "current");
        var scopes = ReadableScopes(currentUser.Holds, request.Scope);

        var rows = await (
            from grant in db.TenantReports.AsNoTracking()
            join report in db.Reports.AsNoTracking() on grant.ReportId equals report.Id
            where grant.TenantId == tenantId && report.IsActive && scopes.Contains(report.Scope)
            orderby report.Code
            select new
            {
                report.PublicId,
                report.Code,
                report.Name,
                report.Function,
                report.Scope,
                report.AllowedTriggers
            }).ToListAsync(cancellationToken);

        // Compliance-role R13: a report with a permission of its own is listed to a holder of it only.
        return rows.Where(row => currentUser.Holds(ReportPermissions.ReadPolicy(row.Code, row.Scope))).Select(row => new ReportCatalogDto
        {
            Id = row.PublicId,
            Code = row.Code,
            Name = row.Name,
            Function = row.Function,
            Scope = row.Scope,
            AllowedTriggers = TenantReportGrantDto.ParseTriggers(row.AllowedTriggers),
            EveryCustomer = registry.FindPeriodBatch(row.Code) is not null
        }).ToList();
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
                new ValidationFailure(nameof(GetReportsQuery.Scope), ReportScopes.InvalidMessage)
            ]);
        }

        if (!ReportPermissions.ReadsSomeOf(scope, holds))
        {
            throw new ForbiddenAccessException();
        }

        return [scope];
    }

}
