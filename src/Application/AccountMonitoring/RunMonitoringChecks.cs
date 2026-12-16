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
        var tenants = await db.Tenants.IgnoreQueryFilters().AsNoTracking()
            .Where(tenant => tenant.IsActive)
            .OrderBy(tenant => tenant.Id)
            .Select(tenant => new { tenant.Id, tenant.PublicId })
            .ToListAsync(cancellationToken);
        int done = 0, written = 0, failed = 0;
        foreach (var tenant in tenants)
        {
            try
            {
                var outcome = await checks.CheckAsync(tenant.Id, time.GetUtcNow(), cancellationToken);
                written += outcome.Written;
                failed += outcome.Failed;
                done++;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                failed++;
                logger.LogError(
                    "The monitoring check of tenant {TenantId} failed with {FailureType}; the run goes on.",
                    tenant.PublicId, exception.GetType().Name);
            }
            finally
            {
                db.ClearTrackedChanges();
            }
        }

        return new MonitoringRunOutcome(done, written, failed);
    }
}
