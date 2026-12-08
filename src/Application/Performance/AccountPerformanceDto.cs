namespace MyWealthV2.Application.Performance;

/// <summary>Account-performance R25: the performance of one Account over a period. With a <see cref="Status"/> other
/// than <c>Ok</c>, every field after it is null and <see cref="Months"/>, <see cref="Flows"/> and <see cref="Days"/> are empty.</summary>
public sealed record AccountPerformanceDto(
    Guid AccountId,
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
    IReadOnlyList<PerformanceFlowDto> Flows,
    IReadOnlyList<PerformanceDayDto> Days);

/// <summary>R23: the amounts of the period as positive sums, in the Account's currency. `fees` is advisory fees plus trade fees
/// (customer-statement R28).</summary>
public sealed record PerformanceAmountsDto(
    decimal? MoneyIn,
    decimal? MoneyOut,
    decimal? WithholdingTax,
    decimal? AdvisoryFees,
    decimal? TradeFees,
    decimal? Income,
    decimal? ForeignTax,
    decimal? Gain,
    decimal? GainBeforeAdvisoryFees,
    decimal? Fees);

/// <summary>R13–R18: the time-weighted return, net and gross, with one status.</summary>
public sealed record TimeWeightedReturnDto(
    string Status,
    bool Approximate,
    int BridgedDays,
    int NoCapitalDays,
    decimal? UnlinkedGain,
    ReturnFigureDto Net,
    ReturnFigureDto Gross);

public sealed record ReturnFigureDto(decimal? ReturnPercent, decimal? AnnualisedPercent);

/// <summary>R19–R21: the money-weighted return, net and gross, each with its own status.</summary>
public sealed record MoneyWeightedReturnDto(MoneyWeightedFigureDto Net, MoneyWeightedFigureDto Gross);

public sealed record MoneyWeightedFigureDto(string Status, decimal? ReturnPercent, decimal? AnnualisedPercent);

/// <summary>Performance-report R1–R3: a calendar month of the period with its time-weighted return, net and gross.</summary>
public sealed record ReturnMonthDto(
    string Month,
    DateOnly From,
    DateOnly To,
    int DayCount,
    DateOnly? Through,
    decimal? EndValue,
    decimal? MoneyIn,
    decimal? MoneyOut,
    decimal? AdvisoryFees,
    bool Approximate,
    ReturnMonthFigureDto Net,
    ReturnMonthFigureDto Gross);

public sealed record ReturnMonthFigureDto(decimal? ReturnPercent, decimal? ToDatePercent);

/// <summary>R26: a leg that is an external flow in the net or the gross figures.</summary>
public sealed record PerformanceFlowDto(
    DateOnly Date,
    Guid TransactionId,
    string Type,
    string Effect,
    decimal? Amount,
    Guid? InstrumentId,
    decimal? Quantity,
    string? ValuedFrom);

/// <summary>R26: one day of the period, with its contributed value (performance-report R4).</summary>
public sealed record PerformanceDayDto(
    DateOnly Date,
    decimal? Value,
    bool Complete,
    decimal? MoneyIn,
    decimal? MoneyOut,
    decimal? AdvisoryFee,
    decimal? Contributed,
    string Status,
    decimal? Factor,
    decimal? GrossFactor,
    decimal? Index,
    decimal? GrossIndex);
