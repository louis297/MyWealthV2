using System.Data;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Updates;

/// <summary>Fund-update R45: the quarter ends of a fund that have come, the latest first, and what each one waits for.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundUpdateQuartersQuery(Guid FundId, int Page = 1, int PageSize = 20, Guid? TenantId = null) : IRequest<PagedList<FundUpdateQuarterDto>>;

public class GetFundUpdateQuartersQueryValidator : AbstractValidator<GetFundUpdateQuartersQuery>
{
    public GetFundUpdateQuartersQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetFundUpdateQuartersQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<GetFundUpdateQuartersQuery, PagedList<FundUpdateQuarterDto>>
{
    public async Task<PagedList<FundUpdateQuarterDto>> Handle(GetFundUpdateQuartersQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var state = await FundUpdateState.ReadAsync(db, fund, cancellationToken);
        var ends = state.QuarterEnds(UnitPricingSettingsRules.Today(time));
        var page = ends.Skip((request.Page - 1) * request.PageSize).Take(request.PageSize).ToList();
        var releases = await FundUpdateReleaseReader.CurrentAsync(db, fund, page, cancellationToken);
        return new PagedList<FundUpdateQuarterDto>
        {
            Items =
            [
                .. page.Select(end => (End: end, NotReady: state.NotReady(end)))
                    .Select(row => new FundUpdateQuarterDto(row.End, row.NotReady is null, row.NotReady?.ToString(), releases.GetValueOrDefault(row.End)))
            ],
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = ends.Count
        };
    }
}

/// <summary>Fund-update R17, R45: the figures of a quarter end of a fund, as they are worked out now.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundUpdateFiguresQuery(Guid FundId, string QuarterEnd, Guid? TenantId = null) : IRequest<FundUpdateDto>;

public class GetFundUpdateFiguresQueryValidator : AbstractValidator<GetFundUpdateFiguresQuery>
{
    public GetFundUpdateFiguresQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.QuarterEnd).Must(day => MarketDataDates.Parse(day) is not null).WithMessage($"QuarterEnd {MarketDataDates.FormatMessage}");
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetFundUpdateFiguresQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, ICurrencyCatalog currencies, TimeProvider time)
    : IRequestHandler<GetFundUpdateFiguresQuery, FundUpdateDto>
{
    public async Task<FundUpdateDto> Handle(GetFundUpdateFiguresQuery request, CancellationToken cancellationToken)
    {
        FundUpdateDto? item = null;
        await db.ExecuteInTransactionAsync(IsolationLevel.Snapshot, async token => item = await ReadAsync(request, token), cancellationToken);
        return item!;
    }

    private async Task<FundUpdateDto> ReadAsync(GetFundUpdateFiguresQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var state = await FundUpdateState.ReadAsync(db, fund, cancellationToken);
        var quarterEnd = MarketDataDates.Parse(request.QuarterEnd)!.Value;
        if (!state.QuarterEnds(UnitPricingSettingsRules.Today(time)).Contains(quarterEnd))
        {
            throw new NotFoundException("Fund update", request.QuarterEnd);
        }

        var symbol = await db.Instruments.IgnoreQueryFilters().Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id)
            .Select(row => row.Symbol).SingleAsync(cancellationToken);
        var settings = await FundUpdateSettingsReader.FindAsync(db, fund.TenantId, fund.Id, cancellationToken);
        var notReady = state.NotReady(quarterEnd);
        var figures = notReady is null
            ? await FundUpdateFiguresReader.ReadAsync(db, currencies, fund, quarterEnd, settings, cancellationToken)
            : null;
        return FundUpdateDto.Of(
            fund, symbol, quarterEnd, notReady, figures, await FundUpdateSettingsReader.ItemAsync(db, settings, cancellationToken),
            await FundUpdateReleaseReader.HistoryAsync(db, fund, quarterEnd, cancellationToken));
    }
}
