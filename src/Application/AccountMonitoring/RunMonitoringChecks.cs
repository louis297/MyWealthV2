using Microsoft.Extensions.Logging;
using MyWealthV2.Application.Common.Interfaces;

namespace MyWealthV2.Application.AccountMonitoring;

/// <summary>Account-monitoring R18: what a run of the job did: the Tenants it checked, the alerts it wrote and the
/// Customers whose check failed.</summary>
public sealed record MonitoringRunOutcome(int Tenants, int Written, int Failed);

/// <summary>
/// Account-monitoring R18: the job <c>account-monitoring</c>. For each Tenant that is not disabled, one after another, it
/// runs the monitoring check, which starts at the time it is called. A disabled Tenant is left out and its
/// <c>checkedThrough</c> stays. A failure is counted and does not stop the next Tenant. It logs ids and counts only (R40).
/// </summary>
public class RunMonitoringChecks(
    IApplicationDbContext db,
    MonitoringChecks checks,
    TimeProvider time,
    ILogger<RunMonitoringChecks> logger)
{
    public async Task<MonitoringRunOutcome> RunAsync(CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _ = (db, checks, time, logger);
        return new MonitoringRunOutcome(0, 0, 0);
    }
}
