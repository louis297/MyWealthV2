using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Reports;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.Reports.Queries.GetCustomerAutomaticReports;

/// <summary>Report-batches R32: the reports that take a batch, and whether each is on for the Customer.</summary>
[Authorize(Policy = Policies.ReportsCustomerRead)]
public record GetCustomerAutomaticReportsQuery(Guid CustomerId) : IRequest<IReadOnlyList<CustomerAutomaticReportDto>>;

public class GetCustomerAutomaticReportsQueryHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IReportRequestsRegistry registry)
    : IRequestHandler<GetCustomerAutomaticReportsQuery, IReadOnlyList<CustomerAutomaticReportDto>>
{
    public async Task<IReadOnlyList<CustomerAutomaticReportDto>> Handle(
        GetCustomerAutomaticReportsQuery request,
        CancellationToken cancellationToken)
    {
        var role = currentUser.Role ?? throw new UnauthorizedAccessException();
        var tenantId = currentUser.TenantId ?? throw new NotFoundException("Customer", request.CustomerId);

        // The scope of a Customer-scoped report (reports R8): any other id is 404.
        var customer = await CustomerReportScope.EnsureCustomerAsync(
            db, new ReportCaller(currentUser, tenantId, role), request.CustomerId, cancellationToken);

        var granted = await (
            from grant in db.TenantReports.AsNoTracking()
            join report in db.Reports.AsNoTracking() on grant.ReportId equals report.Id
            where grant.TenantId == tenantId && report.IsActive
            select new { report.Id, report.PublicId, report.Code, report.Name }).ToListAsync(cancellationToken);
        var reports = granted
            .Where(report => registry.FindBatch(report.Code) is not null)
            .OrderBy(report => report.Name, StringComparer.Ordinal)
            .ThenBy(report => report.Code, StringComparer.Ordinal)
            .ToList();

        var ids = reports.Select(report => report.Id).ToList();
        var choices = await db.CustomerAutomaticReports.AsNoTracking()
            .Where(choice => choice.TenantId == tenantId && choice.CustomerId == customer.Id && ids.Contains(choice.ReportId))
            .ToDictionaryAsync(choice => choice.ReportId, choice => choice.Enabled, cancellationToken);

        return reports.Select(report =>
        {
            bool? choice = choices.TryGetValue(report.Id, out var enabled) ? enabled : null;
            return new CustomerAutomaticReportDto
            {
                ReportId = report.PublicId,
                ReportName = report.Name,
                Enabled = AutomaticReports.IsOn(choice),
                Chosen = choice is not null
            };
        }).ToList();
    }
}
