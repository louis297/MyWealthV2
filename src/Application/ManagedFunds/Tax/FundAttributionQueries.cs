using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Income;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Tax;

/// <summary>Fund-tax R39: a fund attribution in the list.</summary>
public sealed record FundAttributionSummaryDto(
    DateOnly Date,
    int TaxYear,
    decimal UnitsOnIssue,
    decimal TaxableAmount,
    decimal AttributedAmount,
    decimal UnattributedAmount,
    decimal ImputationCredits,
    decimal ForeignTaxCredits,
    int LineCount,
    bool Complete);

/// <summary>Fund-tax R39, §8.1: the fund attribution of one day.</summary>
public sealed record FundAttributionDto(
    Guid ManagedFundId,
    DateOnly Date,
    DateOnly FundIncomeDate,
    int TaxYear,
    decimal UnitsOnIssue,
    decimal TaxableAmount,
    decimal AttributedAmount,
    decimal UnattributedAmount,
    decimal ImputationCredits,
    decimal ForeignTaxCredits,
    int LineCount,
    bool Complete,
    Guid RunId,
    DateTimeOffset AttributedAt);

/// <summary>Fund-tax R39: the part of one Account in a fund attribution.</summary>
public sealed record FundAttributionLineDto(
    Guid AccountId,
    string AccountName,
    Guid CustomerId,
    string CustomerName,
    decimal Units,
    decimal Amount,
    decimal ImputationCredit,
    decimal ForeignTaxCredit);

/// <summary>Fund-tax R39: the fund attributions of one managed fund, newest day first.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundAttributionsQuery(
    Guid FundId,
    int Page = 1,
    int PageSize = 20,
    string? From = null,
    string? To = null,
    string? TaxYear = null,
    string? Complete = null,
    Guid? TenantId = null) : IRequest<PagedList<FundAttributionSummaryDto>>;

public class GetFundAttributionsQueryValidator : AbstractValidator<GetFundAttributionsQuery>
{
    public GetFundAttributionsQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.From).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"From {MarketDataDates.FormatMessage}");
        RuleFor(query => query.To).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"To {MarketDataDates.FormatMessage}");
        RuleFor(query => query.From)
            .Must((query, from) => !MarketDataDates.FromIsAfterTo(from, query.To))
            .WithMessage("From must not be after To.");
        RuleFor(query => query.TaxYear)
            .Must(value => value is null || GetFundIncomesQueryValidator.IsYear(value, out _))
            .WithMessage("TaxYear must be a whole number.");
        RuleFor(query => query.Complete)
            .Must(value => value is null || bool.TryParse(value, out _))
            .WithMessage("Complete must be true or false.");
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetFundAttributionsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetFundAttributionsQuery, PagedList<FundAttributionSummaryDto>>
{
    public async Task<PagedList<FundAttributionSummaryDto>> Handle(GetFundAttributionsQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var query = FundAttributionReader.Of(db, fund);
        if (MarketDataDates.Parse(request.From) is { } from)
        {
            query = query.Where(row => row.Date >= from);
        }

        if (MarketDataDates.Parse(request.To) is { } to)
        {
            query = query.Where(row => row.Date <= to);
        }

        if (GetFundIncomesQueryValidator.IsYear(request.TaxYear, out var taxYear))
        {
            query = query.Where(row => row.TaxYear == taxYear);
        }

        if (bool.TryParse(request.Complete, out var complete))
        {
            query = query.Where(row => row.Complete == complete);
        }

        return new PagedList<FundAttributionSummaryDto>
        {
            Items = await query.OrderByDescending(row => row.Date)
                .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
                .Select(row => new FundAttributionSummaryDto(
                    row.Date, row.TaxYear, row.UnitsOnIssue, row.TaxableAmount, row.AttributedAmount, row.UnattributedAmount,
                    row.ImputationCredits, row.ForeignTaxCredits, row.LineCount, row.Complete))
                .ToListAsync(cancellationToken),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = await query.CountAsync(cancellationToken)
        };
    }
}

/// <summary>Fund-tax R39: the fund attribution of one managed fund and one day.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundAttributionByDateQuery(Guid FundId, string? Date, Guid? TenantId = null) : IRequest<FundAttributionDto>;

