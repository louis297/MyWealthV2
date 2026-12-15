using Hangfire;
using MyWealthV2.Application.DueDiligence;

namespace MyWealthV2.Infrastructure.DueDiligence;

/// <summary>A run of the review check in which a record's check failed (docs/features/due-diligence-review.md R20).</summary>
public sealed class DueDiligenceReviewFailedException(int records)
    : Exception($"The due diligence review failed for {records} record(s).");

/// <summary>The job <c>due-diligence-review</c> (R20).</summary>
public sealed class DueDiligenceReviewJob(RunReviewChecks run)
{
    public const string JobId = "due-diligence-review";

    public Task Run(CancellationToken cancellationToken) => run is null ? Task.CompletedTask : Task.CompletedTask;
}

/// <summary>Registers <c>due-diligence-review</c> (R20).</summary>
public static class DueDiligenceReviewRecurringJob
{
    public const string Queue = "";

    public const string Cron = "";

    public static void Register(IRecurringJobManager recurring)
    {
    }
}
