using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Tax;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Limits;

/// <summary>Fund-limits R32: the limit breaches of one managed fund, the open ones first, then the latest first day first.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundLimitBreachesQuery(
    Guid FundId, int Page = 1, int PageSize = 20, string? Status = null, string? Group = null, string? Source = null, string? Assessed = null,
    string? From = null, string? To = null, Guid? TenantId = null) : IRequest<PagedList<FundLimitBreachSummaryDto>>;

public class GetFundLimitBreachesQueryValidator : AbstractValidator<GetFundLimitBreachesQuery>
{
    public GetFundLimitBreachesQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.Status).AreNamesOf<GetFundLimitBreachesQuery, LimitBreachStatus>("Status");
        RuleFor(query => query.Group).AreNamesOf<GetFundLimitBreachesQuery, FundLimitGroup>("Group");
        RuleFor(query => query.Source).AreNamesOf<GetFundLimitBreachesQuery, LimitBreachSource>("Source");
        RuleFor(query => query.Assessed)
            .Must(value => value is null || bool.TryParse(value, out _))
            .WithMessage("Assessed must be true or false.");
        RuleFor(query => query.From).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"From {MarketDataDates.FormatMessage}");
        RuleFor(query => query.To).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"To {MarketDataDates.FormatMessage}");
        RuleFor(query => query.From)
            .Must((query, from) => !MarketDataDates.FromIsAfterTo(from, query.To))
            .WithMessage("From must not be after To.");
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetFundLimitBreachesQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<GetFundLimitBreachesQuery, PagedList<FundLimitBreachSummaryDto>>
{
    public async Task<PagedList<FundLimitBreachSummaryDto>> Handle(GetFundLimitBreachesQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var today = UnitPricingSettingsRules.Today(time);
        var statuses = FundTaxQuarterReader.Parse<LimitBreachStatus>(request.Status);
        var groups = FundTaxQuarterReader.Parse<FundLimitGroup>(request.Group);
        var sources = FundTaxQuarterReader.Parse<LimitBreachSource>(request.Source);
        var query = FundLimitReader.Breaches(db, fund).Where(row =>
            (statuses.Count == 0 || statuses.Contains(row.Status)) && (groups.Count == 0 || groups.Contains(row.Group))
            && (sources.Count == 0 || sources.Contains(row.Source)));
        if (bool.TryParse(request.Assessed, out var assessed))
        {
            query = query.Where(row => db.FundLimitBreachAssessments.IgnoreQueryFilters().Any(said => said.FundLimitBreachId == row.Id) == assessed);
        }

        if (MarketDataDates.Parse(request.To) is { } to)
        {
            query = query.Where(row => row.FirstDay <= to);
        }

        if (MarketDataDates.Parse(request.From) is { } from)
        {
            // A recorded breach that is open runs to today; one that was withdrawn before anyone ended it has its first day only.
            var untilToday = from <= today;
            query = query.Where(row => row.LastDay != null ? row.LastDay >= from : row.Status == LimitBreachStatus.Open ? untilToday : row.FirstDay >= from);
        }

        var rows = await query.Include(row => row.Assessments)
            .OrderBy(row => row.Status == LimitBreachStatus.Open ? 0 : 1).ThenByDescending(row => row.FirstDay).ThenBy(row => row.Id)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .ToListAsync(cancellationToken);
        return new PagedList<FundLimitBreachSummaryDto>
        {
            Items = [.. rows.Select(row => FundLimitReader.Summary(row, today))],
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = await query.CountAsync(cancellationToken)
        };
    }
}

/// <summary>Fund-limits R32: one limit breach of the fund.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundLimitBreachByIdQuery(Guid FundId, Guid BreachId, Guid? TenantId = null) : IRequest<FundLimitBreachDto>;

public class GetFundLimitBreachByIdQueryValidator : AbstractValidator<GetFundLimitBreachByIdQuery>
{
    public GetFundLimitBreachByIdQueryValidator(ICurrentUser currentUser) => this.RefuseTenant(query => query.TenantId, currentUser);
}

public class GetFundLimitBreachByIdQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<GetFundLimitBreachByIdQuery, FundLimitBreachDto>
{
    public async Task<FundLimitBreachDto> Handle(GetFundLimitBreachByIdQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var breach = await FundLimitReader.Breaches(db, fund).Include(row => row.Assessments)
                         .SingleOrDefaultAsync(row => row.PublicId == request.BreachId, cancellationToken)
                     ?? throw new NotFoundException("Limit breach", request.BreachId);
        return await FundLimitReader.ItemAsync(db, fund, breach, UnitPricingSettingsRules.Today(time), cancellationToken);
    }
}
