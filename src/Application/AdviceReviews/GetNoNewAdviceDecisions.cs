using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users;

namespace MyWealthV2.Application.AdviceReviews;

/// <summary>Advice-review R39: a no-new-advice decision, with the ids of the reasons it closed and what it kept (R31).</summary>
public sealed record NoNewAdviceDecisionDto(
    Guid Id,
    PersonRefDto By,
    DateTimeOffset At,
    string Note,
    IReadOnlyList<Guid> Reasons,
    int? FactFindVersion,
    Guid? Assessment);

/// <summary>Advice-review R39: <c>GET …/advice-review/decisions</c>, the newest first.</summary>
[Authorize(Policy = Policies.AdviceRead)]
public sealed record GetNoNewAdviceDecisionsQuery(Guid CustomerId, int Page = 1, int PageSize = 20)
    : IRequest<PagedList<NoNewAdviceDecisionDto>>;

public class GetNoNewAdviceDecisionsQueryValidator : AbstractValidator<GetNoNewAdviceDecisionsQuery>
{
    public GetNoNewAdviceDecisionsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}

public class GetNoNewAdviceDecisionsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetNoNewAdviceDecisionsQuery, PagedList<NoNewAdviceDecisionDto>>
{
    public async Task<PagedList<NoNewAdviceDecisionDto>> Handle(
        GetNoNewAdviceDecisionsQuery request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var query = db.AdviceReviewDecisions.AsNoTracking().Where(decision => decision.CustomerId == customer.Id);
        var total = await query.CountAsync(cancellationToken);
        var decisions = await query
            .OrderByDescending(decision => decision.DecidedAt).ThenByDescending(decision => decision.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(decision => new
            {
                decision.Id,
                decision.PublicId,
                decision.DecidedByName,
                decision.DecidedAt,
                decision.Note,
                By = db.Users.IgnoreQueryFilters().Where(user => user.Id == decision.DecidedByUserId)
                    .Select(user => user.PublicId).Single(),
                Version = db.FactFinds.SelectMany(row => row.Versions)
                    .Where(version => version.Id == decision.FactFindVersionId)
                    .Select(version => (int?)version.Number).SingleOrDefault(),
                Assessment = db.RiskProfileAssessments.Where(row => row.Id == decision.AssessmentId)
                    .Select(row => (Guid?)row.PublicId).SingleOrDefault()
            })
            .ToListAsync(cancellationToken);
        var ids = decisions.Select(decision => decision.Id).ToList();
        var reasons = (await db.AdviceReviewReasons.AsNoTracking()
                .Where(reason => reason.ClosedByDecisionId != null && ids.Contains(reason.ClosedByDecisionId.Value))
                .OrderBy(reason => reason.RaisedAt).ThenBy(reason => reason.Id)
                .Select(reason => new { Decision = reason.ClosedByDecisionId!.Value, reason.PublicId })
                .ToListAsync(cancellationToken))
            .ToLookup(reason => reason.Decision, reason => reason.PublicId);
        return new PagedList<NoNewAdviceDecisionDto>
        {
            Items = decisions
                .Select(decision => new NoNewAdviceDecisionDto(
                    decision.PublicId,
                    new PersonRefDto(decision.By, decision.DecidedByName),
                    decision.DecidedAt,
                    decision.Note,
                    reasons[decision.Id].ToList(),
                    decision.Version,
                    decision.Assessment))
                .ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = total
        };
    }
}
