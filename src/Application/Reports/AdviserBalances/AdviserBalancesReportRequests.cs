using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Reports.AdviserBalances;

/// <summary>
/// The request and schedule side of the Adviser Balances Report: an Adviser of the caller's Tenant inside the caller's
/// scope. A manual request and a scheduled run are stamped with their <c>asOf</c>.
/// </summary>
public sealed class AdviserBalancesReportRequests(IApplicationDbContext db, TimeProvider time) : IScheduledReportRequests
{
    public string Code => AdviserBalancesBinder.Code;

    public async Task<ReportRequestBinding> BindManualAsync(
        JsonElement parameters,
        ReportCaller caller,
        CancellationToken cancellationToken)
    {
        var binding = AdviserBalancesBinder.Bind(
            parameters,
            caller.Role,
            caller.User.PublicId,
            AdviserBalancesBindMode.Request(ValuationRules.LastFinalDay(LedgerDay.Of(time.GetUtcNow()))));
        await AdviserReportScope.EnsureAsync(
            db, caller.TenantId, binding.AdviserId, caller.Role, caller.User.PublicId, cancellationToken);
        return new ReportRequestBinding(binding.SnapshotJson, time.GetUtcNow());
    }

    public async Task<string> BindScheduleAsync(
        JsonElement parameters,
        ReportSchedule? existing,
        ReportCaller caller,
        CancellationToken cancellationToken)
    {
        if (existing is not null)
        {
            await AdviserReportScope.EnsureSnapshotAsync(
                db, caller.User, existing.ParametersJson, "ReportSchedule", cancellationToken);
        }

        var binding = AdviserBalancesBinder.Bind(
            parameters, caller.Role, caller.User.PublicId, AdviserBalancesBindMode.Schedule);
        await AdviserReportScope.EnsureAsync(
            db, caller.TenantId, binding.AdviserId, caller.Role, caller.User.PublicId, cancellationToken);
        return binding.SnapshotJson;
    }

    public Task EnsureScheduleInScopeAsync(
        ReportSchedule schedule,
        ReportCaller caller,
        CancellationToken cancellationToken) =>
        AdviserReportScope.EnsureSnapshotAsync(
            db, caller.User, schedule.ParametersJson, "ReportSchedule", cancellationToken);

    public bool IsScheduleVisible(
        JsonElement parameters,
        ReportCaller caller,
        IReadOnlyDictionary<Guid, int?> customerAdvisers)
    {
        if (caller.Role == UserRole.Customer)
        {
            return false;
        }

        return caller.Role != UserRole.Adviser
               || (parameters.TryGetProperty("adviserId", out var adviserId)
                   && adviserId.TryGetGuid(out var id)
                   && id == caller.User.PublicId);
    }

    public async Task<ScheduledRun?> PrepareScheduledRunAsync(
        JsonElement parameters,
        int tenantId,
        CancellationToken cancellationToken)
    {
        var adviserId = AdviserBalancesBinder.Bind(
                parameters, UserRole.TenantAdmin, callerPublicId: null, AdviserBalancesBindMode.Snapshot)
            .AdviserId;
        var adviserExists = await db.Users.AsNoTracking().AnyAsync(
            row => row.PublicId == adviserId
                   && row.TenantId == tenantId
                   && row.Role == UserRole.Adviser,
            cancellationToken);
        return adviserExists ? new ScheduledRun(parameters.GetRawText(), time.GetUtcNow()) : null;
    }
}
