using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-review R36, R38: <c>GET …/due-diligence/review/reasons</c>, every reason of the record that the
/// caller may read, newest first. <see cref="Status"/> is <c>Open</c>, <c>Closed</c> or null for both.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
public sealed record GetCustomerReviewReasonsQuery(Guid CustomerId, string? Status = null, int Page = 1, int PageSize = 20)
    : IRequest<PagedList<ReviewReasonDto>>;

public class GetCustomerReviewReasonsQueryHandler : IRequestHandler<GetCustomerReviewReasonsQuery, PagedList<ReviewReasonDto>>
{
    public Task<PagedList<ReviewReasonDto>> Handle(GetCustomerReviewReasonsQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
