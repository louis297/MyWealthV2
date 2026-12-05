using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Application.NetWorth;

namespace MyWealthV2.Application.Performance.Queries.GetCustomerPerformance;

/// <summary>Customer-performance R1, R19–R21: the returns of all Custodial accounts of one Customer over a period of
/// days, in the Tenant's reporting currency.</summary>
[Authorize(Policy = Policies.AccountsRead)]
public record GetCustomerPerformanceQuery(Guid CustomerId, string? From, string? To) : IRequest<CustomerPerformanceDto>;

/// <summary>R5: <c>from</c> and <c>to</c> are optional <c>yyyy-MM-dd</c> dates; the days of the Customer are checked by
/// <see cref="CustomerPerformance"/>.</summary>
public class GetCustomerPerformanceQueryValidator : AbstractValidator<GetCustomerPerformanceQuery>
{
    public GetCustomerPerformanceQueryValidator()
    {
        RuleFor(query => query.From).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"From {MarketDataDates.FormatMessage}");
        RuleFor(query => query.To).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"To {MarketDataDates.FormatMessage}");
    }
}

public class GetCustomerPerformanceQueryHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    ICurrencyCatalog currencies,
    ICustomerPerformance performance) : IRequestHandler<GetCustomerPerformanceQuery, CustomerPerformanceDto>
{
    public async Task<CustomerPerformanceDto> Handle(GetCustomerPerformanceQuery request, CancellationToken cancellationToken)
    {
        // R1: found as GET /users/customers/{id}/net-worth finds the Customer; any other is 404.
        var customer = await AccountScope.ReadableCustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var read = await performance.ForPeriodAsync(
            customer, MarketDataDates.Parse(request.From), MarketDataDates.Parse(request.To), cancellationToken);
        if (read.Return is not { } result)
        {
            return new CustomerPerformanceDto(
                customer.PublicId, read.Currency, read.Status.ToString(), null, null, null, null, null, null, null, null, null, null, [], [], [], []);
        }

        var days = result.Days.Zip(read.Days, (day, folded) => new CustomerPerformanceDayDto(
                day.Date,
                folded.Total,
                day.Complete,
                folded.Accounts,
                folded.IncompleteAccounts,
                folded.MissingAccounts,
                folded.Fold.Lines.Select(line => FoldLineDto.From(line, Places, read.Currency)).ToList(),
                day.MoneyIn,
                day.MoneyOut,
                day.AdvisoryFee,
                day.Contributed,
                day.Status.ToString(),
                day.Factor,
                day.GrossFactor,
                day.Index,
                day.GrossIndex))
            .ToList();

        return new CustomerPerformanceDto(
            customer.PublicId,
            read.Currency,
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
            read.Accounts.Select(entry => new CustomerAccountPerformanceDto(
                entry.AccountId,
                entry.Currency,
                entry.Return.From,
                entry.Return.To,
                entry.Return.DayCount,
                entry.Return.StartValue,
                entry.Return.EndValue,
                PerformanceDtos.Amounts(entry.Return.Amounts),
                PerformanceDtos.TimeWeighted(entry.Return.TimeWeighted),
                PerformanceDtos.MoneyWeighted(entry.Return))).ToList(),
            result.Flows.Select(flow => new CustomerPerformanceFlowDto(
                flow.Date,
                flow.TransactionId,
                flow.AccountId!.Value,
                flow.Type.ToString(),
                flow.Effect.ToString(),
                flow.Currency!,
                flow.AccountAmount,
                flow.Amount,
                flow.InstrumentId,
                flow.Quantity,
                flow.ValuedFrom?.ToString())).ToList(),
            days);
    }

    private int Places(string currency) =>
        currencies.TryGet(currency)?.DecimalPlaces
        ?? throw new InvalidOperationException($"Currency {currency} is not in the catalog.");
}
