using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Performance;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Reports.CustomerStatement;

/// <summary>
/// The request and schedule side of the Customer Statement (docs/features/customer-statement.md R2, R6, R8): a Customer
/// inside the caller's scope, and the period checked against the Customer.
/// </summary>
public sealed class CustomerStatementReportRequests(
    IApplicationDbContext db,
    TimeProvider time,
    ICustomerPerformance performance) : IScheduledReportRequests
{
    public string Code => CustomerStatementBinder.Code;

    /// <summary>
    /// R2, R6: the form and the clock first, then the scope of a Customer report, so that a caller who may not read the
    /// Customer gets 404 and learns nothing, then the period checked against the Customer, so that a refusal is a
    /// message at the form and not a Failed execution.
    /// </summary>
    public async Task<ReportRequestBinding> BindManualAsync(JsonElement parameters, ReportCaller caller, CancellationToken cancellationToken)
    {
        var binding = CustomerStatementBinder.Bind(parameters, LedgerDay.Of(time.GetUtcNow()));
        var customer = await CustomerReportScope.EnsureCustomerAsync(db, caller, binding.CustomerId, cancellationToken);
        var period = await performance.PeriodAsync(customer, binding.From, binding.To, cancellationToken);
        CustomerStatementBinder.EnsurePeriod(period);
        return new ReportRequestBinding(binding.SnapshotJson);
    }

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
