using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-review R37: a no-update decision. <see cref="Note"/> is left out for a caller who does not hold
/// <c>due-diligence.approve</c>.</summary>
public sealed record NoUpdateDecisionDto(
    Guid Id,
    ReviewPersonDto By,
    DateTimeOffset At,
    int Submission,
    IReadOnlyList<Guid> Reasons,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Note);

/// <summary>Due-diligence-review R37: <c>GET …/due-diligence/review/decisions</c>, newest first.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
public sealed record GetNoUpdateDecisionsQuery(Guid CustomerId, int Page = 1, int PageSize = 20)
    : IRequest<PagedList<NoUpdateDecisionDto>>;

public class GetNoUpdateDecisionsQueryValidator : AbstractValidator<GetNoUpdateDecisionsQuery>
{
    public GetNoUpdateDecisionsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}

public class GetNoUpdateDecisionsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetNoUpdateDecisionsQuery, PagedList<NoUpdateDecisionDto>>
{
    public async Task<PagedList<NoUpdateDecisionDto>> Handle(GetNoUpdateDecisionsQuery request, CancellationToken cancellationToken)
    {
        var customer = await DueDiligenceReader.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var recordId = await ReviewReader.RecordIdAsync(db, customer.Id, cancellationToken);
        var query = db.NoUpdateDecisions.AsNoTracking().Where(decision => decision.RecordId == recordId);
        var total = await query.CountAsync(cancellationToken);
        var decisions = await query
            .OrderByDescending(decision => decision.DecidedAt).ThenByDescending(decision => decision.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(decision => new
            {
                decision.Id,
                decision.PublicId,
                decision.DecidedByUserId,
                decision.DecidedByName,
                decision.DecidedAt,
                decision.Note,
                Number = db.DueDiligenceRecords.SelectMany(record => record.Submissions)
                    .Where(submission => submission.Id == decision.SubmissionId)
                    .Select(submission => submission.Number)
                    .Single(),
                By = db.Users.IgnoreQueryFilters().Where(user => user.Id == decision.DecidedByUserId)
                    .Select(user => (Guid?)user.PublicId).SingleOrDefault()
            })
            .ToListAsync(cancellationToken);

        // R37, R38: the reasons each closed that the caller may read.
        var decisionIds = decisions.Select(decision => decision.Id).ToList();
        var kinds = ReviewReasonAccess.Readable(currentUser);
        var reasons = (await db.DueDiligenceReviewReasons.AsNoTracking()
                .Where(reason => reason.ClosedByDecisionId != null && decisionIds.Contains(reason.ClosedByDecisionId.Value)
                                 && kinds.Contains(reason.Kind))
                .OrderBy(reason => reason.RaisedAt).ThenBy(reason => reason.Id)
                .Select(reason => new { Decision = reason.ClosedByDecisionId!.Value, reason.PublicId })
                .ToListAsync(cancellationToken))
            .ToLookup(reason => reason.Decision, reason => reason.PublicId);
        var readsNote = DueDiligenceReader.ReadsRating(currentUser);
        return new PagedList<NoUpdateDecisionDto>
        {
            Items = decisions
                .Select(decision => new NoUpdateDecisionDto(
                    decision.PublicId,
                    new ReviewPersonDto(decision.By, decision.DecidedByName),
                    decision.DecidedAt,
                    decision.Number,
                    reasons[decision.Id].ToList(),
                    readsNote ? decision.Note : null))
                .ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = total
        };
    }
}
