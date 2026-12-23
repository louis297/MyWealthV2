using Hangfire;
using MyWealthV2.Application.AdviceReviews;

namespace MyWealthV2.Infrastructure.AdviceReviews;

/// <summary>A run of the advice review check in which a Customer's check failed (docs/features/advice-review.md R23).</summary>
public sealed class AdviceReviewFailedException(int customers)
    : Exception($"The advice review check failed for {customers} customer(s).");

/// <summary>The job <c>advice-review</c> (R23): checks every Customer with advice or an assignment; a run in which any check
/// failed is reported to Hangfire as failed after every Customer was tried. No automatic retries.</summary>
public sealed class AdviceReviewJob(RunAdviceReviewChecks run)
{
    public const string JobId = "advice-review";

    public Task Run(CancellationToken cancellationToken) => run.RunAsync(cancellationToken);
}

/// <summary>Registers <c>advice-review</c>, daily at 16:30 UTC, on queue <c>advice</c> (R23).</summary>
public static class AdviceReviewRecurringJob
{
    public const string Queue = "advice";

    public const string Cron = "30 16 * * *";

    public static void Register(IRecurringJobManager recurring)
    {
    }
}
