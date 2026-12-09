namespace MyWealthV2.Application.NetWorth;

/// <summary>The movement of funds under management of a scope over a period (funds-under-management-report R19).</summary>
public sealed record FundsUnderManagementMovementDto(
    string ReportingCurrency,
    DateOnly From,
    DateOnly To,
    int DayCount,
    MovementEndDto Start,
    MovementEndDto End,
    MovementAmountsDto Amounts,
    IReadOnlyList<MovementCurrencyDto> Currencies,
    IReadOnlyList<MovementAdviserDto> ByAdviser,
    MovementLargestFlowsDto LargestFlows,
    IReadOnlyList<MovementDayDto> Days);

/// <summary>R4: the opening or the closing day, a day of the series with the number of Customers.</summary>
public sealed record MovementEndDto(
    DateOnly Date,
    IReadOnlyList<FoldLineDto> Currencies,
    decimal Total,
    bool Complete,
    int Customers,
    int Accounts,
    int IncompleteAccounts,
    int MissingAccounts);

/// <summary>R10, R11: the amounts of the period in the reporting currency.</summary>
public sealed record MovementAmountsDto(
    decimal? MoneyIn,
    decimal? MoneyOut,
    decimal? NetFlow,
    decimal? WithholdingTax,
    decimal? AdvisoryFees,
    decimal? TradeFees,
    decimal? Fees,
    decimal? Income,
    decimal? ForeignTax,
    decimal? Gain,
    decimal? GainBeforeAdvisoryFees);

/// <summary>R14: one currency, every figure in it.</summary>
public sealed record MovementCurrencyDto(
    string Currency,
    decimal StartTotal,
    decimal EndTotal,
    decimal? MoneyIn,
    decimal? MoneyOut,
    decimal Internal,
    decimal? AdvisoryFees,
    decimal? Gain,
    decimal? GainBeforeAdvisoryFees);

/// <summary>R15: an end of one Adviser's entry.</summary>
public sealed record MovementAdviserEndDto(decimal Total, bool Complete, int Customers, int Accounts);

/// <summary>R15: one Adviser's entry.</summary>
public sealed record MovementAdviserDto(Guid AdviserId, string Name, MovementAdviserEndDto Start, MovementAdviserEndDto End, MovementAmountsDto Amounts);

/// <summary>R17: one payment.</summary>
public sealed record MovementFlowDto(
    DateOnly Date,
    Guid TransactionId,
    string Type,
    Guid CustomerId,
    string CustomerName,
    Guid AccountId,
    string AccountName,
    Guid? AdviserId,
    string Currency,
    decimal? Amount,
    decimal Value,
    Guid? InstrumentId,
    decimal? Quantity);

/// <summary>R17: the largest payments each way.</summary>
public sealed record MovementLargestFlowsDto(IReadOnlyList<MovementFlowDto> In, IReadOnlyList<MovementFlowDto> Out, int NotValued);

/// <summary>R18: a day of the series with its payments and the contributed value.</summary>
public sealed record MovementDayDto(
    DateOnly Date,
    IReadOnlyList<FoldLineDto> Currencies,
    decimal Total,
    bool Complete,
    int Accounts,
    int IncompleteAccounts,
    int MissingAccounts,
    decimal? MoneyIn,
    decimal? MoneyOut,
    decimal? AdvisoryFees,
    decimal? Contributed);
