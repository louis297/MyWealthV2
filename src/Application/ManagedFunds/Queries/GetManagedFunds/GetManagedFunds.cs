using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Charges;
using MyWealthV2.Application.ManagedFunds.Income;
using MyWealthV2.Application.ManagedFunds.Limits;
using MyWealthV2.Application.ManagedFunds.Tax;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Updates;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Queries.GetManagedFunds;

/// <summary>Managed funds R8: the funds of one Tenant, sorted by name, then by the order of opening.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetManagedFundsQuery(int Page = 1, int PageSize = 20, Guid? TenantId = null, string? EnabledOnly = null)
    : IRequest<PagedList<ManagedFundDto>>;

public class GetManagedFundsQueryValidator : AbstractValidator<GetManagedFundsQuery>
{
    public GetManagedFundsQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.EnabledOnly)
            .Must(value => value is null || bool.TryParse(value, out _))
            .WithMessage("enabledOnly must be true or false.");
        When(_ => currentUser.Role == UserRole.SystemAdmin, () =>
        {
            RuleFor(query => query.TenantId).NotEmpty().WithMessage("TenantId is required.");
        });
        When(_ => currentUser.Role != UserRole.SystemAdmin, () =>
        {
            RuleFor(query => query.TenantId).Null().WithMessage("TenantId cannot be set.");
        });
    }
}

public class GetManagedFundsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<GetManagedFundsQuery, PagedList<ManagedFundDto>>
{
    public async Task<PagedList<ManagedFundDto>> Handle(GetManagedFundsQuery request, CancellationToken cancellationToken)
    {
        var ownTenantId = currentUser.TenantId;
        var tenant = await db.Tenants.AsNoTracking()
                         .Where(row => currentUser.Role == UserRole.SystemAdmin ? row.PublicId == request.TenantId : row.Id == ownTenantId)
                         .Select(row => new { row.Id, row.PublicId })
                         .SingleOrDefaultAsync(cancellationToken)
                     ?? throw new NotFoundException("Tenant", request.TenantId?.ToString() ?? "current");

        var query = db.ManagedFunds.AsNoTracking().Where(row => row.TenantId == tenant.Id);
        if (bool.TryParse(request.EnabledOnly, out var enabledOnly) && enabledOnly)
        {
            query = query.Where(row => row.Status == ManagedFundStatus.Open);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var funds = await query
            .OrderBy(row => row.Name)
            .ThenBy(row => row.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);
        var accounts = await ManagedFundReader.AccountsAsync(db, [.. funds.Select(row => row.Id)], cancellationToken);
        var units = await UnitPriceReader.UnitsAsync(db, funds, cancellationToken);
        var fees = await ManagedFundReader.FeesAsync(db, [.. funds.Select(row => row.Id)], UnitPricingSettingsRules.Today(time), cancellationToken);
        var pieDays = await FundTaxSettingsReader.PieDaysAsync(db, [.. funds.Select(row => row.Id)], cancellationToken);
        var openQuarters = await FundTaxQuarterReader.OpenCountsAsync(db, [.. funds.Select(row => row.Id)], cancellationToken);
        var targetMixes = await FundTargetInvestmentMixReader.OfFundsAsync(
            db, [.. funds.Select(row => row.Id)], UnitPricingSettingsRules.Today(time), cancellationToken);
        var released = await FundUpdateReleaseReader.LatestAsync(db, [.. funds.Select(row => row.Id)], cancellationToken);
        var breaches = await FundLimitReader.CountsAsync(db, [.. funds.Select(row => row.Id)], cancellationToken);
        var openPayments = await FundChargePaymentReader.OpenCountsAsync(db, [.. funds.Select(row => row.Id)], cancellationToken);

        return new PagedList<ManagedFundDto>
        {
            Items =
            [
                .. funds.Select(fund => ManagedFundReader.Item(
                    fund, tenant.PublicId, accounts[fund.Id], units.GetValueOrDefault(fund.Id), fees.GetValueOrDefault(fund.Id),
                    openPayments.GetValueOrDefault(fund.Id), pieDays.TryGetValue(fund.Id, out var pieDay) ? pieDay : null,
                    openQuarters.GetValueOrDefault(fund.Id), targetMixes.GetValueOrDefault(fund.Id),
                    released.TryGetValue(fund.Id, out var quarterEnd) ? quarterEnd : null, breaches.GetValueOrDefault(fund.Id)))
            ],
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }
}