public class GetFundAttributionByDateQueryValidator : AbstractValidator<GetFundAttributionByDateQuery>
{
    public GetFundAttributionByDateQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Date).IsADay();
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetFundAttributionByDateQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetFundAttributionByDateQuery, FundAttributionDto>
{
    public async Task<FundAttributionDto> Handle(GetFundAttributionByDateQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var stored = await FundAttributionReader.FindAsync(db, fund, request.Date, cancellationToken);
        var runId = await db.ValuationRuns.IgnoreQueryFilters().Where(run => run.Id == stored.ValuationRunId)
            .Select(run => run.PublicId).SingleAsync(cancellationToken);

        // R9: a fund attribution has the day of its fund income.
        return new FundAttributionDto(
            fund.PublicId, stored.Date, stored.Date, stored.TaxYear, stored.UnitsOnIssue, stored.TaxableAmount, stored.AttributedAmount,
            stored.UnattributedAmount, stored.ImputationCredits, stored.ForeignTaxCredits, stored.LineCount, stored.Complete, runId,
            stored.AttributedAt);
    }
}

/// <summary>Fund-tax R39: the lines of a fund attribution, by Customer and Account.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundAttributionLinesQuery(
    Guid FundId, string? Date, int Page = 1, int PageSize = 20, Guid? AccountId = null, Guid? TenantId = null)
    : IRequest<PagedList<FundAttributionLineDto>>;

public class GetFundAttributionLinesQueryValidator : AbstractValidator<GetFundAttributionLinesQuery>
{
    public GetFundAttributionLinesQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Date).IsADay();
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetFundAttributionLinesQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetFundAttributionLinesQuery, PagedList<FundAttributionLineDto>>
{
    public async Task<PagedList<FundAttributionLineDto>> Handle(GetFundAttributionLinesQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var stored = await FundAttributionReader.FindAsync(db, fund, request.Date, cancellationToken);
        var query =
            from line in db.FundAttributionLines.IgnoreQueryFilters().AsNoTracking()
            join account in db.Accounts.IgnoreQueryFilters() on line.AccountId equals account.Id
            join customer in db.Users.IgnoreQueryFilters() on account.CustomerId equals customer.Id
            where line.TenantId == fund.TenantId && line.FundAttributionId == stored.Id
                  && (request.AccountId == null || account.PublicId == request.AccountId)
            select new { line, account, customer };
        return new PagedList<FundAttributionLineDto>
        {
            Items = await query
                .OrderBy(row => row.customer.Name).ThenBy(row => row.account.Name).ThenBy(row => row.account.Id)
                .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
                .Select(row => new FundAttributionLineDto(
                    row.account.PublicId, row.account.Name, row.customer.PublicId, row.customer.Name, row.line.Units, row.line.Amount,
                    row.line.ImputationCredit, row.line.ForeignTaxCredit))
                .ToListAsync(cancellationToken),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = await query.CountAsync(cancellationToken)
        };
    }
}

/// <summary>What the reads of the fund attributions share (R39).</summary>
internal static class FundAttributionReader
{
    public static IQueryable<FundAttribution> Of(IApplicationDbContext db, ManagedFund fund) =>
        db.FundAttributions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id);

    /// <summary>The attribution of a day that is validated, else 404.</summary>
    public static async Task<FundAttribution> FindAsync(
        IApplicationDbContext db, ManagedFund fund, string? date, CancellationToken cancellationToken)
    {
        var day = MarketDataDates.Parse(date)!.Value;
        return await Of(db, fund).SingleOrDefaultAsync(row => row.Date == day, cancellationToken)
               ?? throw new NotFoundException("Fund attribution", $"{fund.PublicId}/{date}");
    }

    /// <summary>400 <c>errors.Date</c> for a day of the route that is not one.</summary>
    public static IRuleBuilderOptions<T, string?> IsADay<T>(this IRuleBuilderInitial<T, string?> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Date is required.")
            .Must(MarketDataDates.IsEmptyOrDate).WithMessage($"Date {MarketDataDates.FormatMessage}");
}
