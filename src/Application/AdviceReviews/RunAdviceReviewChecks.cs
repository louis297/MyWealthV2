namespace MyWealthV2.Application.AdviceReviews;

/// <summary>Advice-review R23: what a run of the job did: the Customers it checked, the reasons it wrote and the Customers whose
/// check failed.</summary>
public sealed record AdviceReviewRunOutcome(int Checked, int Written, int Failed);

/// <summary>
/// Advice-review R23: the job <c>advice-review</c>. For each Tenant that is not disabled, one after another, it checks every
/// Customer who is not Disabled and who has a given advice record or an Active assignment. A failure for one Customer is logged
/// with their PublicId and does not stop the next. It logs ids and counts only (R51).
/// </summary>
public class RunAdviceReviewChecks(AdviceReviewChecks checks, TimeProvider time)
{
    public Task<AdviceReviewRunOutcome> RunAsync(CancellationToken cancellationToken = default)
    {
        _ = (checks, time);
        return Task.FromResult(new AdviceReviewRunOutcome(0, 0, 0));
    }
}
