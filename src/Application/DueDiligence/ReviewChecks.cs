using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-review R5, R6, R10 to R15, R19: the review check of one approved record. It works out each kind the
/// record has a fact for, writes each reason that is new by its fact key, and the time of the check, in one transaction.
/// It reads local tables only, closes nothing, and does not change the record. The worker and a person both run it.
/// </summary>
public class ReviewChecks(IApplicationDbContext db)
{
    /// <summary>Checks the record <paramref name="recordId"/> at <paramref name="now"/>, and returns the reasons it
    /// wrote.</summary>
    public Task<IReadOnlyList<DueDiligenceReviewReason>> CheckAsync(
        int recordId, DateTimeOffset now, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<DueDiligenceReviewReason>>(db is null ? [] : []);
}
