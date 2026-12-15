using Hangfire;
using MyWealthV2.Application.DueDiligence;

namespace MyWealthV2.Infrastructure.DueDiligence;

/// <summary>A run of the review check in which a record's check failed (docs/features/due-diligence-review.md R20).</summary>
public sealed class DueDiligenceReviewFailedException(int records)
    : Exception($"The due diligence review failed for {records} record(s).");

/// <summary>The job <c>due-diligence-review</c> (R20): checks every approved record; a run in which any check failed is
/// reported to Hangfire as failed after every record was tried. No automatic retries.</summary>
public sealed class DueDiligenceReviewJob(RunReviewChecks run)
{
    public const string JobId = "due-diligence-review";

    [AutomaticRetry(Attempts = 0, OnAttemptsExceeded = AttemptsExceededAction.Fail)]
    public async Task Run(CancellationToken cancellationToken)
    {
        var outcome = await run.RunAsync(cancellationToken);
        if (outcome.Failed > 0)
        {
            throw new DueDiligenceReviewFailedException(outcome.Failed);
        }
    }
}

/// <summary>Registers <c>due-diligence-review</c>, daily at 16:00 UTC, on queue <c>due-diligence</c> (R20).</summary>
public static class DueDiligenceReviewRecurringJob
{
    public const string Queue = "due-diligence";

    public const string Cron = "0 16 * * *";

    public static void Register(IRecurringJobManager recurring) =>
        recurring.AddOrUpdate<DueDiligenceReviewJob>(
            DueDiligenceReviewJob.JobId,
            Queue,
            job => job.Run(CancellationToken.None),
            Cron,
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });
}
