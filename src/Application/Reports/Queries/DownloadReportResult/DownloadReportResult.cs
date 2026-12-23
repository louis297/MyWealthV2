using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.Reports.Queries.DownloadReportResult;

[Authorize(Policy = Policies.ReportsCustomerRead + "," + Policies.ReportsBookRead + "," + Policies.ReportsTenantRead + "," + Policies.DueDiligenceRegister + ","
                    + Policies.AdviceRead)]
public record DownloadReportResultQuery(Guid Id) : IRequest<ReportPdf>;

public sealed record ReportPdf(byte[] Content);

public class DownloadReportResultHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IReportFileStore files) : IRequestHandler<DownloadReportResultQuery, ReportPdf>
{
    public async Task<ReportPdf> Handle(DownloadReportResultQuery request, CancellationToken cancellationToken)
    {
        var role = currentUser.Role ?? throw new UnauthorizedAccessException();
        var tenantId = currentUser.TenantId ?? throw new ForbiddenAccessException();
        var execution = await db.ReportExecutions.AsNoTracking()
                            .SingleOrDefaultAsync(
                                row => row.PublicId == request.Id && row.TenantId == tenantId,
                                cancellationToken)
                        ?? throw new NotFoundException("ReportExecution", request.Id);
        var report = await db.Reports.AsNoTracking()
                         .SingleAsync(row => row.Id == execution.ReportId, cancellationToken);
        // Compliance-role R13: a row of a report with a permission of its own is not found by a caller without it.
        if (ReportPermissions.HidesRowsOf(report.Code, currentUser.Holds))
        {
            throw new NotFoundException("ReportExecution", request.Id);
        }

        if (!currentUser.Holds(ReportPermissions.ReadPolicy(report.Code, report.Scope)))
        {
            throw new ForbiddenAccessException();
        }

        if (report.Scope == "Book")
        {
            if (role == UserRole.Adviser)
            {
                await AdviserReportScope.EnsureSnapshotAsync(
                    db, currentUser, execution.ParametersJson, "ReportExecution", cancellationToken);
            }
        }
        else if (report.Scope == ReportScopes.Customer && role != UserRole.TenantAdmin)
        {
            await EnsureCustomerScopeAsync(execution.ParametersJson, tenantId, role, cancellationToken);
        }

        if (execution.Status != "Succeeded" || execution.ResultStorageKey is null)
        {
            throw new ReportNotReadyException();
        }

        var pdf = await files.ReadAsync(execution.ResultStorageKey, cancellationToken)
                  ?? throw new ReportNotReadyException();
        return new ReportPdf(pdf);
    }

    /// <summary>
    /// The Customer of a Customer report is the <c>customerId</c> of its snapshot, whatever the other parameters of the
    /// report (performance-report R7), as the reads of an execution find it.
    /// </summary>
    private async Task EnsureCustomerScopeAsync(
        string parametersJson,
        int tenantId,
        UserRole role,
        CancellationToken cancellationToken)
    {
        if (!ReportExecutionVisibility.TryReadParameters(parametersJson, out var parameters)
            || !ReportExecutionVisibility.TryReadCustomerId(parameters, out var customerId))
        {
            throw new NotFoundException("ReportExecution", "parameters");
        }

        var customer = await db.Users.AsNoTracking()
                           .SingleOrDefaultAsync(
                               row => row.PublicId == customerId
                                      && row.TenantId == tenantId
                                      && row.Role == UserRole.Customer,
                               cancellationToken)
                       ?? throw new NotFoundException("Customer", customerId);

        CustomerReportScope.Ensure(customer, role, currentUser);
    }
}
