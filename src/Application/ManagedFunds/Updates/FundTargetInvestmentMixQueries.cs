using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Units;

namespace MyWealthV2.Application.ManagedFunds.Updates;

/// <summary>Fund-update R46: a target investment mix. <c>EffectiveFrom</c> is <c>null</c> on the first row of a fund.</summary>
public sealed record FundTargetInvestmentMixDto(
    Guid Id, DateOnly? EffectiveFrom, IReadOnlyList<TargetInvestmentMixRowDto> Rows, string State, string RowVersion);

/// <summary>Fund-update R7: the part of a target investment mix in one asset category.</summary>
public sealed record TargetInvestmentMixRowDto(string Category, int Percent);

public sealed record CreatedFundTargetInvestmentMixDto(Guid Id);

/// <summary>Fund-update R46: every target investment mix of the fund, the first row first, then by its first day.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundTargetInvestmentMixesQuery(Guid FundId, int Page = 1, int PageSize = 20, Guid? TenantId = null)
    : IRequest<PagedList<FundTargetInvestmentMixDto>>;

public class GetFundTargetInvestmentMixesQueryValidator : AbstractValidator<GetFundTargetInvestmentMixesQuery>
{
    public GetFundTargetInvestmentMixesQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetFundTargetInvestmentMixesQueryHandler
    : IRequestHandler<GetFundTargetInvestmentMixesQuery, PagedList<FundTargetInvestmentMixDto>>
{
    public Task<PagedList<FundTargetInvestmentMixDto>> Handle(GetFundTargetInvestmentMixesQuery request, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }
}

/// <summary>Fund-update R46: one target investment mix of the fund.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundTargetInvestmentMixByIdQuery(Guid FundId, Guid MixId, Guid? TenantId = null) : IRequest<FundTargetInvestmentMixDto>;

public class GetFundTargetInvestmentMixByIdQueryValidator : AbstractValidator<GetFundTargetInvestmentMixByIdQuery>
{
    public GetFundTargetInvestmentMixByIdQueryValidator(ICurrentUser currentUser) => this.RefuseTenant(query => query.TenantId, currentUser);
}

public class GetFundTargetInvestmentMixByIdQueryHandler
    : IRequestHandler<GetFundTargetInvestmentMixByIdQuery, FundTargetInvestmentMixDto>
{
    public Task<FundTargetInvestmentMixDto> Handle(GetFundTargetInvestmentMixByIdQuery request, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }
}
