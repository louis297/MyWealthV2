using System.Text.Json;
using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Reports.BankReconciliation;

/// <summary>
/// The request and schedule side of the Bank Reconciliation Report: a client money account, or a fund bank account, of the
/// caller's Tenant.
/// </summary>
public sealed class BankReconciliationReportRequests(IApplicationDbContext db) : IScheduledReportRequests
{
    public string Code => BankReconciliationBinder.Code;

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

    // Bank-reconciliation R22: the Tenant scope's policy, checked by the pipeline, is the whole scope check.
    public Task EnsureScheduleInScopeAsync(
        ReportSchedule schedule,
        ReportCaller caller,
        CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public bool IsScheduleVisible(
        JsonElement parameters,
        ReportCaller caller,
        IReadOnlyDictionary<Guid, int?> customerAdvisers) =>
        caller.Role != UserRole.Customer;

    public async Task<ScheduledRun?> PrepareScheduledRunAsync(
        JsonElement parameters,
        int tenantId,
        CancellationToken cancellationToken)
    {
        var binding = BankReconciliationBinder.Bind(parameters);
        var accountExists = await db.ClientMoneyAccounts.AsNoTracking()
            .Named(binding.ClientMoneyAccountId, binding.FundBankAccountId)
            .AnyAsync(row => row.TenantId == tenantId, cancellationToken);
        return accountExists ? new ScheduledRun(parameters.GetRawText()) : null;
    }

    private async Task<string> BindAsync(JsonElement parameters, ReportCaller caller, CancellationToken cancellationToken)
    {
        var binding = BankReconciliationBinder.Bind(parameters);
        await BankReconciliationBinder.EnsureScopeAsync(db, caller.TenantId, binding, cancellationToken);
        return binding.SnapshotJson;
    }
}
