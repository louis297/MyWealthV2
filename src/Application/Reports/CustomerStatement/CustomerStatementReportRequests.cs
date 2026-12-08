using System.Text.Json;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Reports.CustomerStatement;

/// <summary>
/// The request and schedule side of the Customer Statement (docs/features/customer-statement.md R2, R6, R8): a Customer
/// inside the caller's scope, and the period checked against the Customer.
/// </summary>
public sealed class CustomerStatementReportRequests : IScheduledReportRequests
{
    public string Code => CustomerStatementBinder.Code;

    public Task<ReportRequestBinding> BindManualAsync(JsonElement parameters, ReportCaller caller, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task<string> BindScheduleAsync(
        JsonElement parameters,
        ReportSchedule? existing,
        ReportCaller caller,
        CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task EnsureScheduleInScopeAsync(ReportSchedule schedule, ReportCaller caller, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public bool IsScheduleVisible(JsonElement parameters, ReportCaller caller, IReadOnlyDictionary<Guid, int?> customerAdvisers) =>
        throw new NotImplementedException();

    public Task<ScheduledRun?> PrepareScheduledRunAsync(JsonElement parameters, int tenantId, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
