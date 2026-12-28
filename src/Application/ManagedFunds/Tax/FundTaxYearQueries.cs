using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Income;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Tax;

/// <summary>Fund-tax-statements R47: the tax years of a managed fund, the latest first.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundTaxYearsQuery(Guid FundId, int Page = 1, int PageSize = 20, Guid? TenantId = null) : IRequest<PagedList<FundTaxYearSummaryDto>>;

public class GetFundTaxYearsQueryValidator : AbstractValidator<GetFundTaxYearsQuery>
{
    public GetFundTaxYearsQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetFundTaxYearsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetFundTaxYearsQuery, PagedList<FundTaxYearSummaryDto>>
{
    public async Task<PagedList<FundTaxYearSummaryDto>> Handle(GetFundTaxYearsQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var taxYears = FundTaxQuarterReader.Of(db, fund).Select(quarter => quarter.TaxYear).Distinct();
        var page = await taxYears.OrderByDescending(taxYear => taxYear)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .ToListAsync(cancellationToken);
        var years = await UnitHolderTaxSummaries.YearsOfFundAsync(db, fund, page, cancellationToken);
        var withNumber = await FundTaxYearReader.WithIrdNumberAsync(db, fund, years, cancellationToken);
        return new PagedList<FundTaxYearSummaryDto>
        {
            Items =
            [
                .. years.Select(year => new FundTaxYearSummaryDto(
                    year.TaxYear, year.From, year.To, year.Through, year.Final, year.Complete, year.CertificateCount, year.TotalIncome, year.TaxPaid,
                    year.Summaries.Count(summary => !withNumber.Contains(summary.CustomerUserId))))
            ],
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = await taxYears.CountAsync(cancellationToken)
        };
    }
}

/// <summary>Fund-tax-statements R30, R47: one tax year of a managed fund.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundTaxYearQuery(Guid FundId, string TaxYear, Guid? TenantId = null) : IRequest<FundTaxYearDto>;

public class GetFundTaxYearQueryValidator : AbstractValidator<GetFundTaxYearQuery>
{
    public GetFundTaxYearQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.TaxYear).IsATaxYear();
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetFundTaxYearQueryHandler(IApplicationDbContext db, ICurrentUser currentUser) : IRequestHandler<GetFundTaxYearQuery, FundTaxYearDto>
{
    public async Task<FundTaxYearDto> Handle(GetFundTaxYearQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var year = await FundTaxYearReader.FindAsync(db, fund, request.TaxYear, cancellationToken);
        var settings = await FundTaxSettingsReader.Of(db, fund).SingleOrDefaultAsync(cancellationToken);
        var withNumber = await FundTaxYearReader.WithIrdNumberAsync(db, fund, [year], cancellationToken);
        return new FundTaxYearDto(
            fund.PublicId, settings?.IrdNumber?.Digits, year.TaxYear, year.From, year.To, year.To, year.Through, year.Final, year.Complete,
            fund.BaseCurrency.Trim(), year.InformationDueOn, year.StatementsDueOn,
            [
                .. year.Quarters.Select(quarter => new FundTaxYearQuarterDto(
                    quarter.PublicId, quarter.Quarter, quarter.From, quarter.To, quarter.Status.ToString()))
            ],
            year.CertificateCount, year.Summaries.Count(summary => !withNumber.Contains(summary.CustomerUserId)), year.TotalIncome,
            year.TotalTaxCreditsUsed, year.TaxPaid,
            new TaxAtLowerRatesDto(year.LowerRates.AttributedIncome, year.LowerRates.NetTax, year.LowerRates.CreditsAttributed), year.ZeroRatedIncome,
            year.ZeroRatedForeignTaxCredits, year.ZeroRatedImputationCredits, year.ExitedInvestorsTaxPayment);
    }
}

/// <summary>Fund-tax-statements R12, R47: the unit holders of a tax year of a fund, by Customer and Account. <c>Missing</c>: those who
/// lack one of the named particulars.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundTaxYearUnitHoldersQuery(
    Guid FundId, string TaxYear, int Page = 1, int PageSize = 20, Guid? AccountId = null, string? Missing = null, Guid? TenantId = null)
    : IRequest<PagedList<FundTaxYearUnitHolderDto>>;

