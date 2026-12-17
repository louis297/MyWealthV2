using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-review §8.1: the item of a review reason. Loads what the items of a set of reasons name: the numbers of
/// the submissions, the people, the nominated bank accounts, the hits, the verifications and the decisions.
/// </summary>
internal sealed class ReviewReasonView
{
    private readonly IReadOnlyDictionary<int, int> _numbers;
    private readonly IReadOnlyDictionary<int, Guid> _people;
    private readonly IReadOnlyDictionary<int, Guid> _accounts;
    private readonly IReadOnlyDictionary<int, (Guid Id, ScreeningHitKind Kind)> _hits;
    private readonly IReadOnlyDictionary<int, Guid> _verifications;
    private readonly IReadOnlyDictionary<int, Guid> _decisions;
    private readonly IReadOnlyDictionary<int, int> _answeredBy;
    private readonly IReadOnlyDictionary<int, (Guid Id, MonitoringRule Rule)> _alerts;
    private readonly IReadOnlyDictionary<int, Guid> _arrangements;

    private ReviewReasonView(
        IReadOnlyDictionary<int, int> numbers,
        IReadOnlyDictionary<int, Guid> people,
        IReadOnlyDictionary<int, Guid> accounts,
        IReadOnlyDictionary<int, (Guid Id, ScreeningHitKind Kind)> hits,
        IReadOnlyDictionary<int, Guid> verifications,
        IReadOnlyDictionary<int, Guid> decisions,
        IReadOnlyDictionary<int, int> answeredBy,
        IReadOnlyDictionary<int, (Guid Id, MonitoringRule Rule)> alerts,
        IReadOnlyDictionary<int, Guid> arrangements)
    {
        _numbers = numbers;
        _people = people;
        _accounts = accounts;
        _hits = hits;
        _verifications = verifications;
        _decisions = decisions;
        _answeredBy = answeredBy;
        _alerts = alerts;
        _arrangements = arrangements;
    }

    public static async Task<ReviewReasonView> CreateAsync(
        IApplicationDbContext db,
        IReadOnlyCollection<DueDiligenceReviewReason> reasons,
        CancellationToken cancellationToken)
    {
        var submissionIds = reasons.Select(reason => reason.SubmissionId)
            .Concat(reasons.Where(reason => reason.ClosedBySubmissionId is not null).Select(reason => reason.ClosedBySubmissionId!.Value))
            .Distinct().ToList();
        var numbers = await db.DueDiligenceRecords.AsNoTracking()
            .SelectMany(record => record.Submissions)
            .Where(submission => submissionIds.Contains(submission.Id))
            .ToDictionaryAsync(submission => submission.Id, submission => submission.Number, cancellationToken);
        var userIds = reasons.Where(reason => reason.RaisedByUserId is not null).Select(reason => reason.RaisedByUserId!.Value)
            .Concat(reasons.Where(reason => reason.ClosedByUserId is not null).Select(reason => reason.ClosedByUserId!.Value))
            .Distinct().ToList();
        var people = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(user => userIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.PublicId, cancellationToken);
        var accountIds = Ids(reasons, reason => reason.NominatedBankAccountId);
        var accounts = await db.NominatedBankAccounts.AsNoTracking()
            .Where(account => accountIds.Contains(account.Id))
            .ToDictionaryAsync(account => account.Id, account => account.PublicId, cancellationToken);
        var hitIds = Ids(reasons, reason => reason.HitId);
        var hits = await db.ScreeningHits.AsNoTracking()
            .Where(hit => hitIds.Contains(hit.Id))
            .ToDictionaryAsync(hit => hit.Id, hit => (hit.PublicId, hit.Kind), cancellationToken);
        var verificationIds = Ids(reasons, reason => reason.VerificationId);
        var verifications = await db.IdentityVerifications.AsNoTracking()
            .Where(verification => verificationIds.Contains(verification.Id))
            .ToDictionaryAsync(verification => verification.Id, verification => verification.PublicId, cancellationToken);
        var decisionIds = Ids(reasons, reason => reason.ClosedByDecisionId);
        var decisions = await db.NoUpdateDecisions.AsNoTracking()
            .Where(decision => decisionIds.Contains(decision.Id))
            .ToDictionaryAsync(decision => decision.Id, decision => decision.PublicId, cancellationToken);
        // R37: the submitted submission that answers a reason.
        var reasonIds = reasons.Select(reason => reason.Id).ToList();
        var answeredBy = await db.DueDiligenceRecords.AsNoTracking()
            .SelectMany(record => record.Submissions)
            .Where(submission => submission.Status == DueDiligenceSubmissionStatus.Submitted)
            .SelectMany(submission => submission.Answers.Select(row => new { row.ReasonId, submission.Number }))
            .Where(row => reasonIds.Contains(row.ReasonId))
            .ToDictionaryAsync(row => row.ReasonId, row => row.Number, cancellationToken);
        var alertIds = Ids(reasons, reason => reason.AlertId);
        var alerts = await db.MonitoringAlerts.AsNoTracking()
            .Where(alert => alertIds.Contains(alert.Id))
            .ToDictionaryAsync(alert => alert.Id, alert => (alert.PublicId, alert.Rule), cancellationToken);
        var arrangementIds = Ids(reasons, reason => reason.RelianceArrangementId);
        var arrangements = await db.RelianceArrangements.AsNoTracking()
            .Where(arrangement => arrangementIds.Contains(arrangement.Id))
            .ToDictionaryAsync(arrangement => arrangement.Id, arrangement => arrangement.PublicId, cancellationToken);
        return new ReviewReasonView(
            numbers,
            people,
            accounts,
            hits.ToDictionary(pair => pair.Key, pair => (pair.Value.PublicId, pair.Value.Kind)),
            verifications,
            decisions,
            answeredBy,
            alerts.ToDictionary(pair => pair.Key, pair => (pair.Value.PublicId, pair.Value.Rule)),
            arrangements);
    }

