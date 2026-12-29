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

/// <summary>Fund-limits R31: the fund limit checks of one managed fund, the latest day first.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundLimitChecksQuery(
    Guid FundId, int Page = 1, int PageSize = 20, string? From = null, string? To = null, string? OutsideOnly = null, Guid? TenantId = null)
    : IRequest<PagedList<FundLimitCheckSummaryDto>>;

public class GetFundLimitChecksQueryValidator : AbstractValidator<GetFundLimitChecksQuery>
{
    public GetFundLimitChecksQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.From).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"From {MarketDataDates.FormatMessage}");
        RuleFor(query => query.To).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"To {MarketDataDates.FormatMessage}");
        RuleFor(query => query.From)
            .Must((query, from) => !MarketDataDates.FromIsAfterTo(from, query.To))
            .WithMessage("From must not be after To.");
        RuleFor(query => query.OutsideOnly)
            .Must(value => value is null || bool.TryParse(value, out _))
            .WithMessage("OutsideOnly must be true or false.");
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetFundLimitChecksQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetFundLimitChecksQuery, PagedList<FundLimitCheckSummaryDto>>
{
    public async Task<PagedList<FundLimitCheckSummaryDto>> Handle(GetFundLimitChecksQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var query = FundLimitReader.Checks(db, fund);
        if (MarketDataDates.Parse(request.From) is { } from)
        {
            query = query.Where(row => row.Date >= from);
        }

        if (MarketDataDates.Parse(request.To) is { } to)
        {
            query = query.Where(row => row.Date <= to);
        }

        if (bool.TryParse(request.OutsideOnly, out var outsideOnly) && outsideOnly)
        {
            query = query.Where(row => row.Lines.Any(line => line.Status == FundLimitStatus.Outside));
        }

        return new PagedList<FundLimitCheckSummaryDto>
        {
            Items = await query.OrderByDescending(row => row.Date)
                .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
                .Select(row => new FundLimitCheckSummaryDto(
                    row.Date, row.Complete, row.Lines.Count, row.Lines.Count(line => line.Status == FundLimitStatus.Outside),
                    row.Lines.Count(line => line.Status == FundLimitStatus.NotChecked), row.UnitsOnIssue, row.InvestorCount, row.LargestInvestorPercent,
                    row.UnknownPercent))
                .ToListAsync(cancellationToken),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = await query.CountAsync(cancellationToken)
        };
    }
}

/// <summary>Fund-limits R31: the fund limit check of one managed fund and one day.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundLimitCheckByDateQuery(Guid FundId, string? Date, Guid? TenantId = null) : IRequest<FundLimitCheckDto>;

public class GetFundLimitCheckByDateQueryValidator : AbstractValidator<GetFundLimitCheckByDateQuery>
{
    public GetFundLimitCheckByDateQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Date).IsADay();
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetFundLimitCheckByDateQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetFundLimitCheckByDateQuery, FundLimitCheckDto>
{
    public async Task<FundLimitCheckDto> Handle(GetFundLimitCheckByDateQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var day = MarketDataDates.Parse(request.Date)!.Value;
        var check = await FundLimitReader.Checks(db, fund).Include(row => row.Lines).ThenInclude(line => line.Breach)
                        .SingleOrDefaultAsync(row => row.Date == day, cancellationToken)
                    ?? throw new NotFoundException("Fund limit check", $"{fund.PublicId}/{request.Date}");
        var target = await db.FundTargetInvestmentMixes.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.Id == check.FundTargetInvestmentMixId)
            .Select(row => new FundLimitTargetMixDto(row.PublicId, row.EffectiveFrom))
            .SingleOrDefaultAsync(cancellationToken);
        return new FundLimitCheckDto(
            fund.PublicId, check.Date, check.Complete, check.UnitsOnIssue, check.InvestorCount, check.LargestInvestorPercent, check.InvestorsAtFivePercent,
            check.MixTotal, check.UnknownPercent, target,
            [
                .. check.Lines.OrderBy(line => line.Kind).ThenBy(line => line.Category).Select(line => new FundLimitCheckLineDto(
                    line.Kind.ToString(), line.Group.ToString(), line.Category?.ToString(), FundLimitMeasures.Of(line.Kind, line.Measured), line.Min, line.Max,
                    line.Status.ToString(), line.Reason?.ToString(), line.Breach?.PublicId))
            ],
            await LargeInvestorsAsync(fund, day, cancellationToken));
    }

    /// <summary>R31: worked out on the read from the register at the end of <paramref name="day"/>.</summary>
    private async Task<IReadOnlyList<FundLargeInvestorDto>> LargeInvestorsAsync(ManagedFund fund, DateOnly day, CancellationToken cancellationToken)
    {
        var investors = await FundLimitCheckReader.InvestorsAsync(db, fund, day, cancellationToken);
        var ids = investors.Large.Select(row => row.CustomerId).ToList();
        var customers = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(user => user.TenantId == fund.TenantId && ids.Contains(user.Id))
            .Select(user => new { user.Id, user.PublicId, user.Name })
            .ToDictionaryAsync(user => user.Id, cancellationToken);
        var kinds = await db.DueDiligenceRecords.IgnoreQueryFilters().AsNoTracking()
            .Where(record => record.TenantId == fund.TenantId && ids.Contains(record.CustomerId))
            .ToDictionaryAsync(record => record.CustomerId, record => record.HolderKind, cancellationToken);
        return
        [
            .. investors.Large.Select(row => new FundLargeInvestorDto(
                customers[row.CustomerId].PublicId, customers[row.CustomerId].Name, kinds.TryGetValue(row.CustomerId, out var kind) ? kind.ToString() : null,
                row.Units, investors.PercentOf(row)))
        ];
    }
}