public class GetFundTaxYearUnitHoldersQueryValidator : AbstractValidator<GetFundTaxYearUnitHoldersQuery>
{
    public GetFundTaxYearUnitHoldersQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.TaxYear).IsATaxYear();
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.Missing).AreNamesOf<GetFundTaxYearUnitHoldersQuery, UnitHolderParticular>("Missing");
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetFundTaxYearUnitHoldersQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetFundTaxYearUnitHoldersQuery, PagedList<FundTaxYearUnitHolderDto>>
{
    public async Task<PagedList<FundTaxYearUnitHolderDto>> Handle(GetFundTaxYearUnitHoldersQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var year = await FundTaxYearReader.FindAsync(db, fund, request.TaxYear, cancellationToken);
        var rows = await UnitHolderTaxSummaries.RowsAsync(db, fund.TenantId, year.Summaries, cancellationToken);
        if (request.AccountId is { } accountId)
        {
            rows = rows.Where(row => row.Account.PublicId == accountId).ToList();
        }

        // What a holder lacks is worked out, not stored: the filter reads every holder, a page without it those of the page.
        var missing = FundTaxQuarterReader.Parse<UnitHolderParticular>(request.Missing);
        if (missing.Count > 0)
        {
            var all = await UnitHolderParticularsReader.ReadAsync(db, fund.TenantId, rows.Select(row => row.Customer), cancellationToken);
            rows = rows.Where(row => all[row.Customer.Id].Missing.Any(missing.Contains)).ToList();
        }

        var page = rows.Skip((request.Page - 1) * request.PageSize).Take(request.PageSize).ToList();
        var holders = await UnitHolderParticularsReader.ReadAsync(db, fund.TenantId, page.Select(row => row.Customer), cancellationToken);
        return new PagedList<FundTaxYearUnitHolderDto>
        {
            Items =
            [
                .. page.Select(row => new FundTaxYearUnitHolderDto(UnitHolderTaxSummaries.Item(row))
                {
                    Holder = UnitHolderParticularsReader.Item(holders[row.Customer.Id])
                })
            ],
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = rows.Count
        };
    }
}

/// <summary>What the reads of a tax year of a fund share.</summary>
internal static class FundTaxYearReader
{
    /// <summary>The tax year of the fund, else 404: the fund has no quarter in it.</summary>
    public static async Task<FundTaxYear> FindAsync(IApplicationDbContext db, ManagedFund fund, string taxYear, CancellationToken cancellationToken)
    {
        _ = GetFundIncomesQueryValidator.IsYear(taxYear, out var year);
        return (await UnitHolderTaxSummaries.YearsOfFundAsync(db, fund, [year], cancellationToken)).SingleOrDefault()
               ?? throw new NotFoundException("Fund tax year", taxYear);
    }

    /// <summary>R30: the unit holders of <paramref name="years"/> whose IRD number is stored.</summary>
    public static async Task<HashSet<int>> WithIrdNumberAsync(
        IApplicationDbContext db, ManagedFund fund, IEnumerable<FundTaxYear> years, CancellationToken cancellationToken)
    {
        var customerIds = years.SelectMany(year => year.Summaries).Select(summary => summary.CustomerUserId).Distinct().ToList();
        return (await db.CustomerTaxProfiles.IgnoreQueryFilters().AsNoTracking()
                .Where(profile => profile.TenantId == fund.TenantId && customerIds.Contains(profile.UserId) && profile.IrdNumber != null)
                .Select(profile => profile.UserId)
                .ToListAsync(cancellationToken))
            .ToHashSet();
    }

    /// <summary>400 at <c>TaxYear</c> for a value of the path that is not a whole number.</summary>
    public static IRuleBuilderOptions<T, string> IsATaxYear<T>(this IRuleBuilder<T, string> rule) =>
        rule.Must(value => GetFundIncomesQueryValidator.IsYear(value, out _)).WithMessage("TaxYear must be a whole number.");
}
