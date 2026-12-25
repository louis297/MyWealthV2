using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.ManagedFunds.Valuations.Queries.GetFundValuations;

/// <summary>Fund valuation R1, R25, R28: the fund valuations of one managed fund, newest day first.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundValuationsQuery(
    Guid FundId,
    int Page = 1,
    int PageSize = 20,
    string? From = null,
    string? To = null,
    string? Complete = null,
    Guid? TenantId = null) : IRequest<PagedList<FundValuationSummaryDto>>;

public class GetFundValuationsQueryValidator : AbstractValidator<GetFundValuationsQuery>
{
    public GetFundValuationsQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.From).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"From {MarketDataDates.FormatMessage}");
        RuleFor(query => query.To).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"To {MarketDataDates.FormatMessage}");
        RuleFor(query => query.From)
            .Must((query, from) => !MarketDataDates.FromIsAfterTo(from, query.To))
            .WithMessage("From must not be after To.");
        RuleFor(query => query.Complete)
            .Must(value => value is null || bool.TryParse(value, out _))
            .WithMessage("Complete must be true or false.");
        When(_ => currentUser.Role != UserRole.SystemAdmin, () =>
        {
            RuleFor(query => query.TenantId).Null().WithMessage("TenantId cannot be set.");
        });
    }
}

public class GetFundValuationsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetFundValuationsQuery, PagedList<FundValuationSummaryDto>>
{
    public async Task<PagedList<FundValuationSummaryDto>> Handle(GetFundValuationsQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var query = db.FundValuations.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.ManagedFundId == fund.Id && row.TenantId == fund.TenantId);
        if (MarketDataDates.Parse(request.From) is { } from)
        {
            query = query.Where(row => row.Date >= from);
        }

        if (MarketDataDates.Parse(request.To) is { } to)
        {
            query = query.Where(row => row.Date <= to);
        }

        if (bool.TryParse(request.Complete, out var complete))
        {
            query = query.Where(row => row.Complete == complete);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(row => row.Date)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .Select(row => new FundValuationSummaryDto(
                row.Date, row.BaseCurrency, row.Assets, row.Liabilities, row.NetAssetValue, row.Complete, row.IncompleteLines))
            .ToListAsync(cancellationToken);
        return new PagedList<FundValuationSummaryDto>
        {
            Items = items,
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }
}
