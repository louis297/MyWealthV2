using MyWealthV2.Application.NetWorth;

namespace MyWealthV2.Application.Performance;

/// <summary>Customer-performance R20: the performance of a Customer over a period, in the reporting currency. With a
/// <see cref="Status"/> other than <c>Ok</c>, every field after it is null and the lists are empty.</summary>
public sealed record CustomerPerformanceDto(
    Guid CustomerId,
    string Currency,
    string Status,
    DateOnly? From,
    DateOnly? To,
    int? DayCount,
    DateOnly? FirstDay,
    DateOnly? ValuedThrough,
    decimal? StartValue,
    decimal? EndValue,
    PerformanceAmountsDto? Amounts,
    TimeWeightedReturnDto? TimeWeighted,
    MoneyWeightedReturnDto? MoneyWeighted,
    IReadOnlyList<ReturnMonthDto> Months,
    IReadOnlyList<CustomerAccountPerformanceDto> Accounts,
    IReadOnlyList<CustomerPerformanceFlowDto> Flows,
    IReadOnlyList<CustomerPerformanceDayDto> Days);

/// <summary>R18, R20: the return of one account beside the total, in the account's own currency, over its days.</summary>
public sealed record CustomerAccountPerformanceDto(
    Guid AccountId,
    string Currency,
    DateOnly From,
    DateOnly To,
    int DayCount,
    decimal? StartValue,
    decimal? EndValue,
    PerformanceAmountsDto Amounts,
    TimeWeightedReturnDto TimeWeighted,
    MoneyWeightedReturnDto MoneyWeighted);

/// <summary>R21: a leg that is an external flow in the net or the gross figures, or an internal movement.
/// <c>currency</c> and <c>amount</c> are the Account's; <c>value</c> is in the reporting currency.</summary>
public sealed record CustomerPerformanceFlowDto(
    DateOnly Date,
    Guid TransactionId,
    Guid AccountId,
    string Type,
    string Effect,
    string Currency,
    decimal? Amount,
    decimal? Value,
    Guid? InstrumentId,
    decimal? Quantity,
    string? ValuedFrom);

/// <summary>R21: one day of the period with its fold, and its contributed value (performance-report R4).</summary>
public sealed record CustomerPerformanceDayDto(
    DateOnly Date,
    decimal? Value,
    bool Complete,
    int Accounts,
    int IncompleteAccounts,
    int MissingAccounts,
    IReadOnlyList<FoldLineDto> Currencies,
    decimal? MoneyIn,
    decimal? MoneyOut,
    decimal? AdvisoryFee,
    decimal? Contributed,
    string Status,
    decimal? Factor,
    decimal? GrossFactor,
    decimal? Index,
    decimal? GrossIndex);
