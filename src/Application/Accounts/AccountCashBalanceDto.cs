namespace MyWealthV2.Application.Accounts;

/// <summary>The cash of one Account: the balance, the cash reserved for open withdrawals and live buy orders, what is
/// available (withdrawals R35, orders R39), the proceeds of sales that have not settled and what can be withdrawn
/// (orders R44), and the unpaid advisory fee (advisory-fee-collection R26).</summary>
public sealed record AccountCashBalanceDto(
    Guid AccountId,
    string Currency,
    decimal CashBalance,
    decimal ReservedCash,
    decimal AvailableCash,
    decimal UnsettledCash,
    decimal WithdrawableCash,
    decimal UnpaidAdvisoryFee);
