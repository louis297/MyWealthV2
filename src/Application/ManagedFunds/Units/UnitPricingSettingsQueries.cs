using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Units;

/// <summary>Fund-units R46, fund-dealing R4, fund-pricing-errors R4: a row of pricing settings. <c>EffectiveFrom</c> is <c>null</c> on the first row.</summary>
public sealed record UnitPricingSettingsDto(
    Guid Id,
    DateOnly? EffectiveFrom,
    IReadOnlyList<string> PricingWeekdays,
    int PriceDecimals,
    int UnitDecimals,
    decimal PriceMoveLimitPercent,
    string CutOffTime,
    decimal MinimumApplicationAmount,
    decimal MinimumHoldingUnits,
    decimal PricingErrorThresholdPercent,
    decimal MinimumCompensationAmount,
    string State,
    string RowVersion)
{
    public static UnitPricingSettingsDto From(UnitPricingSettings row, DateOnly today) => new(
        row.PublicId,
        row.EffectiveFrom,
        row.PricingWeekdays.Days.Select(day => day.ToString()).ToList(),
        row.PriceDecimals,
        row.UnitDecimals,
        row.PriceMoveLimitPercent,
        UnitPricingTermsInput.Text(row.CutOffTime),
        row.MinimumApplicationAmount,
        row.MinimumHoldingUnits,
        row.PricingErrorThresholdPercent,
        row.MinimumCompensationAmount,
        row.IsInEffect(today) ? "InEffect" : "Pending",
        Convert.ToBase64String(row.RowVersion ?? []));
}

public sealed record CreatedUnitPricingSettingsDto(Guid Id);

/// <summary>Fund-units R46: every row of the fund, the first row first, then by its first day.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetUnitPricingSettingsQuery(Guid FundId, int Page = 1, int PageSize = 20, Guid? TenantId = null)
    : IRequest<PagedList<UnitPricingSettingsDto>>;

public class GetUnitPricingSettingsQueryValidator : AbstractValidator<GetUnitPricingSettingsQuery>
{
    public GetUnitPricingSettingsQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetUnitPricingSettingsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<GetUnitPricingSettingsQuery, PagedList<UnitPricingSettingsDto>>
{
    public async Task<PagedList<UnitPricingSettingsDto>> Handle(GetUnitPricingSettingsQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var query = db.UnitPricingSettings.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.ManagedFundId == fund.Id && row.TenantId == fund.TenantId);
        var totalCount = await query.CountAsync(cancellationToken);

        // SQL Server sorts NULL first, which is the first row of the fund.
        var rows = await query.OrderBy(row => row.EffectiveFrom)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .ToListAsync(cancellationToken);
        var today = UnitPricingSettingsRules.Today(time);
        return new PagedList<UnitPricingSettingsDto>
        {
            Items = rows.Select(row => UnitPricingSettingsDto.From(row, today)).ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }
}

/// <summary>Fund-units R46: one row of the fund.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetUnitPricingSettingsByIdQuery(Guid FundId, Guid SettingsId, Guid? TenantId = null) : IRequest<UnitPricingSettingsDto>;

public class GetUnitPricingSettingsByIdQueryValidator : AbstractValidator<GetUnitPricingSettingsByIdQuery>
{
    public GetUnitPricingSettingsByIdQueryValidator(ICurrentUser currentUser) =>
        this.RefuseTenant(query => query.TenantId, currentUser);
}

public class GetUnitPricingSettingsByIdQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<GetUnitPricingSettingsByIdQuery, UnitPricingSettingsDto>
{
    public async Task<UnitPricingSettingsDto> Handle(GetUnitPricingSettingsByIdQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var row = await db.UnitPricingSettings.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(
                      item => item.ManagedFundId == fund.Id && item.TenantId == fund.TenantId && item.PublicId == request.SettingsId,
                      cancellationToken)
                  ?? throw new NotFoundException("Unit pricing settings", request.SettingsId);
        return UnitPricingSettingsDto.From(row, UnitPricingSettingsRules.Today(time));
    }
}
