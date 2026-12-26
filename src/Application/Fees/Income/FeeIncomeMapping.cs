using MyWealthV2.Application.NetWorth;

namespace MyWealthV2.Application.Fees.Income;

/// <summary>The item of fee income (fee-income-report R19) from its read.</summary>
public static class FeeIncomeMapping
{
    public static FeeIncomeDto ToDto(FeeIncomeRead read)
    {
        ArgumentNullException.ThrowIfNull(read);
        static FeeIncomeRateDto Rate(FeeIncomeRate rate) => new(
            rate.Status.ToString(),
            rate.Fx is { } fx ? new FoldRateDto(fx.Rate / 1.000000000000000000000000000000000m, fx.AsOfDate, fx.Source) : null);

        return new FeeIncomeDto(
            read.ReportingCurrency,
            read.From,
            read.To,
            read.DayCount,
            FirmAmounts(read),
            read.Currencies.Select(row => new FeeIncomeCurrencyDto(
                    row.Currency, row.Accrued, row.UnpaidAtStart, row.Billed, row.Collected, row.Waived, row.UnpaidAtEnd, row.TradeFees,
                    row.Taken, row.CollectedToDate, row.TradeFeesToDate, row.TakenToDate, Rate(row.StartRate), Rate(row.EndRate)))
                .ToList(),
            read.ByAdviser.Select(entry => new FeeIncomeAdviserDto(entry.AdviserId, entry.Name, entry.Customers, Amounts(entry.Amounts))).ToList(),
            read.ByCustomer.Select(entry => new FeeIncomeCustomerDto(entry.CustomerId, entry.Name, entry.AdviserId, Amounts(entry.Amounts))).ToList(),
            read.Charges.Select(row => new FeeIncomeMonthDto(row.Month, row.Currency, row.Count, row.Billed, row.Collected, row.Waived, row.Unpaid))
                .ToList(),
            read.NotAccruedAccounts,
            read.IncompleteAccruals,
            read.ManagedFunds.Funds.Select(fund => new FeeIncomeManagedFundDto(
                    fund.ManagedFundId, fund.Name, fund.Currency, fund.PayableAtStart, fund.Accrued, fund.Paid, fund.PayableAtEnd))
                .ToList(),
            read.ManagedFunds.NotAccrued,
            read.ManagedFunds.IncompleteAccruals);
    }

    private static FeeIncomeFirmAmountsDto FirmAmounts(FeeIncomeRead read)
    {
        var amounts = read.Amounts;
        return new FeeIncomeFirmAmountsDto(
            amounts.Accrued, amounts.UnpaidAtStart, amounts.Billed, amounts.Collected, amounts.Waived, amounts.UnpaidAtEnd, amounts.TradeFees,
            amounts.Taken, read.ManagedFunds.Accrued, read.ManagedFunds.Paid);
    }

    private static FeeIncomeAmountsDto Amounts(FeeIncomeAmounts amounts) => new(
        amounts.Accrued, amounts.UnpaidAtStart, amounts.Billed, amounts.Collected, amounts.Waived, amounts.UnpaidAtEnd, amounts.TradeFees,
        amounts.Taken);
}
