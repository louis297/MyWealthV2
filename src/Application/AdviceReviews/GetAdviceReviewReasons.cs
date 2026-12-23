using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Application.Users;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AdviceReviews;

/// <summary>Advice-review R40: <c>GET /advice-review-reasons</c>, the reasons of the Customers in the caller's scope, the one
/// raised first at the top. <see cref="Status"/> and <see cref="Kind"/> are comma-separated names, or null for all. A
/// <see cref="CustomerId"/> outside the scope gives an empty list.</summary>
[Authorize(Policy = Policies.AdviceRead)]
public sealed record GetAdviceReviewReasonsQuery(
    string? Status = null, string? Kind = null, Guid? CustomerId = null, int Page = 1, int PageSize = 20)
    : IRequest<PagedList<AdviceReviewReasonOfFirmDto>>;

public class GetAdviceReviewReasonsQueryValidator : AbstractValidator<GetAdviceReviewReasonsQuery>
{
    public const string StatusMessage = "Status must name one or more of Open and Closed, comma-separated.";

    public const string KindMessage =
        "Kind must name one or more of ScheduledReview, FactFindChanged, RiskProfileChanged, RiskProfileAge, AssessmentWithdrawn, SuitedProfilesChanged, PortfolioWeightsChanged, AssignedWithoutAdvice, AdviceNotInForce and RaisedByPerson, comma-separated.";

    public GetAdviceReviewReasonsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.Status)
            .Must(status => ScreeningHitFilters.Names<AdviceReviewReasonStatus>(status) is not null)
            .WithMessage(StatusMessage);
        RuleFor(query => query.Kind)
            .Must(kind => ScreeningHitFilters.Names<AdviceReviewReasonKind>(kind) is not null)
            .WithMessage(KindMessage);
    }
}

public class GetAdviceReviewReasonsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetAdviceReviewReasonsQuery, PagedList<AdviceReviewReasonOfFirmDto>>
{
    public async Task<PagedList<AdviceReviewReasonOfFirmDto>> Handle(
        GetAdviceReviewReasonsQuery request, CancellationToken cancellationToken)
    {
        // The validator refused every unknown name.
        var statuses = ScreeningHitFilters.Names<AdviceReviewReasonStatus>(request.Status)!;
        var kinds = ScreeningHitFilters.Names<AdviceReviewReasonKind>(request.Kind)!;
        var adviserId = CustomerScope.AssignedAdviserInternalId(currentUser);
        var query = db.AdviceReviewReasons.AsNoTracking()
            .Where(reason => reason.TenantId == currentUser.TenantId
                             && statuses.Contains(reason.Status)
                             && kinds.Contains(reason.Kind)
                             && db.Users.Any(user => user.Id == reason.CustomerId
                                                     && (adviserId == null || user.AdviserId == adviserId)
                                                     && (request.CustomerId == null || user.PublicId == request.CustomerId)));
        var total = await query.CountAsync(cancellationToken);
        var reasons = await query
            .OrderBy(reason => reason.RaisedAt).ThenBy(reason => reason.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);
        var customerIds = reasons.Select(reason => reason.CustomerId).Distinct().ToList();
        var customers = await db.Users.AsNoTracking()
            .Where(user => customerIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => new PersonRefDto(user.PublicId, user.Name), cancellationToken);
        var view = await AdviceReviewReasonView.CreateAsync(db, reasons, cancellationToken);
        return new PagedList<AdviceReviewReasonOfFirmDto>
        {
            Items = reasons
                .Select(reason => new AdviceReviewReasonOfFirmDto(view.Item(reason), customers[reason.CustomerId]))
                .ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = total
        };
    }
}
