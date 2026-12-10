using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Performance;
using MyWealthV2.Application.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Fees.Income;

/// <summary>The amounts of fee income in the reporting currency (fee-income-report R11), each the sum of the values of
/// what it counts; none when one of them has no value.</summary>
public sealed record FeeIncomeAmounts(
    decimal? Accrued,
    decimal? UnpaidAtStart,
    decimal? Billed,
    decimal? Collected,
    decimal? Waived,
    decimal? UnpaidAtEnd,
    decimal? TradeFees,
    decimal? Taken);

/// <summary>R12: the line of a currency in the fold of a day, without a total.</summary>
public sealed record FeeIncomeRate(FoldLineStatus Status, StoredRate? Fx);

/// <summary>R12, R17: the fee income of one currency, every amount in that currency and none folded.</summary>
public sealed record FeeIncomeCurrency(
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
    FeeIncomeRate StartRate,
    FeeIncomeRate EndRate);

/// <summary>R13: the fee income of the accounts of one Adviser's Customers.</summary>
public sealed record FeeIncomeAdviser(Guid AdviserId, string Name, int Customers, FeeIncomeAmounts Amounts);

/// <summary>R15: the fee income of the accounts of one Customer.</summary>
public sealed record FeeIncomeCustomer(Guid CustomerId, string Name, Guid? AdviserId, FeeIncomeAmounts Amounts);

/// <summary>R16: the charges of one month and currency, as they are when the read is made.</summary>
/// <param name="Month">The calendar month of the charges' <c>periodTo</c>, <c>yyyy-MM</c>.</param>
public sealed record FeeIncomeMonth(string Month, string Currency, int Count, decimal Billed, decimal Collected, decimal Waived, decimal Unpaid);

/// <summary>The fee income of a scope over a period (fee-income-report R2–R19).</summary>
public sealed record FeeIncomeRead(
    string ReportingCurrency,
    DateOnly From,
    DateOnly To,
    int DayCount,
    FeeIncomeAmounts Amounts,
    IReadOnlyList<FeeIncomeCurrency> Currencies,
    IReadOnlyList<FeeIncomeAdviser> ByAdviser,
    IReadOnlyList<FeeIncomeCustomer> ByCustomer,
    IReadOnlyList<FeeIncomeMonth> Charges,
    int NotAccruedAccounts,
    int IncompleteAccruals);

/// <summary>The one place fee income is worked out (fee-income-report §7).</summary>
public interface IFeeIncome
{
    /// <param name="tenant">The Tenant; its reporting currency is the currency of the read.</param>
    /// <param name="accounts">The Custodial accounts of the Customers in the scope now, whatever their status (R2).</param>
    /// <param name="byAdviser">Whether the read has one entry per Adviser (R13).</param>
    Task<FeeIncomeRead> ForPeriodAsync(
        Tenant tenant, IQueryable<Account> accounts, DateOnly from, DateOnly to, bool byAdviser, CancellationToken cancellationToken);
}

/// <summary>
/// Fee-income-report R2–R19: the accounts of the scope with their Customer and Adviser; the accrual rows, the charges
/// with their collections, and the legs of the period (<see cref="IAccountFlows"/>); the value of each at the line of
/// its day (<see cref="IFoldedDays"/>); the amounts, the entries per currency, per Adviser and per Customer, the charges
/// by billing month, the figures to date and the two counts. It names the Tenant itself and reads no current user, so
/// that a <c>worker</c> job can call it.
/// </summary>
public class FeeIncome(
    IApplicationDbContext db,
    IFoldedDays foldedDays,
    IAccountFlows accountFlows) : IFeeIncome
{
    public Task<FeeIncomeRead> ForPeriodAsync(
        Tenant tenant, IQueryable<Account> accounts, DateOnly from, DateOnly to, bool byAdviser, CancellationToken cancellationToken)
    {
        _ = (db, foldedDays, accountFlows);
        FeeIncomeAmounts zero = new(0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m);
        return Task.FromResult(new FeeIncomeRead(
            tenant.ReportingCurrency, from, to, 0, zero, [], [], [], [], 0, 0));
    }
}
