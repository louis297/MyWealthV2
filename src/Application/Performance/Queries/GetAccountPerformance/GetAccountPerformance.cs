using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Application.Valuations;

namespace MyWealthV2.Application.Performance.Queries.GetAccountPerformance;

/// <summary>Account-performance R1, R24–R26: the returns of one Account over a period of days.</summary>
[Authorize(Policy = Policies.AccountsRead)]
public record GetAccountPerformanceQuery(Guid AccountId, string? From, string? To) : IRequest<AccountPerformanceDto>;

/// <summary>R3: <c>from</c> and <c>to</c> are optional <c>yyyy-MM-dd</c> dates; the days of the account are checked by
/// <see cref="AccountPerformance"/>.</summary>
public class GetAccountPerformanceQueryValidator : AbstractValidator<GetAccountPerformanceQuery>
{
    public GetAccountPerformanceQueryValidator()
    {
        RuleFor(query => query.From).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"From {MarketDataDates.FormatMessage}");
        RuleFor(query => query.To).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"To {MarketDataDates.FormatMessage}");
    }
}

public class GetAccountPerformanceQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, IAccountPerformance performance)
    : IRequestHandler<GetAccountPerformanceQuery, AccountPerformanceDto>
{
    public async Task<AccountPerformanceDto> Handle(GetAccountPerformanceQuery request, CancellationToken cancellationToken)
    {
        // R1: found as GET /accounts/{id}/valuation finds it; any other Account is 404.
        var account = await ValuationAccounts.FindAsync(db, currentUser, request.AccountId, cancellationToken);
        var read = await performance.ForPeriodAsync(
            account, MarketDataDates.Parse(request.From), MarketDataDates.Parse(request.To), cancellationToken);
        var currency = account.Currency.Trim();
        if (read.Return is not { } result)
        {
            return new AccountPerformanceDto(
                account.PublicId, currency, read.Status.ToString(), null, null, null, null, null, null, null, null, null, null, [], [], []);
        }

        return new AccountPerformanceDto(
            account.PublicId,
            currency,
            read.Status.ToString(),
            result.From,
            result.To,
            result.DayCount,
            read.FirstDay,
            read.ValuedThrough,
            result.StartValue,
            result.EndValue,
            PerformanceDtos.Amounts(result.Amounts),
            PerformanceDtos.TimeWeighted(result.TimeWeighted),
            PerformanceDtos.MoneyWeighted(result),
            PerformanceDtos.Months(result),
            result.Flows.Select(flow => new PerformanceFlowDto(
                flow.Date,
                flow.TransactionId,
                flow.Type.ToString(),
                flow.Effect.ToString(),
                flow.Amount,
                flow.InstrumentId,
                flow.Quantity,
                flow.ValuedFrom?.ToString())).ToList(),
            result.Days.Select(day => new PerformanceDayDto(
                day.Date,
                day.Value,
                day.Complete,
                day.MoneyIn,
                day.MoneyOut,
                day.AdvisoryFee,
                day.Contributed,
                day.Status.ToString(),
                day.Factor,
                day.GrossFactor,
                day.Index,
                day.GrossIndex)).ToList());
    }
}
