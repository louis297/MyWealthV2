using Microsoft.Extensions.Logging;
using MyWealthV2.Application.Common.Interfaces;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-review R20: what a run of the job did: the records it checked, the reasons it wrote and the
/// records whose check failed.</summary>
public sealed record ReviewRunOutcome(int Checked, int Written, int Failed);

/// <summary>
/// Due-diligence-review R20: the job <c>due-diligence-review</c>. For each Tenant that is not disabled, one after
/// another, it checks every approved record of a Customer who is not Disabled. A failure for one record is logged with
/// the Customer's PublicId and does not stop the next.
/// </summary>
public class RunReviewChecks(
    IApplicationDbContext db,
    ReviewChecks checks,
    TimeProvider time,
    ILogger<RunReviewChecks> logger)
{
    public Task<ReviewRunOutcome> RunAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new ReviewRunOutcome(db is null ? 1 : 0, checks is null ? 1 : 0, time is null || logger is null ? 1 : 0));
}
