using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Income;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Tax;

/// <summary>Fund-tax-statements R39: the record of a file made. <c>Quarter</c> is <c>null</c> for a file of a tax year, and
/// <c>MadeBy</c> has the name as it was then. It does not say that the file was filed.</summary>
public sealed record InlandRevenueFileDto(
    Guid Id,
    string Kind,
    int TaxYear,
    int? Quarter,
    DateOnly PeriodEnd,
    int Lines,
    int InvestorNumbersMissing,
    string Sha256,
    UnitPricePersonDto MadeBy,
    DateTimeOffset MadeAt);

/// <summary>Fund-tax-statements R39: the Inland Revenue files that were made of a managed fund, the newest first.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetInlandRevenueFilesQuery(
    Guid FundId, int Page = 1, int PageSize = 20, string? Kind = null, string? TaxYear = null, Guid? TenantId = null)
    : IRequest<PagedList<InlandRevenueFileDto>>;

public class GetInlandRevenueFilesQueryValidator : AbstractValidator<GetInlandRevenueFilesQuery>
{
    public GetInlandRevenueFilesQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.Kind).AreNamesOf<GetInlandRevenueFilesQuery, InlandRevenueFileKind>("Kind");
        RuleFor(query => query.TaxYear)
            .Must(value => value is null || GetFundIncomesQueryValidator.IsYear(value, out _))
            .WithMessage("TaxYear must be a whole number.");
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetInlandRevenueFilesQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetInlandRevenueFilesQuery, PagedList<InlandRevenueFileDto>>
{
    public async Task<PagedList<InlandRevenueFileDto>> Handle(GetInlandRevenueFilesQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var kinds = FundTaxQuarterReader.Parse<InlandRevenueFileKind>(request.Kind);
        int? taxYear = GetFundIncomesQueryValidator.IsYear(request.TaxYear, out var year) ? year : null;
        var query = db.InlandRevenueFiles.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id
                          && (kinds.Count == 0 || kinds.Contains(row.Kind)) && (taxYear == null || row.TaxYear == taxYear));
        var rows = await query.OrderByDescending(row => row.MadeAt).ThenByDescending(row => row.Id)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .Select(row => new
            {
                File = row,
                Quarter = db.FundTaxQuarters.IgnoreQueryFilters().Where(quarter => quarter.Id == row.FundTaxQuarterId)
                    .Select(quarter => (int?)quarter.Quarter).SingleOrDefault(),
                MadeById = db.Users.IgnoreQueryFilters().Where(user => user.Id == row.MadeByUserId).Select(user => user.PublicId).Single()
            })
            .ToListAsync(cancellationToken);
        return new PagedList<InlandRevenueFileDto>
        {
            Items =
            [
                .. rows.Select(row => new InlandRevenueFileDto(
                    row.File.PublicId, row.File.Kind.ToString(), row.File.TaxYear, row.Quarter, row.File.PeriodEnd, row.File.Lines,
                    row.File.InvestorNumbersMissing, Convert.ToHexStringLower(row.File.Sha256), new UnitPricePersonDto(row.MadeById, row.File.MadeByName),
                    row.File.MadeAt))
            ],
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = await query.CountAsync(cancellationToken)
        };
    }
}
