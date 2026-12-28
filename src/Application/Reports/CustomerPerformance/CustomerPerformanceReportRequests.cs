using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Performance;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Reports.CustomerPerformance;

/// <summary>
/// The request and schedule side of the Performance Report: a Customer inside the caller's scope. A schedule names a
/// schedule period, and each run is the report of its two days (docs/features/report-schedule-period.md R13, R14, R17).
/// Its batch side is the one of <see cref="ReportBatchParameters"/>, with both days required
/// (docs/features/report-batches.md R4, R5).
/// </summary>
public sealed class CustomerPerformanceReportRequests(
    IApplicationDbContext db,
    TimeProvider time,
    ICustomerPerformance performance,
    PeriodBatches batches) : IPeriodBatchReportRequests
{
    public string Code => CustomerPerformanceBinder.Code;

    public async Task<ReportRequestBinding> BindManualAsync(
        JsonElement parameters,
        ReportCaller caller,
        CancellationToken cancellationToken)
    {
        // Performance-report R7, R11: the scope of a Customer report, then the period checked against the Customer
        // as the read would check it, so that a refusal is a message at the form and not a Failed execution.
        var binding = CustomerPerformanceBinder.Bind(parameters, LedgerDay.Of(time.GetUtcNow()));
        var customer = await CustomerReportScope.EnsureCustomerAsync(db, caller, binding.CustomerId, cancellationToken);
        var period = await performance.PeriodAsync(customer, binding.From, binding.To, cancellationToken);
        CustomerPerformanceBinder.EnsurePeriod(period);
        return new ReportRequestBinding(binding.SnapshotJson);
    }

    /// <summary>
    /// Report-schedule-period R14: the scope check first, so that a caller who may not read the Customer gets 404, then a
    /// Customer with no account held on the platform is refused.
    /// </summary>
    public async Task<string> BindScheduleAsync(
        JsonElement parameters,
        ReportSchedule? existing,
        ReportCaller caller,
        CancellationToken cancellationToken)
    {
        var binding = CustomerPerformanceBinder.BindSchedule(parameters);
        var customer = await CustomerReportScope.EnsureCustomerAsync(db, caller, binding.CustomerId, cancellationToken);
        var period = await performance.PeriodAsync(customer, from: null, to: null, cancellationToken);
        CustomerPerformanceBinder.EnsureSchedulable(period);
        return binding.SnapshotJson;
    }

    public async Task EnsureScheduleInScopeAsync(
        ReportSchedule schedule,
        ReportCaller caller,
        CancellationToken cancellationToken)
    {
        var parameters = JsonSerializer.Deserialize<JsonElement>(schedule.ParametersJson);
        var binding = CustomerPerformanceBinder.BindSchedule(parameters);
        await CustomerReportScope.EnsureCustomerAsync(db, caller, binding.CustomerId, cancellationToken);
    }

    public bool IsScheduleVisible(
        JsonElement parameters,
        ReportCaller caller,
        IReadOnlyDictionary<Guid, int?> customerAdvisers) =>
        CustomerReportScope.IsScheduleVisible(
            CustomerPerformanceBinder.BindSchedule(parameters).CustomerId, caller, customerAdvisers);

    /// <summary>Report-schedule-period R5, R17: the run of the period before the platform's UTC date.</summary>
    public async Task<ScheduledRun?> PrepareScheduledRunAsync(
        JsonElement parameters,
        int tenantId,
        CancellationToken cancellationToken)
    {
        var binding = CustomerPerformanceBinder.BindSchedule(parameters);
        var customerExists = await db.Users.AsNoTracking().AnyAsync(
            row => row.PublicId == binding.CustomerId
                   && row.TenantId == tenantId
                   && row.Role == UserRole.Customer,
            cancellationToken);
        return customerExists
            ? new ScheduledRun(CustomerPerformanceBinder.RunSnapshot(binding, LedgerDay.Of(time.GetUtcNow())))
            : null;
    }

    public bool ReadsChoice => true;

    public Task<string> BindBatchAsync(JsonElement parameters, int tenantId, CancellationToken cancellationToken) =>
        batches.BindAsync(parameters, tenantId, cancellationToken);

    public Task<IReadOnlyList<BatchCustomer>> BatchCustomersAsync(
        int tenantId, int reportId, string batchSnapshotJson, CancellationToken cancellationToken) =>
        batches.CustomersAsync(tenantId, reportId, batchSnapshotJson, cancellationToken);

    public string BindBatchSchedule(JsonElement parameters) => ReportBatchParameters.BindSchedule(parameters);

    public string BatchRunSnapshot(JsonElement scheduleParameters, DateOnly runDay) =>
        ReportBatchParameters.RunSnapshot(scheduleParameters, runDay).SnapshotJson;

    public string ExecutionSnapshot(string batchSnapshotJson, Guid customerId) =>
        ReportBatchParameters.ExecutionSnapshot(batchSnapshotJson, customerId);
}
