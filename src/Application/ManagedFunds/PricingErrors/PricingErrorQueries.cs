using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Dealing;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.PricingErrors;

/// <summary>Fund-pricing-errors R41: the pricing errors of a fund, the latest last day first.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetPricingErrorsQuery(
    Guid FundId, int Page = 1, int PageSize = 20, string? Status = null, bool? Open = null, Guid? TenantId = null)
    : IRequest<PagedList<PricingErrorSummaryDto>>;

public class GetPricingErrorsQueryValidator : AbstractValidator<GetPricingErrorsQuery>
{
    private static readonly string[] Statuses = Enum.GetNames<PricingErrorStatus>();

    public GetPricingErrorsQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.Status)
            .Must(status => GetDealingInstructionsQuery.Names(status).All(name => Statuses.Contains(name, StringComparer.OrdinalIgnoreCase)))
            .WithMessage($"Status must be one or more of {string.Join(", ", Statuses)}, comma-separated.");
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetPricingErrorsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetPricingErrorsQuery, PagedList<PricingErrorSummaryDto>>
{
    public async Task<PagedList<PricingErrorSummaryDto>> Handle(GetPricingErrorsQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var query = PricingErrorReader.Of(db, fund);
        var statuses = GetDealingInstructionsQuery.Names(request.Status)
            .Select(name => Enum.Parse<PricingErrorStatus>(name, ignoreCase: true)).Distinct().ToList();
        if (statuses.Count > 0)
        {
            query = query.Where(row => statuses.Contains(row.Status));
        }

        if (request.Open == true)
        {
            query = query.Where(PricingErrorReader.IsOpen(db));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(row => row.LastDay).ThenByDescending(row => row.Id)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .Include(row => row.Days)
            .ToListAsync(cancellationToken);
        return new PagedList<PricingErrorSummaryDto>
        {
            Items = await PricingErrorReader.SummariesAsync(db, rows, cancellationToken),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }
}

/// <summary>Fund-pricing-errors R42: one pricing error of the fund.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetPricingErrorByIdQuery(Guid FundId, Guid ErrorId, Guid? TenantId = null) : IRequest<PricingErrorDto>;

public class GetPricingErrorByIdQueryValidator : AbstractValidator<GetPricingErrorByIdQuery>
{
    public GetPricingErrorByIdQueryValidator(ICurrentUser currentUser) => this.RefuseTenant(query => query.TenantId, currentUser);
}

public class GetPricingErrorByIdQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetPricingErrorByIdQuery, PricingErrorDto>
{
    public async Task<PricingErrorDto> Handle(GetPricingErrorByIdQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var row = await PricingErrorReader.Of(db, fund).Include(error => error.Days)
                      .SingleOrDefaultAsync(error => error.PublicId == request.ErrorId, cancellationToken)
                  ?? throw new NotFoundException("Pricing error", request.ErrorId);
        return await PricingErrorReader.ItemAsync(db, fund, row, cancellationToken);
    }
}

/// <summary>Fund-pricing-errors R43: the deals at a price of the error, by pricing day, then the instructions in the order they were
/// entered, then the tax lines (fund-tax R33).</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetPricingErrorDealsQuery(Guid FundId, Guid ErrorId, int Page = 1, int PageSize = 20, Guid? TenantId = null)
    : IRequest<PagedList<PricingErrorDealDto>>;

public class GetPricingErrorDealsQueryValidator : AbstractValidator<GetPricingErrorDealsQuery>
{
    public GetPricingErrorDealsQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetPricingErrorDealsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetPricingErrorDealsQuery, PagedList<PricingErrorDealDto>>
{
    public async Task<PagedList<PricingErrorDealDto>> Handle(GetPricingErrorDealsQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var errorId = await PricingErrorReader.IdAsync(db, fund, request.ErrorId, cancellationToken);
        var query =
            from deal in db.PricingErrorDeals.IgnoreQueryFilters().AsNoTracking()
            join day in db.PricingErrorDays.IgnoreQueryFilters() on deal.PricingErrorDayId equals day.Id
            join line in db.PricingErrorCompensationLines.IgnoreQueryFilters() on deal.CompensationLineId equals line.Id
            join account in db.Accounts.IgnoreQueryFilters() on line.AccountId equals account.Id
            join customer in db.Users.IgnoreQueryFilters() on account.CustomerId equals customer.Id
            join dealt in db.DealingInstructions.IgnoreQueryFilters() on deal.DealingInstructionId equals dealt.Id into instructions
            from instruction in instructions.DefaultIfEmpty()
            join taxed in db.FundTaxLines.IgnoreQueryFilters() on deal.FundTaxLineId equals taxed.Id into taxLines
            from taxLine in taxLines.DefaultIfEmpty()
            where deal.PricingErrorId == errorId
            orderby day.Date, deal.Kind == PricingErrorDealKind.Instruction ? 0 : 1, deal.DealingInstructionId, deal.FundTaxLineId
            select new
            {
                deal,
                day,
                LineId = line.PublicId,
                InstructionId = (Guid?)instruction!.PublicId,
                Kind = (DealingInstructionKind?)instruction.Kind,
                instruction.Form,
                TaxLineId = (Guid?)taxLine!.PublicId,
                account,
                customer
            };
        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query.Skip((request.Page - 1) * request.PageSize).Take(request.PageSize).ToListAsync(cancellationToken);
        return new PagedList<PricingErrorDealDto>
        {
            Items = rows.Select(row => new PricingErrorDealDto(
                row.InstructionId, row.day.Date, row.Kind?.ToString() ?? row.deal.Kind.ToString(), row.Form?.ToString(), row.account.PublicId,
                row.account.Name, row.customer.PublicId, row.customer.Name, row.day.PublishedPrice, row.day.CorrectPrice, row.deal.Units,
                row.deal.Amount, row.deal.CorrectUnits, row.deal.CorrectAmount, row.deal.UnitsShort, row.deal.CashShort, row.deal.Loss,
                row.LineId, row.TaxLineId)).ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }
}

/// <summary>Fund-pricing-errors R43: what each account is owed, or gained, by the Customer's name, then the account's.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetPricingErrorCompensationLinesQuery(
    Guid FundId, Guid ErrorId, int Page = 1, int PageSize = 20, string? Position = null, string? Remedy = null, bool? BelowMinimum = null,
    Guid? TenantId = null) : IRequest<PagedList<PricingErrorCompensationLineDto>>;

public class GetPricingErrorCompensationLinesQueryValidator : AbstractValidator<GetPricingErrorCompensationLinesQuery>
{
    public GetPricingErrorCompensationLinesQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.Position).Must(IsNameOf<CompensationPosition>)
            .WithMessage($"Position must be one of {string.Join(", ", Enum.GetNames<CompensationPosition>())}.");
        RuleFor(query => query.Remedy).Must(IsNameOf<CompensationRemedy>)
            .WithMessage($"Remedy must be one of {string.Join(", ", Enum.GetNames<CompensationRemedy>())}.");
        this.RefuseTenant(query => query.TenantId, currentUser);
    }

    private static bool IsNameOf<TEnum>(string? value)
        where TEnum : struct, Enum =>
        string.IsNullOrWhiteSpace(value) || Enum.GetNames<TEnum>().Contains(value.Trim(), StringComparer.OrdinalIgnoreCase);
}

public class GetPricingErrorCompensationLinesQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetPricingErrorCompensationLinesQuery, PagedList<PricingErrorCompensationLineDto>>
{
    public async Task<PagedList<PricingErrorCompensationLineDto>> Handle(
        GetPricingErrorCompensationLinesQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var errorId = await PricingErrorReader.IdAsync(db, fund, request.ErrorId, cancellationToken);
        var lines = db.PricingErrorCompensationLines.IgnoreQueryFilters().AsNoTracking().Where(line => line.PricingErrorId == errorId);
        if (Parse<CompensationPosition>(request.Position) is { } position)
        {
            lines = lines.Where(line => line.Position == position);
        }

        if (Parse<CompensationRemedy>(request.Remedy) is { } remedy)
        {
            lines = lines.Where(line => line.Remedy == remedy);
        }

        if (request.BelowMinimum is { } belowMinimum)
        {
            lines = lines.Where(line => line.BelowMinimum == belowMinimum);
        }

        var totalCount = await lines.CountAsync(cancellationToken);
        return new PagedList<PricingErrorCompensationLineDto>
        {
            Items = await PricingErrorReader.LinesAsync(
                db, fund, lines, (request.Page - 1) * request.PageSize, request.PageSize, cancellationToken),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }

    private static TEnum? Parse<TEnum>(string? value)
        where TEnum : struct, Enum =>
        string.IsNullOrWhiteSpace(value) ? null : Enum.Parse<TEnum>(value.Trim(), ignoreCase: true);
}
