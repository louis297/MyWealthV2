using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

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

public class GetNoNewAdviceDecisionsQueryHandler : IRequestHandler<GetNoNewAdviceDecisionsQuery, PagedList<NoNewAdviceDecisionDto>>
{
    public Task<PagedList<NoNewAdviceDecisionDto>> Handle(GetNoNewAdviceDecisionsQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
