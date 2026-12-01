using Hangfire;

namespace MyWealthV2.Infrastructure.AdvisoryFees;

/// <summary>A daily advisory fee job in which the run of at least one Tenant, or at least one account, failed
/// (advisory-fee-accrual R22).</summary>
public sealed class AdvisoryFeeRunFailedException(IReadOnlyList<Guid> tenants)
    : Exception($"The advisory fee run failed for tenants {string.Join(", ", tenants)}.");

/// <summary>One execution of <c>advisory-fee-run</c> (advisory-fee-accrual R22).</summary>
public sealed class AdvisoryFeeRunJob
{
    public const string JobId = "advisory-fee-run";

    public const string Queue = "advisory-fee";

    [AutomaticRetry(Attempts = 0, OnAttemptsExceeded = AttemptsExceededAction.Fail)]
    public Task Run(CancellationToken cancellationToken) => throw new NotImplementedException();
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
