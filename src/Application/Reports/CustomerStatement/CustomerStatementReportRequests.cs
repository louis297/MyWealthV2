using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Performance;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Reports.CustomerStatement;

/// <summary>
/// The request and schedule side of the Customer Statement (docs/features/customer-statement.md R2, R6, R8): a Customer
/// inside the caller's scope, and the period checked against the Customer. Its batch side is the one of
/// <see cref="ReportBatchParameters"/> (docs/features/report-batches.md R4, R5).
/// </summary>
public sealed class CustomerStatementReportRequests(
    IApplicationDbContext db,
    TimeProvider time,
    ICustomerPerformance performance,
    PeriodBatches batches) : IPeriodBatchReportRequests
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

    /// <summary>R8: the scope check first, so that a caller who may not read the Customer gets 404, then a Customer with
    /// no account held on the platform is refused. A Customer not valued yet is accepted.</summary>
    public async Task<string> BindScheduleAsync(
        JsonElement parameters,
        ReportSchedule? existing,
        ReportCaller caller,
        CancellationToken cancellationToken)
    {
        var binding = CustomerStatementBinder.BindSchedule(parameters);
        var customer = await CustomerReportScope.EnsureCustomerAsync(db, caller, binding.CustomerId, cancellationToken);
        var period = await performance.PeriodAsync(customer, from: null, to: null, cancellationToken);
        CustomerStatementBinder.EnsureSchedulable(period);
        return binding.SnapshotJson;
    }

    public async Task EnsureScheduleInScopeAsync(ReportSchedule schedule, ReportCaller caller, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        var parameters = JsonSerializer.Deserialize<JsonElement>(schedule.ParametersJson);
        var binding = CustomerStatementBinder.BindSchedule(parameters);
        await CustomerReportScope.EnsureCustomerAsync(db, caller, binding.CustomerId, cancellationToken);
    }

    public bool IsScheduleVisible(JsonElement parameters, ReportCaller caller, IReadOnlyDictionary<Guid, int?> customerAdvisers) =>
        CustomerReportScope.IsScheduleVisible(CustomerStatementBinder.BindSchedule(parameters).CustomerId, caller, customerAdvisers);

    /// <summary>R8: the run of the schedule period before the platform's UTC date, with its two days. The job checks
    /// nothing about the period: a run that comes before its period can be read ends as R9 says.</summary>
    public async Task<ScheduledRun?> PrepareScheduledRunAsync(JsonElement parameters, int tenantId, CancellationToken cancellationToken)
    {
        var binding = CustomerStatementBinder.BindSchedule(parameters);
        var customerExists = await db.Users.AsNoTracking().AnyAsync(
            row => row.PublicId == binding.CustomerId && row.TenantId == tenantId && row.Role == UserRole.Customer,
            cancellationToken);
        return customerExists
            ? new ScheduledRun(CustomerStatementBinder.RunSnapshot(binding, LedgerDay.Of(time.GetUtcNow())))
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
