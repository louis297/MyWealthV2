using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.PeriodClose;

/// <summary>Period-close R30: the close date changes of the caller's Tenant, newest first.</summary>
[Authorize(Policy = Policies.PeriodCloseManage)]
public sealed record GetCloseDateChangesQuery(int Page = 1, int PageSize = 20, Guid? TenantId = null)
    : IRequest<PagedList<CloseDateChangeDto>>;

/// <summary>Period-close R30: one close date change of the caller's Tenant.</summary>
[Authorize(Policy = Policies.PeriodCloseManage)]
public sealed record GetCloseDateChangeByIdQuery(Guid Id) : IRequest<CloseDateChangeDto>;

public class GetCloseDateChangesQueryHandler
    : IRequestHandler<GetCloseDateChangesQuery, PagedList<CloseDateChangeDto>>
{
    public Task<PagedList<CloseDateChangeDto>> Handle(GetCloseDateChangesQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(new PagedList<CloseDateChangeDto> { Items = [], Page = request.Page, PageSize = request.PageSize, TotalCount = 0 });
}

public class GetCloseDateChangeByIdQueryHandler
    : IRequestHandler<GetCloseDateChangeByIdQuery, CloseDateChangeDto>
{
    public Task<CloseDateChangeDto> Handle(GetCloseDateChangeByIdQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(new CloseDateChangeDto(Guid.Empty, string.Empty, null, null, null, new PersonRefDto(Guid.Empty, string.Empty), default));
}
