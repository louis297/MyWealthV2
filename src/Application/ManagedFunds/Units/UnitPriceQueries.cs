using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Units;

/// <summary>Fund-units R42, R47: the unit prices of one managed fund, newest day first. <see cref="Status"/> is
/// comma-separated names.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetUnitPricesQuery(
    Guid FundId,
    int Page = 1,
    int PageSize = 20,
    string? Status = null,
    string? From = null,
    string? To = null,
    Guid? TenantId = null) : IRequest<PagedList<UnitPriceSummaryDto>>
{
    internal static IReadOnlyList<string> Names(string? value) =>
        string.IsNullOrWhiteSpace(value) ? [] : value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
}

public class GetUnitPricesQueryValidator : AbstractValidator<GetUnitPricesQuery>
{
    private static readonly string[] Statuses = Enum.GetNames<UnitPriceStatus>();

    public GetUnitPricesQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.Status)
            .Must(status => GetUnitPricesQuery.Names(status).All(name => Statuses.Contains(name, StringComparer.OrdinalIgnoreCase)))
            .WithMessage($"Status must be one or more of {string.Join(", ", Statuses)}, comma-separated.");
        RuleFor(query => query.From).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"From {MarketDataDates.FormatMessage}");
        RuleFor(query => query.To).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"To {MarketDataDates.FormatMessage}");
        RuleFor(query => query.From)
            .Must((query, from) => !MarketDataDates.FromIsAfterTo(from, query.To))
            .WithMessage("From must not be after To.");
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetUnitPricesQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetUnitPricesQuery, PagedList<UnitPriceSummaryDto>>
{
    public async Task<PagedList<UnitPriceSummaryDto>> Handle(GetUnitPricesQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var query = db.UnitPrices.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.ManagedFundId == fund.Id && row.TenantId == fund.TenantId);
        var statuses = GetUnitPricesQuery.Names(request.Status).Select(name => Enum.Parse<UnitPriceStatus>(name, ignoreCase: true)).ToList();
        if (statuses.Count > 0)
        {
            query = query.Where(row => statuses.Contains(row.Status));
        }

        if (MarketDataDates.Parse(request.From) is { } from)
        {
            query = query.Where(row => row.Date >= from);
        }

        if (MarketDataDates.Parse(request.To) is { } to)
        {
            query = query.Where(row => row.Date <= to);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(row => row.Date)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .ToListAsync(cancellationToken);
        var errors = await UnitPriceReader.PricingErrorsAsync(db, rows.Select(row => row.Id).ToList(), cancellationToken);
        return new PagedList<UnitPriceSummaryDto>
        {
            Items = rows
                .Select(row => new UnitPriceSummaryDto(
                    row.Date, row.Status.ToString(), row.Basis.ToString(), fund.BaseCurrency.Trim(), row.Price, row.WorkedOutPrice,
                    row.NetAssetValue, row.UnitsOnIssue, row.MovePercent, UnitPriceReader.Names(row.HoldReasons),
                    errors.GetValueOrDefault(row.Id)))
                .ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }
}

/// <summary>Fund-units R43, R47: the unit price record of one day.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetUnitPriceByDateQuery(Guid FundId, string? Date, Guid? TenantId = null) : IRequest<UnitPriceDto>;

public class GetUnitPriceByDateQueryValidator : AbstractValidator<GetUnitPriceByDateQuery>
{
    public GetUnitPriceByDateQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Date).Must(date => MarketDataDates.Parse(date) is not null).WithMessage($"Date {MarketDataDates.FormatMessage}");
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetUnitPriceByDateQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetUnitPriceByDateQuery, UnitPriceDto>
{
    public async Task<UnitPriceDto> Handle(GetUnitPriceByDateQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var day = MarketDataDates.Parse(request.Date)!.Value;
        var row = await db.UnitPrices.IgnoreQueryFilters().AsNoTracking()
                      .SingleOrDefaultAsync(
                          price => price.ManagedFundId == fund.Id && price.TenantId == fund.TenantId && price.Date == day, cancellationToken)
                  ?? throw new NotFoundException("Unit price", $"{request.FundId}/{request.Date}");
        return await UnitPriceReader.ItemAsync(db, fund, row, cancellationToken);
    }
}
