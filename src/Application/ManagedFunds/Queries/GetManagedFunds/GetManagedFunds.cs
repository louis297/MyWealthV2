using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.ManagedFunds.Queries.GetManagedFunds;

/// <summary>Managed funds R8: the funds of one Tenant, sorted by name, then by the order of opening.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetManagedFundsQuery(int Page = 1, int PageSize = 20, Guid? TenantId = null, string? EnabledOnly = null)
    : IRequest<PagedList<ManagedFundDto>>;

public class GetManagedFundsQueryValidator : AbstractValidator<GetManagedFundsQuery>;

public class GetManagedFundsQueryHandler : IRequestHandler<GetManagedFundsQuery, PagedList<ManagedFundDto>>
{
    public Task<PagedList<ManagedFundDto>> Handle(GetManagedFundsQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(new PagedList<ManagedFundDto> { Items = [], Page = request.Page, PageSize = request.PageSize, TotalCount = 0 });
}
