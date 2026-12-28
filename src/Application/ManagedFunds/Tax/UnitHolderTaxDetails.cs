using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Interest.TaxProfiles;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;

namespace MyWealthV2.Application.ManagedFunds.Tax;

/// <summary>Fund-tax R8, R38: a unit holder of a fund, with what decides the rate of their tax. <c>KindOfHolder</c> is <c>null</c> for a
/// Customer with no due diligence record.</summary>
public sealed record UnitHolderTaxDetailsDto(
    Guid AccountId,
    string AccountName,
    Guid CustomerId,
    string CustomerName,
    string? KindOfHolder,
    decimal Units,
    string TaxResidency,
    bool IrdNumberHeld,
    DateOnly BecameUnitHolderOn,
    DateOnly IrdNumberDueBy,
    bool IrdNumberOverdue,
    InvestorRateDto? InvestorRate,
    FundTaxRateDto FundTaxRate);

/// <summary>Fund-tax R38: the Accounts whose units are not 0, in the order of the register.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetUnitHolderTaxDetailsQuery(
    Guid FundId, int Page = 1, int PageSize = 20, string? Basis = null, string? IrdNumberOverdue = null, Guid? TenantId = null)
    : IRequest<PagedList<UnitHolderTaxDetailsDto>>;

public class GetUnitHolderTaxDetailsQueryValidator : AbstractValidator<GetUnitHolderTaxDetailsQuery>
{
    public GetUnitHolderTaxDetailsQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.Basis).AreNamesOf<GetUnitHolderTaxDetailsQuery, InvestorRateBasis>("Basis");
        RuleFor(query => query.IrdNumberOverdue).Must(value => string.IsNullOrWhiteSpace(value) || bool.TryParse(value, out _))
            .WithMessage("IrdNumberOverdue must be true or false.");
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetUnitHolderTaxDetailsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<GetUnitHolderTaxDetailsQuery, PagedList<UnitHolderTaxDetailsDto>>
{
    public async Task<PagedList<UnitHolderTaxDetailsDto>> Handle(GetUnitHolderTaxDetailsQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var today = UnitPricingSettingsRules.Today(time);
        var register = (await db.UnitRegisterLines.IgnoreQueryFilters().AsNoTracking()
                .Where(line => line.TenantId == fund.TenantId && line.ManagedFundId == fund.Id)
                .ToListAsync(cancellationToken))
            .ToLookup(line => line.AccountId);
        var units = UnitRegister.UnitsOn(register.SelectMany(lines => lines)).Where(row => row.Value != 0m).ToDictionary();
        var accountIds = units.Keys.ToList();
        var holders = await (
                from account in db.Accounts.IgnoreQueryFilters().AsNoTracking()
                join customer in db.Users.IgnoreQueryFilters().AsNoTracking() on account.CustomerId equals customer.Id
                where account.TenantId == fund.TenantId && accountIds.Contains(account.Id)
                orderby customer.Name, account.Name, account.Id
                select new { account, customer })
            .ToListAsync(cancellationToken);
        var customerIds = holders.Select(row => row.customer.Id).Distinct().ToList();
        var profiles = await db.CustomerTaxProfiles.IgnoreQueryFilters().AsNoTracking()
            .Where(row => customerIds.Contains(row.UserId))
            .ToDictionaryAsync(row => row.UserId, cancellationToken);
        var notices = (await db.InvestorRateNotices.IgnoreQueryFilters().AsNoTracking()
                .Where(row => customerIds.Contains(row.UserId))
                .ToListAsync(cancellationToken))
            .ToLookup(row => row.UserId);
        var kinds = await db.DueDiligenceRecords.IgnoreQueryFilters().AsNoTracking()
            .Where(record => customerIds.Contains(record.CustomerId))
            .ToDictionaryAsync(record => record.CustomerId, record => record.HolderKind, cancellationToken);

        // R38: a rate and a day of the clock are worked out, not stored, so the filters are applied to the entries.
        var bases = FundTaxQuarterReader.Parse<InvestorRateBasis>(request.Basis).Select(basis => basis.ToString()).ToList();
        bool? overdue = bool.TryParse(request.IrdNumberOverdue, out var isOverdue) ? isOverdue : null;
        var items = holders
            .Select(row =>
            {
                var profile = profiles.GetValueOrDefault(row.customer.Id) ?? CustomerTaxProfile.NotProvided;
                var became = UnitRegister.BecameHolderOn(register[row.account.Id])!.Value;
                var latest = PrescribedInvestorRates.LatestOn(notices[row.customer.Id], today);
                var rate = PrescribedInvestorRates.OfQuarter(profile, notices[row.customer.Id], today);
                return new UnitHolderTaxDetailsDto(
                    row.account.PublicId, row.account.Name, row.customer.PublicId, row.customer.Name,
                    kinds.TryGetValue(row.customer.Id, out var kind) ? kind.ToString() : null, units[row.account.Id],
                    profile.TaxResidency.ToString(), profile.IrdNumberHeld, became, FundTaxRules.IrdNumberDueBy(became),
                    FundTaxRules.IsIrdNumberOverdue(profile, became, today),
                    latest is null ? null : new InvestorRateDto(latest.RatePercent, latest.NotifiedOn),
                    new FundTaxRateDto(rate.RatePercent, rate.Basis.ToString()));
            })
            .Where(item => (bases.Count == 0 || bases.Contains(item.FundTaxRate.Basis)) && (overdue is null || item.IrdNumberOverdue == overdue))
            .ToList();
        return new PagedList<UnitHolderTaxDetailsDto>
        {
            Items = items.Skip((request.Page - 1) * request.PageSize).Take(request.PageSize).ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = items.Count
        };
    }
}
