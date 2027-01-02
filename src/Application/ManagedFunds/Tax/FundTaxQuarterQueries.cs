using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Dealing;
using MyWealthV2.Application.ManagedFunds.Income;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Application.Reports.FundExitNotice;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;

namespace MyWealthV2.Application.ManagedFunds.Tax;

/// <summary>Fund-tax R40: the tax quarters of one managed fund, the latest first. <c>Open</c>: those that are not applied or whose
/// payment is due (R30).</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundTaxQuartersQuery(
    Guid FundId, int Page = 1, int PageSize = 20, string? Status = null, string? TaxYear = null, bool? Open = null, Guid? TenantId = null)
    : IRequest<PagedList<FundTaxQuarterSummaryDto>>;

public class GetFundTaxQuartersQueryValidator : AbstractValidator<GetFundTaxQuartersQuery>
{
    public GetFundTaxQuartersQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.Status).AreNamesOf<GetFundTaxQuartersQuery, FundTaxQuarterStatus>("Status");
        RuleFor(query => query.TaxYear)
            .Must(value => value is null || GetFundIncomesQueryValidator.IsYear(value, out _))
            .WithMessage("TaxYear must be a whole number.");
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetFundTaxQuartersQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetFundTaxQuartersQuery, PagedList<FundTaxQuarterSummaryDto>>
{
    public async Task<PagedList<FundTaxQuarterSummaryDto>> Handle(GetFundTaxQuartersQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var query = FundTaxQuarterReader.Of(db, fund);
        var statuses = FundTaxQuarterReader.Parse<FundTaxQuarterStatus>(request.Status);
        if (statuses.Count > 0)
        {
            query = query.Where(row => statuses.Contains(row.Status));
        }

        if (GetFundIncomesQueryValidator.IsYear(request.TaxYear, out var taxYear))
        {
            query = query.Where(row => row.TaxYear == taxYear);
        }

        if (request.Open == true)
        {
            query = query.Where(FundTaxQuarterReader.IsOpen);
        }

        var rows = await query.OrderByDescending(row => row.To)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .Select(row => new { Quarter = row, LineCount = db.FundTaxLines.IgnoreQueryFilters().Count(line => line.FundTaxQuarterId == row.Id) })
            .ToListAsync(cancellationToken);
        return new PagedList<FundTaxQuarterSummaryDto>
        {
            Items =
            [
                .. rows.Select(row => new FundTaxQuarterSummaryDto(
                    row.Quarter.PublicId, row.Quarter.TaxYear, row.Quarter.Quarter, row.Quarter.From, row.Quarter.To, row.Quarter.Status.ToString(),
                    row.Quarter.Complete, row.LineCount, row.Quarter.AttributedAmount, row.Quarter.TaxPayable, row.Quarter.AppliedDay,
                    row.Quarter.PaymentStatus.ToString(), row.Quarter.TaxPayable is null ? null : row.Quarter.Outstanding,
                    FundTaxRules.PaymentDueOn(row.Quarter.To), FundTaxRules.AdjustmentDueOn(row.Quarter.To),
                    Convert.ToBase64String(row.Quarter.RowVersion ?? [])))
            ],
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = await query.CountAsync(cancellationToken)
        };
    }
}

/// <summary>Fund-tax R40: one tax quarter of a managed fund.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundTaxQuarterByIdQuery(Guid FundId, Guid QuarterId, Guid? TenantId = null) : IRequest<FundTaxQuarterDto>;

public class GetFundTaxQuarterByIdQueryValidator : AbstractValidator<GetFundTaxQuarterByIdQuery>
{
    public GetFundTaxQuarterByIdQueryValidator(ICurrentUser currentUser) => this.RefuseTenant(query => query.TenantId, currentUser);
}

public class GetFundTaxQuarterByIdQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetFundTaxQuarterByIdQuery, FundTaxQuarterDto>
{
    public async Task<FundTaxQuarterDto> Handle(GetFundTaxQuarterByIdQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        return await FundTaxQuarterReader.ItemAsync(
            db, fund, await FundTaxQuarterReader.FindAsync(db, fund, request.QuarterId, cancellationToken), cancellationToken);
    }
}

/// <summary>Fund-tax R40: the lines of a tax quarter, by Customer and Account.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundTaxLinesQuery(
    Guid FundId, Guid QuarterId, int Page = 1, int PageSize = 20, Guid? AccountId = null, string? Outcome = null, string? Basis = null,
    Guid? TenantId = null) : IRequest<PagedList<FundTaxLineDto>>;

public class GetFundTaxLinesQueryValidator : AbstractValidator<GetFundTaxLinesQuery>
{
    public GetFundTaxLinesQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.Outcome).AreNamesOf<GetFundTaxLinesQuery, FundTaxLineOutcome>("Outcome");
        RuleFor(query => query.Basis).AreNamesOf<GetFundTaxLinesQuery, InvestorRateBasis>("Basis");
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetFundTaxLinesQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetFundTaxLinesQuery, PagedList<FundTaxLineDto>>
{
    public async Task<PagedList<FundTaxLineDto>> Handle(GetFundTaxLinesQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var quarter = await FundTaxQuarterReader.FindAsync(db, fund, request.QuarterId, cancellationToken);
        var outcomes = FundTaxQuarterReader.Parse<FundTaxLineOutcome>(request.Outcome).Cast<FundTaxLineOutcome?>().ToList();
        var bases = FundTaxQuarterReader.Parse<InvestorRateBasis>(request.Basis);
        var query = FundTaxLineReader.Of(db, fund.TenantId)
            .Where(row => row.Line.FundTaxQuarterId == quarter.Id
                          && (request.AccountId == null || row.Account.PublicId == request.AccountId)
                          && (outcomes.Count == 0 || outcomes.Contains(row.Line.Outcome))
                          && (bases.Count == 0 || bases.Contains(row.Line.RateBasis)));
        var rows = await query
            .OrderBy(row => row.Customer.Name).ThenBy(row => row.Account.Name).ThenBy(row => row.Account.Id)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .ToListAsync(cancellationToken);
        var documents = await FundExitNotices.ForLinesAsync(db, [.. rows.Select(row => row.Line.PublicId)], cancellationToken);
        return new PagedList<FundTaxLineDto>
        {
            Items = [.. rows.Select(row => FundTaxLineReader.Item(row, documents[row.Line.PublicId]))],
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = await query.CountAsync(cancellationToken)
        };
    }
}
