using Hangfire;
using MyWealthV2.Application.DueDiligence;

namespace MyWealthV2.Infrastructure.Screening;

/// <summary>A run of the repeat that could not finish a Tenant (docs/features/due-diligence-screening.md R22).</summary>
public sealed class ScreeningRepeatFailedException(int tenants)
    : Exception($"Screening repeat failed for {tenants} tenant(s).");

/// <summary>The job <c>screening-repeat</c> (R22): writes the screenings the repeat makes due. No automatic retries.</summary>
public sealed class ScreeningRepeatJob(RequestRepeatScreenings repeat)
{
    public const string JobId = "screening-repeat";

    public RequestRepeatScreenings Repeat { get; } = repeat;

    [AutomaticRetry(Attempts = 0, OnAttemptsExceeded = AttemptsExceededAction.Fail)]
    public Task Run(CancellationToken cancellationToken) => throw new NotImplementedException();
}

/// <summary>Registers <c>screening-repeat</c>, daily at 15:00 UTC, on queue <c>screening</c> (R22).</summary>
public static class ScreeningRepeatRecurringJob
{
    public const string Cron = "0 15 * * *";

    public static void Register(IRecurringJobManager recurring)
    {
    }
}
