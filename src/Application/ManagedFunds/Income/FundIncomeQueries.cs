using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Units;

namespace MyWealthV2.Application.ManagedFunds.Income;

/// <summary>Fund-income R29: the fund incomes of one managed fund, newest day first.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundIncomesQuery(
    Guid FundId,
    int Page = 1,
    int PageSize = 20,
    string? From = null,
    string? To = null,
    string? TaxYear = null,
    string? Complete = null,
    Guid? TenantId = null) : IRequest<PagedList<FundIncomeSummaryDto>>;

public class GetFundIncomesQueryValidator : AbstractValidator<GetFundIncomesQuery>
{
    public GetFundIncomesQueryValidator(ICurrentUser currentUser)
    {
        this.RefuseTenant(query => query.TenantId, currentUser);
    }

}

public class GetFundIncomesQueryHandler
    : IRequestHandler<GetFundIncomesQuery, PagedList<FundIncomeSummaryDto>>
{
    public Task<PagedList<FundIncomeSummaryDto>> Handle(GetFundIncomesQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

/// <summary>Fund-income R30: the fund income of one managed fund and one day, with its lines.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundIncomeByDateQuery(Guid FundId, string? Date, Guid? TenantId = null) : IRequest<FundIncomeDto>;

public class GetFundIncomeByDateQueryValidator : AbstractValidator<GetFundIncomeByDateQuery>
{
    public GetFundIncomeByDateQueryValidator(ICurrentUser currentUser)
    {
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetFundIncomeByDateQueryHandler
    : IRequestHandler<GetFundIncomeByDateQuery, FundIncomeDto>
{
    public Task<FundIncomeDto> Handle(GetFundIncomeByDateQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
