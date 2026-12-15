using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-review R35: <c>GET /users/customers/{customerId}/due-diligence/review</c>.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
public sealed record GetDueDiligenceReviewQuery(Guid CustomerId) : IRequest<DueDiligenceReviewDto>;

public class GetDueDiligenceReviewQueryHandler : IRequestHandler<GetDueDiligenceReviewQuery, DueDiligenceReviewDto>
{
    public Task<DueDiligenceReviewDto> Handle(GetDueDiligenceReviewQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(new DueDiligenceReviewDto(null, false, null, null, null, [], []));
}
