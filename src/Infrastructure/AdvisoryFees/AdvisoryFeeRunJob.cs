using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MyWealthV2.Application.AdvisoryFees.Runs;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Infrastructure.AdvisoryFees;

/// <summary>A daily advisory fee job in which the run of at least one Tenant, or at least one account, failed
/// (advisory-fee-accrual R22).</summary>
public sealed class AdvisoryFeeRunFailedException(IReadOnlyList<Guid> tenants)
    : Exception($"The advisory fee run failed for tenants {string.Join(", ", tenants)}.");

/// <summary>
/// One execution of <c>advisory-fee-run</c> (advisory-fee-accrual R22): a run with trigger <c>Scheduled</c> through the
/// last final day for every Tenant that has at least one advisory fee schedule, in <c>Id</c> order, a disabled Tenant
/// included, each in its own scope. A failed Tenant is logged and does not stop the others; the job then fails once
/// every Tenant was tried. No automatic retries: the next day's run takes up what is left (R17).
/// </summary>
public sealed class AdvisoryFeeRunJob(
    IApplicationDbContext db,
    IServiceScopeFactory scopes,
    TimeProvider time,
    ILogger<AdvisoryFeeRunJob> logger)
{
    public const string JobId = "advisory-fee-run";

    public const string Queue = "advisory-fee";

    [AutomaticRetry(Attempts = 0, OnAttemptsExceeded = AttemptsExceededAction.Fail)]
    public async Task Run(CancellationToken cancellationToken)
    {
        var throughDate = ValuationRules.LastFinalDay(LedgerDay.Of(time.GetUtcNow()));
        var tenants = await db.Tenants.IgnoreQueryFilters().AsNoTracking()
            .Where(tenant => db.AdvisoryFeeSchedules.IgnoreQueryFilters().Any(schedule => schedule.TenantId == tenant.Id))
            .OrderBy(tenant => tenant.Id)
            .Select(tenant => new { tenant.Id, tenant.PublicId })
            .ToListAsync(cancellationToken);

        var failed = new List<Guid>();
        foreach (var tenant in tenants)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var run = await scope.ServiceProvider.GetRequiredService<IRunAdvisoryFees>()
                    .RunAsync(tenant.Id, throughDate, AdvisoryFeeRunTrigger.Scheduled, ranByUserId: null, cancellationToken);
                if (run.AccountsFailed > 0)
                {
                    logger.LogError("Advisory fee run {RunId} of tenant {TenantId} failed on {Count} accounts.",
                        run.PublicId, tenant.PublicId, run.AccountsFailed);
                    failed.Add(tenant.PublicId);
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Advisory fee run of tenant {TenantId} failed.", tenant.PublicId);
                failed.Add(tenant.PublicId);
            }
        }

        if (failed.Count > 0)
        {
            throw new AdvisoryFeeRunFailedException(failed);
        }
    }
}

/// <summary>R22: daily at 13:30 UTC on queue <c>advisory-fee</c>, after <c>valuation-run</c> at 13:00.</summary>
public static class AdvisoryFeeRunRecurringJob
{
    public const string Cron = "30 13 * * *";

    public static void Register(IRecurringJobManager recurring)
    {
        recurring.AddOrUpdate<AdvisoryFeeRunJob>(
            AdvisoryFeeRunJob.JobId,
            AdvisoryFeeRunJob.Queue,
            job => job.Run(CancellationToken.None),
            Cron,
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });
    }
}
