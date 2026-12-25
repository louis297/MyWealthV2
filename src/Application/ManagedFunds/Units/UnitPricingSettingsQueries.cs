using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Units;

/// <summary>Fund-units R46: a row of pricing settings. <c>EffectiveFrom</c> is <c>null</c> on the first row.</summary>
public sealed record UnitPricingSettingsDto(
    Guid Id,
    DateOnly? EffectiveFrom,
    IReadOnlyList<string> PricingWeekdays,
    int PriceDecimals,
    int UnitDecimals,
    decimal PriceMoveLimitPercent,
    string State,
    string RowVersion);

public sealed record CreatedUnitPricingSettingsDto(Guid Id);

/// <summary>Fund-units R46: every row of the fund, the first row first, then by its first day.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetUnitPricingSettingsQuery(Guid FundId, int Page = 1, int PageSize = 20) : IRequest<PagedList<UnitPricingSettingsDto>>;

public class GetUnitPricingSettingsQueryValidator : AbstractValidator<GetUnitPricingSettingsQuery>
{
    public GetUnitPricingSettingsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}

public class GetUnitPricingSettingsQueryHandler : IRequestHandler<GetUnitPricingSettingsQuery, PagedList<UnitPricingSettingsDto>>
{
    public Task<PagedList<UnitPricingSettingsDto>> Handle(GetUnitPricingSettingsQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

/// <summary>Fund-units R46: one row of the fund.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetUnitPricingSettingsByIdQuery(Guid FundId, Guid SettingsId) : IRequest<UnitPricingSettingsDto>;

public class GetUnitPricingSettingsByIdQueryHandler : IRequestHandler<GetUnitPricingSettingsByIdQuery, UnitPricingSettingsDto>
{
    public Task<UnitPricingSettingsDto> Handle(GetUnitPricingSettingsByIdQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
