using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AdviceReviews;

/// <summary>Advice-review R8, R37: <c>GET /users/customers/{customerId}/advice-review</c>. A Customer with nothing gets an
/// empty item: a 404 means that the caller cannot see the Customer.</summary>
[Authorize(Policy = Policies.AdviceRead)]
public sealed record GetAdviceReviewQuery(Guid CustomerId) : IRequest<AdviceReviewDto>;

public class GetAdviceReviewQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetAdviceReviewQuery, AdviceReviewDto>
{
    public async Task<AdviceReviewDto> Handle(GetAdviceReviewQuery request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var open = await db.AdviceReviewReasons.AsNoTracking()
            .Where(reason => reason.CustomerId == customer.Id && reason.Status == AdviceReviewReasonStatus.Open)
            .OrderBy(reason => reason.RaisedAt).ThenBy(reason => reason.Id)
            .ToListAsync(cancellationToken);
        var view = await AdviceReviewReasonView.CreateAsync(db, open, cancellationToken);
        return new AdviceReviewDto(
            open.Count > 0,
            open.FirstOrDefault()?.RaisedAt,
            null,
            null,
            open.Select(view.Item).ToList(),
            [],
            null);
    }
}
