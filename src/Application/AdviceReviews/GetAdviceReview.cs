using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AdviceReviews;

/// <summary>Advice-review R8, R37: <c>GET /users/customers/{customerId}/advice-review</c>. A Customer with nothing gets an
/// empty item: a 404 means that the caller cannot see the Customer.</summary>
[Authorize(Policy = Policies.AdviceRead)]
public sealed record GetAdviceReviewQuery(Guid CustomerId) : IRequest<AdviceReviewDto>;

public class GetAdviceReviewQueryHandler
    : IRequestHandler<GetAdviceReviewQuery, AdviceReviewDto>
{
    public Task<AdviceReviewDto> Handle(GetAdviceReviewQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
