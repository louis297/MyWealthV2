using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Charges;

/// <summary>Fund-charges R36: a management fee rate of a fund. <c>State</c> is <c>InEffect</c> or <c>Pending</c>.</summary>
public sealed record ManagementFeeRateDto(Guid Id, DateOnly EffectiveFrom, decimal RatePercent, string State, string RowVersion)
{
    public static ManagementFeeRateDto From(ManagementFeeRate row, DateOnly today) => new(
        row.PublicId, row.EffectiveFrom, row.RatePercent, row.IsInEffect(today) ? "InEffect" : "Pending",
        Convert.ToBase64String(row.RowVersion ?? []));
}

public sealed record CreatedManagementFeeRateDto(Guid Id);

/// <summary>Fund-charges R36: every rate of the fund, by its first day.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetManagementFeeRatesQuery(Guid FundId, int Page = 1, int PageSize = 20, Guid? TenantId = null)
    : IRequest<PagedList<ManagementFeeRateDto>>;

public class GetManagementFeeRatesQueryValidator : AbstractValidator<GetManagementFeeRatesQuery>
{
    public GetManagementFeeRatesQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetManagementFeeRatesQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<GetManagementFeeRatesQuery, PagedList<ManagementFeeRateDto>>
{
    public async Task<PagedList<ManagementFeeRateDto>> Handle(GetManagementFeeRatesQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var query = ManagementFeeRateReader.Of(db, fund);
        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query.OrderBy(row => row.EffectiveFrom)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .ToListAsync(cancellationToken);
        var today = UnitPricingSettingsRules.Today(time);
        return new PagedList<ManagementFeeRateDto>
        {
            Items = rows.Select(row => ManagementFeeRateDto.From(row, today)).ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }
}

/// <summary>Fund-charges R36: one rate of the fund.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetManagementFeeRateByIdQuery(Guid FundId, Guid RateId, Guid? TenantId = null) : IRequest<ManagementFeeRateDto>;

public class GetManagementFeeRateByIdQueryValidator : AbstractValidator<GetManagementFeeRateByIdQuery>
{
    public GetManagementFeeRateByIdQueryValidator(ICurrentUser currentUser) =>
        this.RefuseTenant(query => query.TenantId, currentUser);
}

public class GetManagementFeeRateByIdQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<GetManagementFeeRateByIdQuery, ManagementFeeRateDto>
{
    public async Task<ManagementFeeRateDto> Handle(GetManagementFeeRateByIdQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var row = await ManagementFeeRateReader.Of(db, fund).SingleOrDefaultAsync(rate => rate.PublicId == request.RateId, cancellationToken)
                  ?? throw new NotFoundException("Management fee rate", request.RateId);
        return ManagementFeeRateDto.From(row, UnitPricingSettingsRules.Today(time));
    }
}

internal static class ManagementFeeRateReader
{
    public static IQueryable<ManagementFeeRate> Of(IApplicationDbContext db, ManagedFund fund) =>
        db.ManagementFeeRates.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id);
}
