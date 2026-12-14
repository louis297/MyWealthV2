using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-screening R1, R44: <c>GET /screening-hits</c>, the hits of the caller's Tenant, the one seen
/// first at the top. <see cref="Status"/> and <see cref="Kind"/> are comma-separated names, or null for all.</summary>
[Authorize(Policy = Policies.DueDiligenceScreen)]
public sealed record GetScreeningHitsQuery(string? Status = null, string? Kind = null, int Page = 1, int PageSize = 20)
    : IRequest<PagedList<ScreeningHitDto>>;

public class GetScreeningHitsQueryHandler : IRequestHandler<GetScreeningHitsQuery, PagedList<ScreeningHitDto>>
{
    public Task<PagedList<ScreeningHitDto>> Handle(GetScreeningHitsQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
