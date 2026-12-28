using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Units;

namespace MyWealthV2.Application.ManagedFunds.Updates;

/// <summary>Fund-update R45: the quarter ends of a fund that have come, the latest first, and what each one waits for.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundUpdateQuartersQuery(Guid FundId, int Page = 1, int PageSize = 20, Guid? TenantId = null) : IRequest<PagedList<FundUpdateQuarterDto>>;

public class GetFundUpdateQuartersQueryValidator : AbstractValidator<GetFundUpdateQuartersQuery>
{
    public GetFundUpdateQuartersQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetFundUpdateQuartersQueryHandler : IRequestHandler<GetFundUpdateQuartersQuery, PagedList<FundUpdateQuarterDto>>
{
    public Task<PagedList<FundUpdateQuarterDto>> Handle(GetFundUpdateQuartersQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

/// <summary>Fund-update R17, R45: the figures of a quarter end of a fund, as they are worked out now.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundUpdateFiguresQuery(Guid FundId, string QuarterEnd, Guid? TenantId = null) : IRequest<FundUpdateDto>;

public class GetFundUpdateFiguresQueryValidator : AbstractValidator<GetFundUpdateFiguresQuery>
{
    public GetFundUpdateFiguresQueryValidator(ICurrentUser currentUser)
    {
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetFundUpdateFiguresQueryHandler : IRequestHandler<GetFundUpdateFiguresQuery, FundUpdateDto>
{
    public Task<FundUpdateDto> Handle(GetFundUpdateFiguresQuery request, CancellationToken cancellationToken) => throw new NotImplementedException();
}