    public ReviewReasonDto Item(DueDiligenceReviewReason reason) => new(
        reason.PublicId,
        reason.Kind.ToString(),
        reason.Status.ToString(),
        reason.RaisedAt,
        Person(reason.RaisedByUserId, reason.RaisedByName),
        reason.Note,
        _numbers[reason.SubmissionId],
        Detail(reason),
        _answeredBy.TryGetValue(reason.Id, out var answeredBy) ? answeredBy : null,
        Closed(reason));

    private object? Detail(DueDiligenceReviewReason reason) => reason.Kind switch
    {
        ReviewReasonKind.ScheduledReview => new ScheduledReviewDetailDto(reason.DueOn!.Value),
        ReviewReasonKind.TaxResidencyChanged =>
            new TaxResidencyDetailDto(reason.ResidencyFrom!.Value.ToString(), reason.ResidencyTo!.Value.ToString()),
        ReviewReasonKind.BankAccountName => new BankAccountNameDetailDto(_accounts[reason.NominatedBankAccountId!.Value]),
        ReviewReasonKind.ScreeningMatch =>
            new ScreeningMatchDetailDto(_hits[reason.HitId!.Value].Id, _hits[reason.HitId.Value].Kind.ToString()),
        ReviewReasonKind.EvidenceWithdrawn => new EvidenceWithdrawnDetailDto(_verifications[reason.VerificationId!.Value]),
        ReviewReasonKind.RiskRatingNotOnList => new RiskRatingNotOnListDetailDto(reason.RiskRatingName!),
        ReviewReasonKind.MonitoringAlert =>
            new MonitoringAlertDetailDto(_alerts[reason.AlertId!.Value].Id, _alerts[reason.AlertId.Value].Rule.ToString()),
        ReviewReasonKind.RelianceEnded => new RelianceEndedDetailDto(
            _verifications[reason.VerificationId!.Value], _arrangements[reason.RelianceArrangementId!.Value]),
        _ => null
    };

    private ReviewClosedDto? Closed(DueDiligenceReviewReason reason) =>
        reason.Status == ReviewReasonStatus.Closed
            ? new ReviewClosedDto(
                reason.ClosedHow!.Value.ToString(),
                Person(reason.ClosedByUserId, reason.ClosedByName)!,
                reason.ClosedAt!.Value,
                reason.ClosedBySubmissionId is { } submission ? _numbers[submission] : null,
                reason.ClosedByDecisionId is { } decision ? _decisions[decision] : null)
            : null;

    private ReviewPersonDto? Person(int? userId, string? name) =>
        userId is { } id && name is not null ? new ReviewPersonDto(_people.TryGetValue(id, out var publicId) ? publicId : null, name) : null;

    private static List<int> Ids(IEnumerable<DueDiligenceReviewReason> reasons, Func<DueDiligenceReviewReason, int?> id) =>
        reasons.Select(id).Where(value => value is not null).Select(value => value!.Value).Distinct().ToList();
}
