using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Reports.CustomerTransactions;

/// <summary>The request and schedule side of the Customer Transactions Report: a Customer inside the caller's scope.</summary>
public sealed class CustomerTransactionsReportRequests(IApplicationDbContext db) : IScheduledReportRequests
{
    public string Code => CustomerTransactionsBinder.Code;

    public async Task<ReportRequestBinding> BindManualAsync(
        JsonElement parameters,
        ReportCaller caller,
        CancellationToken cancellationToken) =>
        new(await BindAsync(parameters, caller, cancellationToken));

    public Task<string> BindScheduleAsync(
        JsonElement parameters,
        ReportSchedule? existing,
        ReportCaller caller,
        CancellationToken cancellationToken) =>
        BindAsync(parameters, caller, cancellationToken);

    public async Task EnsureScheduleInScopeAsync(
        ReportSchedule schedule,
        ReportCaller caller,
        CancellationToken cancellationToken)
    {
        var parameters = JsonSerializer.Deserialize<JsonElement>(schedule.ParametersJson);
        var binding = CustomerTransactionsBinder.Bind(parameters);
        await CustomerReportScope.EnsureCustomerAsync(db, caller, binding.CustomerId, cancellationToken);
    }

    public bool IsScheduleVisible(
        JsonElement parameters,
        ReportCaller caller,
        IReadOnlyDictionary<Guid, int?> customerAdvisers)
    {
        var binding = CustomerTransactionsBinder.Bind(parameters);
        if (caller.Role == UserRole.Customer && caller.User.PublicId != binding.CustomerId)
        {
            return false;
        }

        if (caller.Role == UserRole.Adviser
            && (!customerAdvisers.TryGetValue(binding.CustomerId, out var adviserPersonId)
                || adviserPersonId != caller.User.Person?.Id))
        {
            return false;
        }

        return true;
    }

    public async Task<ScheduledRun?> PrepareScheduledRunAsync(
        JsonElement parameters,
        int tenantId,
        CancellationToken cancellationToken)
    {
        var customerId = CustomerTransactionsBinder.Bind(parameters).CustomerId;
        var customerExists = await db.Users.AsNoTracking().AnyAsync(
            row => row.PublicId == customerId
                   && row.TenantId == tenantId
                   && row.Role == UserRole.Customer,
            cancellationToken);
        return customerExists ? new ScheduledRun() : null;
    }

    private async Task<string> BindAsync(JsonElement parameters, ReportCaller caller, CancellationToken cancellationToken)
    {
        var binding = CustomerTransactionsBinder.Bind(parameters);
        await CustomerReportScope.EnsureCustomerAsync(db, caller, binding.CustomerId, cancellationToken);
        return binding.SnapshotJson;
    }
}
