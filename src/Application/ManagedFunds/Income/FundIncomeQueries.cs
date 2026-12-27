using System.Globalization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Application.MarketData;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Income;

/// <summary>Fund-income R29: the fund incomes of one managed fund, newest day first.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundIncomesQuery(
    Guid FundId,
    int Page = 1,
    int PageSize = 20,
    string? From = null,
    string? To = null,
    string? TaxYear = null,
    string? Complete = null,
    Guid? TenantId = null) : IRequest<PagedList<FundIncomeSummaryDto>>;

public class GetFundIncomesQueryValidator : AbstractValidator<GetFundIncomesQuery>
{
    public GetFundIncomesQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.From).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"From {MarketDataDates.FormatMessage}");
        RuleFor(query => query.To).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"To {MarketDataDates.FormatMessage}");
        RuleFor(query => query.From)
            .Must((query, from) => !MarketDataDates.FromIsAfterTo(from, query.To))
            .WithMessage("From must not be after To.");
        RuleFor(query => query.TaxYear)
            .Must(value => value is null || IsYear(value, out _))
            .WithMessage("TaxYear must be a whole number.");
        RuleFor(query => query.Complete)
            .Must(value => value is null || bool.TryParse(value, out _))
            .WithMessage("Complete must be true or false.");
        this.RefuseTenant(query => query.TenantId, currentUser);
    }

    internal static bool IsYear(string? text, out int year) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out year);
}

public class GetFundIncomesQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetFundIncomesQuery, PagedList<FundIncomeSummaryDto>>
{
    public async Task<PagedList<FundIncomeSummaryDto>> Handle(GetFundIncomesQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var query = db.FundIncomes.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id);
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

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(row => row.Date)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .Select(row => new FundIncomeSummaryDto(
                row.Date, row.TaxYear, row.AssessableIncome, row.Deductions, row.TaxableAmount, row.NotIncomeAmount, row.ImputationCredits,
                row.ForeignTaxCredits, row.Complete, row.IncompleteLines))
            .ToListAsync(cancellationToken);
        return new PagedList<FundIncomeSummaryDto>
        {
            Items = items,
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }
}

/// <summary>Fund-income R30: the fund income of one managed fund and one day, with its lines.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundIncomeByDateQuery(Guid FundId, string? Date, Guid? TenantId = null) : IRequest<FundIncomeDto>;

public class GetFundIncomeByDateQueryValidator : AbstractValidator<GetFundIncomeByDateQuery>
{
    public GetFundIncomeByDateQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Date)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Date is required.")
            .Must(MarketDataDates.IsEmptyOrDate).WithMessage($"Date {MarketDataDates.FormatMessage}");
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetFundIncomeByDateQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetFundIncomeByDateQuery, FundIncomeDto>
{
    public async Task<FundIncomeDto> Handle(GetFundIncomeByDateQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var day = MarketDataDates.Parse(request.Date)!.Value;
        var stored = await db.FundIncomes.IgnoreQueryFilters().AsNoTracking().Include(row => row.Lines)
                         .SingleOrDefaultAsync(
                             row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.Date == day, cancellationToken)
                     ?? throw new NotFoundException("Fund income", $"{request.FundId}/{request.Date}");
        return await FundIncomeReader.ItemAsync(db, fund, stored, cancellationToken);
    }
}
