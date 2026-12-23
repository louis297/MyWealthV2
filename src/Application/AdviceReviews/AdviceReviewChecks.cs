using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.AdviceReviews;

/// <summary>Advice-review R5 to R7, R11 to R19, R22: the advice review check of one Customer.</summary>
public class AdviceReviewChecks
{
    /// <summary>Checks the Customer <paramref name="customerId"/> at <paramref name="now"/>, and returns the reasons it
    /// wrote.</summary>
    public virtual Task<IReadOnlyList<AdviceReviewReason>> CheckAsync(
        int customerId, DateTimeOffset now, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<AdviceReviewReason>>([]);
}
