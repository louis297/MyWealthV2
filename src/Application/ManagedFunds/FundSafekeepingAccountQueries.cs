using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.SafekeepingAccounts;

namespace MyWealthV2.Application.ManagedFunds;

/// <summary>Managed funds R18: the safekeeping accounts of one fund, sorted by currency, then active first, then newest first.</summary>
[Authorize(Policy = Policies.TenantsManage)]
public record GetFundSafekeepingAccountsQuery(Guid TenantId, Guid FundId, int Page = 1, int PageSize = 20)
    : IRequest<PagedList<SafekeepingAccountDto>>;

public class GetFundSafekeepingAccountsQueryValidator : AbstractValidator<GetFundSafekeepingAccountsQuery>;

public class GetFundSafekeepingAccountsQueryHandler : IRequestHandler<GetFundSafekeepingAccountsQuery, PagedList<SafekeepingAccountDto>>
{
    public Task<PagedList<SafekeepingAccountDto>> Handle(GetFundSafekeepingAccountsQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(new PagedList<SafekeepingAccountDto> { Items = [], Page = request.Page, PageSize = request.PageSize, TotalCount = 0 });
}

[Authorize(Policy = Policies.TenantsManage)]
public record GetFundSafekeepingAccountByIdQuery(Guid TenantId, Guid FundId, Guid Id) : IRequest<SafekeepingAccountDto>;

public class GetFundSafekeepingAccountByIdQueryHandler : IRequestHandler<GetFundSafekeepingAccountByIdQuery, SafekeepingAccountDto>
{
    public Task<SafekeepingAccountDto> Handle(GetFundSafekeepingAccountByIdQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
