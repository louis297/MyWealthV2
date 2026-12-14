using Hangfire;
using MyWealthV2.Application.DueDiligence;

namespace MyWealthV2.Infrastructure.Screening;

/// <summary>A run of the repeat that could not finish a Tenant (docs/features/due-diligence-screening.md R22).</summary>
public sealed class ScreeningRepeatFailedException(int tenants)
    : Exception($"Screening repeat failed for {tenants} tenant(s).");

/// <summary>The job <c>screening-repeat</c> (R22): writes the screenings the repeat makes due, Tenant after Tenant; a
/// failure for one does not stop the next, and the run is then reported to Hangfire as failed. No automatic
/// retries.</summary>
public sealed class ScreeningRepeatJob(RequestRepeatScreenings repeat)
{
    public const string JobId = "screening-repeat";

    [AutomaticRetry(Attempts = 0, OnAttemptsExceeded = AttemptsExceededAction.Fail)]
    public async Task Run(CancellationToken cancellationToken)
    {
        var outcome = await repeat.RunAsync(cancellationToken);
        if (outcome.FailedTenants > 0)
        {
            throw new ScreeningRepeatFailedException(outcome.FailedTenants);
        }
    }
}

/// <summary>Registers <c>screening-repeat</c>, daily at 15:00 UTC, on queue <c>screening</c> (R22).</summary>
public static class ScreeningRepeatRecurringJob
{
    public const string Cron = "0 15 * * *";

    public static void Register(IRecurringJobManager recurring) =>
        recurring.AddOrUpdate<ScreeningRepeatJob>(
            ScreeningRepeatJob.JobId,
            ScreeningSyncRecurringJob.Queue,
            job => job.Run(CancellationToken.None),
            Cron,
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });
}
