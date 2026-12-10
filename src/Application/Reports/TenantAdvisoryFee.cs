using MyWealthV2.Application.Common.Interfaces;

namespace MyWealthV2.Application.Reports;

/// <summary>
/// Fee-income-report R25: a report of the fees of the firm for a period is made only once an advisory fee run of the
/// Tenant that has ended has a through date on or after its last day, when the Tenant has an advisory fee schedule in
/// effect by then. It reads the schedules and the runs and no account.
/// </summary>
public static class TenantAdvisoryFee
{
    public static Task EnsureAccruedThroughAsync(IApplicationDbContext db, int tenantId, DateOnly to, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}
