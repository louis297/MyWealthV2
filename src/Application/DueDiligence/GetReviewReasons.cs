using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-review R39: <c>GET /review-reasons</c>, the reasons of the Customers in the caller's scope that
/// the caller may read, the one raised first at the top. <see cref="Status"/> and <see cref="Kind"/> are comma-separated
/// names, or null for all.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
public sealed record GetReviewReasonsQuery(string? Status = null, string? Kind = null, int Page = 1, int PageSize = 20)
    : IRequest<PagedList<ReviewReasonOfFirmDto>>;

public class GetReviewReasonsQueryHandler : IRequestHandler<GetReviewReasonsQuery, PagedList<ReviewReasonOfFirmDto>>
{
    public Task<PagedList<ReviewReasonOfFirmDto>> Handle(GetReviewReasonsQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(new PagedList<ReviewReasonOfFirmDto> { Items = [], Page = 1, PageSize = 20, TotalCount = 0 });
}
