using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-decision R39 to R41: a submission as a read returns it. A person is the PublicId of the user with the
/// name the submission kept; the rating, its reason and the note of an approval go only to a caller who decides (R40).
/// </summary>
internal sealed class SubmissionView
{
    private readonly IReadOnlyDictionary<int, (Guid PublicId, string Name)> _users;
    private readonly bool _readsRating;

    private readonly bool _readsScreening;

    private SubmissionView(IReadOnlyDictionary<int, (Guid PublicId, string Name)> users, bool readsRating, bool readsScreening)
    {
        _readsScreening = readsScreening;
        _users = users;
        _readsRating = readsRating;
    }

    public static async Task<SubmissionView> CreateAsync(
        IApplicationDbContext db,
        IEnumerable<DueDiligenceSubmission> submissions,
        bool readsRating,
        bool readsScreening,
        CancellationToken cancellationToken)
    {
        var ids = submissions
            .SelectMany(submission => new[]
            {
                submission.SubmittedByUserId, submission.ReturnedByUserId, submission.DecidedByUserId,
                submission.AdviserUserId, submission.DiscardedByUserId
            })
            .OfType<int>()
            .Distinct()
            .ToList();
        var users = await db.Users.AsNoTracking().IgnoreQueryFilters()
            .Where(user => ids.Contains(user.Id))
            .Select(user => new { user.Id, user.PublicId, user.Name })
            .ToDictionaryAsync(user => user.Id, user => (user.PublicId, user.Name), cancellationToken);
        return new SubmissionView(users, readsRating, readsScreening);
    }

    public DueDiligenceCurrentSubmissionDto Current(DueDiligenceSubmission submission) => new(
        submission.Number,
        submission.Status.ToString(),
        SubmittedBy(submission),
        submission.SubmittedAt,
        Returned(submission),
        Decision(submission));

    public DueDiligenceSubmissionDto Line(DueDiligenceSubmission submission) => new(
        submission.Number,
        submission.Status.ToString(),
        SubmittedBy(submission),
        submission.SubmittedAt,
        Returned(submission),
        Decision(submission),
        Discarded(submission))
    {
        Level = submission.PreparedLevel.ToString()
    };

    public DueDiligenceDecisionDto? Decision(DueDiligenceSubmission submission)
    {
        if (submission.Status is not (DueDiligenceSubmissionStatus.Approved or DueDiligenceSubmissionStatus.Declined))
        {
            return null;
        }

        var outcome = submission.Status.ToString();
        var by = Person(submission.DecidedByUserId!.Value, submission.DecidedByName!);
        var at = submission.DecidedAt!.Value;
        var adviser = Person(submission.AdviserUserId!.Value, submission.AdviserName!);
        var level = submission.Level?.ToString();

        // Due-diligence-enhanced R29: the indicators it kept, null for a decision from before the slice.
        var indicators = submission.ShownIndicators is { } shown ? DueDiligenceIndicators.Names(shown, _readsRating, _readsScreening) : null;
        if (_readsRating)
        {
            return new DueDiligenceRatedDecisionDto(
                outcome,
                by,
                at,
                adviser,
                level,
                submission.DecisionNote,
                submission.RiskRating is { } rating ? new DueDiligenceRiskRatingDto(rating.Name, rating.Band.ToString()) : null,
                submission.RiskRatingReason) { Indicators = indicators, Screened = submission.ShownScreened };
        }

        return submission.Status == DueDiligenceSubmissionStatus.Declined
            ? new DueDiligenceDeclineDto(outcome, by, at, adviser, level, submission.DecisionNote)
            {
                Indicators = indicators, Screened = submission.ShownScreened
            }
            : new DueDiligenceDecisionDto(outcome, by, at, adviser, level) { Indicators = indicators, Screened = submission.ShownScreened };
    }

    public DueDiligencePersonRefDto? SubmittedBy(DueDiligenceSubmission submission) =>
        submission.SubmittedByUserId is { } id ? Person(id, submission.SubmittedByName!) : null;

    public DueDiligenceReturnedDto? Returned(DueDiligenceSubmission submission) =>
        submission.ReturnedByUserId is { } id
            ? new DueDiligenceReturnedDto(Person(id, submission.ReturnedByName!), submission.ReturnedAt!.Value, submission.ReturnNote!)
            : null;

    /// <summary>A discard keeps no name (§6): who discarded is read with the name they have now.</summary>
    public DueDiligenceDiscardedDto? Discarded(DueDiligenceSubmission submission) =>
        submission.DiscardedByUserId is { } id
            ? new DueDiligenceDiscardedDto(Person(id, _users[id].Name), submission.DiscardedAt!.Value)
            : null;

    private DueDiligencePersonRefDto Person(int userId, string name) => new(_users[userId].PublicId, name);
}
