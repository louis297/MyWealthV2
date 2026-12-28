using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Updates;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Dealing;

/// <summary>Fund-dealing R43: what a person who deals in a fund reads of it. The next pricing day and its cut-off are what an
/// instruction entered now would get, and the three dealing settings are those of that day. The latest fund update is the latest quarter
/// end whose fund update is released (fund-update R42).</summary>
public sealed record DealingFundDto(
    Guid ManagedFundId,
    string Name,
    string BaseCurrency,
    Guid InstrumentId,
    string Symbol,
    UnitPriceOfDayDto? LastPrice,
    DateOnly? HeldDate,
    DateOnly NextPricingDay,
    DateTimeOffset NextCutOffAt,
    string CutOffTime,
    decimal MinimumApplicationAmount,
    decimal MinimumHoldingUnits,
    int PriceDecimals,
    int UnitDecimals,
    DateOnly? LatestFundUpdate);

/// <summary>Fund-dealing R43: the Open funds of the caller's Tenant that have a unit, by name. No account, no bank account, no
/// valuation and no register: those stay under <c>/managed-funds</c>.</summary>
[Authorize(Policy = Policies.DealingInstructionsRead)]
public sealed record GetDealingFundsQuery(int Page = 1, int PageSize = 20, Guid? TenantId = null) : IRequest<PagedList<DealingFundDto>>;

public class GetDealingFundsQueryValidator : AbstractValidator<GetDealingFundsQuery>
{
    public GetDealingFundsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.TenantId).Null().WithMessage("TenantId cannot be set.");
    }
}

public class GetDealingFundsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<GetDealingFundsQuery, PagedList<DealingFundDto>>
{
    public async Task<PagedList<DealingFundDto>> Handle(GetDealingFundsQuery request, CancellationToken cancellationToken)
    {
        var tenantId = ManagedFundRules.TenantIdOf(currentUser);
        var query = db.ManagedFunds.AsNoTracking()
            .Where(fund => fund.TenantId == tenantId && fund.Status == ManagedFundStatus.Open && fund.LaunchPrice != null);
        var totalCount = await query.CountAsync(cancellationToken);
        var funds = await query.OrderBy(fund => fund.Name)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .ToListAsync(cancellationToken);
        var units = await UnitPriceReader.UnitsAsync(db, funds, cancellationToken);
        var ids = funds.Select(fund => fund.Id).ToList();
        var settings = (await db.UnitPricingSettings.AsNoTracking()
                .Where(row => ids.Contains(row.ManagedFundId)).ToListAsync(cancellationToken))
            .ToLookup(row => row.ManagedFundId);
        var released = await FundUpdateReleaseReader.LatestAsync(db, ids, cancellationToken);
        var now = time.GetUtcNow();
        return new PagedList<DealingFundDto>
        {
            Items = funds.Select(fund => Item(fund, units[fund.Id], settings[fund.Id].ToList(), released.TryGetValue(fund.Id, out var end) ? end : null, now)).ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }

    private static DealingFundDto Item(
        ManagedFund fund, ManagedFundUnitDto unit, IReadOnlyCollection<UnitPricingSettings> settings, DateOnly? latestFundUpdate, DateTimeOffset now)
    {
        var next = DealingRules.PricingDayFor(now, fund.NextDayToPrice, settings);
        var terms = UnitPricingSettings.On(settings, next.PricingDay);
        return new DealingFundDto(
            fund.PublicId,
            fund.Name,
            fund.BaseCurrency.Trim(),
            unit.InstrumentId,
            unit.Symbol,
            unit.LastPrice,
            unit.HeldDate,
            next.PricingDay,
            next.CutOffAt,
            UnitPricingTermsInput.Text(terms.CutOffTime),
            terms.MinimumApplicationAmount,
            terms.MinimumHoldingUnits,
            terms.PriceDecimals,
            terms.UnitDecimals,
            latestFundUpdate);
    }
}
