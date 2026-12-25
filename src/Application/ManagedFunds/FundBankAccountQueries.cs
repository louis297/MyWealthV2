using MyWealthV2.Application.ClientMoneyAccounts;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.ManagedFunds;

/// <summary>Managed funds R17: the bank accounts of one fund, sorted by currency, then active first, then newest first.</summary>
[Authorize(Policy = Policies.TenantsManage)]
public record GetFundBankAccountsQuery(Guid TenantId, Guid FundId, int Page = 1, int PageSize = 20, string? EnabledOnly = null)
    : IRequest<PagedList<ClientMoneyAccountDto>>;

public class GetFundBankAccountsQueryValidator : AbstractValidator<GetFundBankAccountsQuery>;

public class GetFundBankAccountsQueryHandler : IRequestHandler<GetFundBankAccountsQuery, PagedList<ClientMoneyAccountDto>>
{
    public Task<PagedList<ClientMoneyAccountDto>> Handle(GetFundBankAccountsQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(new PagedList<ClientMoneyAccountDto> { Items = [], Page = request.Page, PageSize = request.PageSize, TotalCount = 0 });
}

[Authorize(Policy = Policies.TenantsManage)]
public record GetFundBankAccountByIdQuery(Guid TenantId, Guid FundId, Guid Id) : IRequest<ClientMoneyAccountDto>;

public class GetFundBankAccountByIdQueryHandler : IRequestHandler<GetFundBankAccountByIdQuery, ClientMoneyAccountDto>
{
    public Task<ClientMoneyAccountDto> Handle(GetFundBankAccountByIdQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
