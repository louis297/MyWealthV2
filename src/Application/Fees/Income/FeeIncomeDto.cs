using MyWealthV2.Application.NetWorth;

namespace MyWealthV2.Application.Fees.Income;

/// <summary>The fee income of a scope over a period (fee-income-report R19).</summary>
public sealed record FeeIncomeDto(
    string ReportingCurrency,
    DateOnly From,
    DateOnly To,
    int DayCount,
    FeeIncomeFirmAmountsDto Amounts,
    IReadOnlyList<FeeIncomeCurrencyDto> Currencies,
    IReadOnlyList<FeeIncomeAdviserDto> ByAdviser,
    IReadOnlyList<FeeIncomeCustomerDto> ByCustomer,
    IReadOnlyList<FeeIncomeMonthDto> Charges,
    int NotAccruedAccounts,
    int IncompleteAccruals,
    IReadOnlyList<FeeIncomeManagedFundDto> ManagedFunds,
    int FundsNotAccrued,
    int IncompleteFundAccruals);

/// <summary>R11: the amounts in the reporting currency; an accrued amount has 8 decimals.</summary>
public sealed record FeeIncomeAmountsDto(
    decimal? Accrued,
    decimal? UnpaidAtStart,
    decimal? Billed,
    decimal? Collected,
    decimal? Waived,
    decimal? UnpaidAtEnd,
    decimal? TradeFees,
    decimal? Taken);

/// <summary>R11: the amounts of the scope, with the management fee of the firm's managed funds, which is in no other
/// amount.</summary>
public sealed record FeeIncomeFirmAmountsDto(
    decimal? Accrued,
    decimal? UnpaidAtStart,
    decimal? Billed,
    decimal? Collected,
    decimal? Waived,
    decimal? UnpaidAtEnd,
    decimal? TradeFees,
    decimal? Taken,
    decimal? ManagementFeeAccrued,
    decimal? ManagementFeePaid);

/// <summary>R45: the management fee of one managed fund, in the base currency of the fund.</summary>
public sealed record FeeIncomeManagedFundDto(
    Guid ManagedFundId, string Name, string Currency, decimal PayableAtStart, decimal Accrued, decimal Paid, decimal PayableAtEnd);

/// <summary>R12: the line of a currency in the fold of an end, without a total.</summary>
public sealed record FeeIncomeRateDto(string Status, FoldRateDto? Fx);

/// <summary>R12, R17: the fee income of one currency, in that currency.</summary>
public sealed record FeeIncomeCurrencyDto(
    string Currency,
    decimal Accrued,
    decimal UnpaidAtStart,
    decimal Billed,
    decimal Collected,
    decimal Waived,
    decimal UnpaidAtEnd,
    decimal TradeFees,
    decimal Taken,
    decimal CollectedToDate,
    decimal TradeFeesToDate,
    decimal TakenToDate,
    FeeIncomeRateDto StartRate,
    FeeIncomeRateDto EndRate);

/// <summary>R13: the fee income of one Adviser's Customers.</summary>
public sealed record FeeIncomeAdviserDto(Guid AdviserId, string Name, int Customers, FeeIncomeAmountsDto Amounts);

/// <summary>R15: the fee income of one Customer.</summary>
public sealed record FeeIncomeCustomerDto(Guid CustomerId, string Name, Guid? AdviserId, FeeIncomeAmountsDto Amounts);

/// <summary>R16: the charges of one month and currency, as they are now.</summary>
public sealed record FeeIncomeMonthDto(string Month, string Currency, int Count, decimal Billed, decimal Collected, decimal Waived, decimal Unpaid);
