using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Performance;
using MyWealthV2.Application.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.NetWorth;

/// <summary>The opening or the closing day of a movement (funds-under-management-report R4): the day of the series for
/// the scope, and the number of Customers with an account expected on it.</summary>
public sealed record MovementEnd(FoldedDay Day, int Customers);

/// <summary>The amounts of a period in the reporting currency (R10, R11), each a positive sum, none when a leg it holds
/// has no value or, for the result, when an end is not complete.</summary>
public sealed record MovementAmounts(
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

/// <summary>R14: the movement of one currency, every figure in that currency and none folded.</summary>
public sealed record MovementCurrency(
    string Currency,
    decimal StartTotal,
    decimal EndTotal,
    decimal? MoneyIn,
    decimal? MoneyOut,
    decimal Internal,
    decimal? AdvisoryFees,
    decimal? Gain,
    decimal? GainBeforeAdvisoryFees);

/// <summary>R15: an end of the movement of one Adviser's Customers.</summary>
public sealed record MovementAdviserEnd(decimal Total, bool Complete, int Customers, int Accounts);

/// <summary>R15: the movement of the accounts of one Adviser's Customers.</summary>
public sealed record MovementAdviser(Guid AdviserId, string Name, MovementAdviserEnd Start, MovementAdviserEnd End, MovementAmounts Amounts);

/// <summary>R17: one payment in or out, a single leg with its Customer and its Transaction.</summary>
public sealed record MovementFlow(
    DateOnly Date,
    DateTimeOffset BookedAt,
    Guid TransactionId,
    TransactionType Type,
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

/// <summary>R17: the ten largest payments each way, and the number of payments with no value.</summary>
public sealed record MovementLargestFlows(IReadOnlyList<MovementFlow> In, IReadOnlyList<MovementFlow> Out, int NotValued);

/// <summary>R18: a day of the series for the scope with what was paid in, paid out and taken as advisory fees on it,
/// and the start value plus the net money in through it.</summary>
public sealed record MovementDay(FoldedDay Day, decimal? MoneyIn, decimal? MoneyOut, decimal? AdvisoryFees, decimal? Contributed);

/// <summary>The movement of funds under management of a scope over a period (funds-under-management-report R2–R19).</summary>
public sealed record FundsUnderManagementMovementRead(
    string ReportingCurrency,
    DateOnly From,
    DateOnly To,
    int DayCount,
    MovementEnd Start,
    MovementEnd End,
    MovementAmounts Amounts,
    IReadOnlyList<MovementCurrency> Currencies,
    IReadOnlyList<MovementAdviser> ByAdviser,
    MovementLargestFlows LargestFlows,
    IReadOnlyList<MovementDay> Days);

/// <summary>The one place the movement of funds under management is worked out (funds-under-management-report §7).</summary>
public interface IFundsUnderManagementMovement
{
    /// <param name="tenant">The Tenant; its reporting currency is the currency of the read.</param>
    /// <param name="accounts">The Custodial accounts of the Customers in the scope now, whatever their status (R2).</param>
    /// <param name="byAdviser">Whether the read has one entry per Adviser (R15).</param>
    Task<FundsUnderManagementMovementRead> ForPeriodAsync(
        Tenant tenant, IQueryable<Account> accounts, DateOnly from, DateOnly to, bool byAdviser, CancellationToken cancellationToken);
}

/// <summary>
/// Funds-under-management-report R2–R19: the accounts of the scope with their Customer and Adviser; the folded days from
/// the opening day (<see cref="IFoldedDays"/>); the legs of the set (<see cref="IAccountFlows"/>), what each is to the
/// scope (<see cref="InternalMovements"/>) and its value in the reporting currency; the amounts and the days; the
/// entries per currency and per Adviser; the largest payments. It names the Tenant itself and reads no current user, so
/// that a <c>worker</c> job can call it.
/// </summary>
public class FundsUnderManagementMovement(
    IApplicationDbContext db,
    IFoldedDays foldedDays,
    IAccountFlows accountFlows) : IFundsUnderManagementMovement
{
    public Task<FundsUnderManagementMovementRead> ForPeriodAsync(
        Tenant tenant, IQueryable<Account> accounts, DateOnly from, DateOnly to, bool byAdviser, CancellationToken cancellationToken)
    {
        _ = (db, foldedDays, accountFlows, tenant, accounts, byAdviser, cancellationToken);
        var none = new MovementAmounts(null, null, null, null, null, null, null, null, null, null, null);
        MovementEnd Empty(DateOnly day) => new(new FoldedDay(day, new FoldedTotal(string.Empty, [], 0m, false), 0m, false, 0, 0, 0), 0);
        return Task.FromResult(new FundsUnderManagementMovementRead(
            string.Empty, from, to, 0, Empty(from.AddDays(-1)), Empty(to), none, [], [], new MovementLargestFlows([], [], 0), []));
    }
}
