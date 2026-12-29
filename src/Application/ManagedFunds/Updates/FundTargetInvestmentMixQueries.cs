using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Updates;

/// <summary>Fund-update R46: a target investment mix. <c>EffectiveFrom</c> is <c>null</c> on the first row of a fund.</summary>
public sealed record FundTargetInvestmentMixDto(
    Guid Id, DateOnly? EffectiveFrom, IReadOnlyList<TargetInvestmentMixRowDto> Rows, string State, string RowVersion)
{
    public static FundTargetInvestmentMixDto From(FundTargetInvestmentMix mix, DateOnly today) => new(
        mix.PublicId, mix.EffectiveFrom, TargetInvestmentMixRowDto.Of(mix), mix.IsInEffect(today) ? "InEffect" : "Pending",
        Convert.ToBase64String(mix.RowVersion ?? []));
}

/// <summary>Fund-update R7: the part of a target investment mix in one asset category, with its range (fund-limits R5) or two <c>null</c>s.</summary>
public sealed record TargetInvestmentMixRowDto(string Category, int Percent, int? Min, int? Max)
{
    /// <summary>In the order of the asset categories.</summary>
    public static IReadOnlyList<TargetInvestmentMixRowDto> Of(FundTargetInvestmentMix mix) =>
        [.. mix.Rows.OrderBy(row => row.Category).Select(row => new TargetInvestmentMixRowDto(row.Category.ToString(), row.Percent, row.Min, row.Max))];
}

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

public class GetFundTargetInvestmentMixesQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<GetFundTargetInvestmentMixesQuery, PagedList<FundTargetInvestmentMixDto>>
{
    public async Task<PagedList<FundTargetInvestmentMixDto>> Handle(GetFundTargetInvestmentMixesQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var query = FundTargetInvestmentMixReader.Of(db, fund.TenantId, fund.Id);

        // SQL Server sorts NULL first, which is the first row of the fund.
        var rows = await query.Include(row => row.Rows).OrderBy(row => row.EffectiveFrom)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .ToListAsync(cancellationToken);
        var today = UnitPricingSettingsRules.Today(time);
        return new PagedList<FundTargetInvestmentMixDto>
        {
            Items = [.. rows.Select(row => FundTargetInvestmentMixDto.From(row, today))],
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = await query.CountAsync(cancellationToken)
        };
    }
}

/// <summary>Fund-update R46: one target investment mix of the fund.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundTargetInvestmentMixByIdQuery(Guid FundId, Guid MixId, Guid? TenantId = null) : IRequest<FundTargetInvestmentMixDto>;

public class GetFundTargetInvestmentMixByIdQueryValidator : AbstractValidator<GetFundTargetInvestmentMixByIdQuery>
{
    public GetFundTargetInvestmentMixByIdQueryValidator(ICurrentUser currentUser) => this.RefuseTenant(query => query.TenantId, currentUser);
}

public class GetFundTargetInvestmentMixByIdQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<GetFundTargetInvestmentMixByIdQuery, FundTargetInvestmentMixDto>
{
    public async Task<FundTargetInvestmentMixDto> Handle(GetFundTargetInvestmentMixByIdQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var mix = await FundTargetInvestmentMixReader.Of(db, fund.TenantId, fund.Id).Include(row => row.Rows)
                      .SingleOrDefaultAsync(row => row.PublicId == request.MixId, cancellationToken)
                  ?? throw new NotFoundException("Target investment mix", request.MixId);
        return FundTargetInvestmentMixDto.From(mix, UnitPricingSettingsRules.Today(time));
    }
}

internal static class FundTargetInvestmentMixReader
{
    public static IQueryable<FundTargetInvestmentMix> Of(IApplicationDbContext db, int tenantId, int fundId) =>
        db.FundTargetInvestmentMixes.IgnoreQueryFilters().AsNoTracking().Where(row => row.TenantId == tenantId && row.ManagedFundId == fundId);

    /// <summary>R7: the target mix of a fund on <paramref name="day"/>; none for a fund with no row.</summary>
    public static async Task<FundTargetInvestmentMix?> OnAsync(
        IApplicationDbContext db, int tenantId, int fundId, DateOnly day, CancellationToken cancellationToken) =>
        FundTargetInvestmentMix.On(await Of(db, tenantId, fundId).Include(row => row.Rows).ToListAsync(cancellationToken), day);

    /// <summary>R46: the target mix of <paramref name="today"/> of each fund that has one.</summary>
    public static async Task<IReadOnlyDictionary<int, IReadOnlyList<TargetInvestmentMixRowDto>>> OfFundsAsync(
        IApplicationDbContext db, IReadOnlyCollection<int> fundIds, DateOnly today, CancellationToken cancellationToken) =>
        (await db.FundTargetInvestmentMixes.AsNoTracking().Include(row => row.Rows)
            .Where(row => fundIds.Contains(row.ManagedFundId))
            .ToListAsync(cancellationToken))
        .GroupBy(row => row.ManagedFundId)
        .Select(rows => (FundId: rows.Key, Mix: FundTargetInvestmentMix.On(rows, today)))
        .Where(row => row.Mix is not null)
        .ToDictionary(row => row.FundId, row => TargetInvestmentMixRowDto.Of(row.Mix!));
}
