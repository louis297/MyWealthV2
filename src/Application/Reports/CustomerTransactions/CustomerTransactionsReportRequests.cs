using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Reports.CustomerTransactions;

/// <summary>The request and schedule side of the Customer Transactions Report: a Customer inside the caller's scope.</summary>
public sealed class CustomerTransactionsReportRequests(IApplicationDbContext db, TimeProvider time) : IScheduledReportRequests
{
    public string Code => CustomerTransactionsBinder.Code;

    /// <summary>Report-schedule-period R5: the platform's UTC date when the job creates the execution.</summary>
    private DateOnly RunDay => LedgerDay.Of(time.GetUtcNow());

    public async Task<ReportRequestBinding> BindManualAsync(
        JsonElement parameters,
        ReportCaller caller,
        CancellationToken cancellationToken)
    {
        var binding = CustomerTransactionsBinder.Bind(parameters);
        await CustomerReportScope.EnsureCustomerAsync(db, caller, binding.CustomerId, cancellationToken);
        return new ReportRequestBinding(binding.SnapshotJson);
    }

    /// <summary>Report-schedule-period R11: a schedule period or two dates.</summary>
    public async Task<string> BindScheduleAsync(
        JsonElement parameters,
        ReportSchedule? existing,
        ReportCaller caller,
        CancellationToken cancellationToken)
    {
        var binding = CustomerTransactionsBinder.BindSchedule(parameters);
        await CustomerReportScope.EnsureCustomerAsync(db, caller, binding.CustomerId, cancellationToken);
        return binding.SnapshotJson;
    }

    public async Task EnsureScheduleInScopeAsync(
        ReportSchedule schedule,
        ReportCaller caller,
        CancellationToken cancellationToken)
    {
        var parameters = JsonSerializer.Deserialize<JsonElement>(schedule.ParametersJson);
        var binding = CustomerTransactionsBinder.BindSchedule(parameters);
        await CustomerReportScope.EnsureCustomerAsync(db, caller, binding.CustomerId, cancellationToken);
    }

    public bool IsScheduleVisible(
        JsonElement parameters,
        ReportCaller caller,
        IReadOnlyDictionary<Guid, int?> customerAdvisers) =>
        CustomerReportScope.IsScheduleVisible(
            CustomerTransactionsBinder.BindSchedule(parameters).CustomerId, caller, customerAdvisers);

    public async Task<ScheduledRun?> PrepareScheduledRunAsync(
        JsonElement parameters,
        int tenantId,
        CancellationToken cancellationToken)
    {
        var binding = CustomerTransactionsBinder.BindSchedule(parameters);
        var customerExists = await db.Users.AsNoTracking().AnyAsync(
            row => row.PublicId == binding.CustomerId
                   && row.TenantId == tenantId
                   && row.Role == UserRole.Customer,
            cancellationToken);
        if (!customerExists)
            return null;

        // Report-schedule-period R2, R17: a schedule period becomes the two dates of this run; two dates stay as stored.
        return new ScheduledRun(binding.Period is null
            ? parameters.GetRawText()
            : CustomerTransactionsBinder.RunSnapshot(binding, RunDay));
    }
}
