using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Units;

namespace MyWealthV2.Application.ManagedFunds.PricingErrors;

/// <summary>Fund-pricing-errors R7: the price checks of the days from <see cref="From"/> to <see cref="To"/>.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetUnitPriceChecksQuery(Guid FundId, string? From = null, string? To = null, Guid? TenantId = null) : IRequest<UnitPriceChecksDto>;

public class GetUnitPriceChecksQueryValidator : AbstractValidator<GetUnitPriceChecksQuery>
{
    public GetUnitPriceChecksQueryValidator(ICurrentUser currentUser)
    {
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetUnitPriceChecksQueryHandler : IRequestHandler<GetUnitPriceChecksQuery, UnitPriceChecksDto>
{
    public Task<UnitPriceChecksDto> Handle(GetUnitPriceChecksQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(new UnitPriceChecksDto([]));
}

/// <summary>Fund-pricing-errors R7: the price check of one day, with its lines.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetUnitPriceCheckByDateQuery(Guid FundId, string? Date, Guid? TenantId = null) : IRequest<UnitPriceCheckDetailDto>;

public class GetUnitPriceCheckByDateQueryValidator : AbstractValidator<GetUnitPriceCheckByDateQuery>
{
    public GetUnitPriceCheckByDateQueryValidator(ICurrentUser currentUser)
    {
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetUnitPriceCheckByDateQueryHandler : IRequestHandler<GetUnitPriceCheckByDateQuery, UnitPriceCheckDetailDto>
{
    public Task<UnitPriceCheckDetailDto> Handle(GetUnitPriceCheckByDateQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
