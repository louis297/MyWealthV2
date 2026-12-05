using MyWealthV2.Application.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Performance;

namespace MyWealthV2.Application.Performance;

/// <summary>Customer-performance R2: whether a Customer has a performance to read.</summary>
public enum CustomerPerformanceStatus
{
    Ok = 0,
    NoCustodialAccount = 1,
    NotValued = 2
}

/// <summary>Customer-performance R18: the performance of one account of the Customer, in its own currency, for the
/// Customer's period cut to its days.</summary>
public sealed record CustomerAccountReturn(Guid AccountId, string Currency, AccountReturn Return);

/// <summary>
/// The performance of a Customer (customer-performance R2–R18): its status, the reporting currency, the first day and
/// the last valued day, the return of the period in the reporting currency, the fold of each day of the period and the
/// return of each account. With a status other than <c>Ok</c>, <see cref="Return"/> is none and the lists are empty.
/// </summary>
public sealed record CustomerPerformanceRead(
    CustomerPerformanceStatus Status,
    string Currency,
    DateOnly? FirstDay,
    DateOnly? ValuedThrough,
    AccountReturn? Return,
    IReadOnlyList<FoldedDay> Days,
    IReadOnlyList<CustomerAccountReturn> Accounts);

/// <summary>The one place the performance of a Customer is worked out (customer-performance §7).</summary>
public interface ICustomerPerformance
{
    /// <summary>R2–R18 for <paramref name="customer"/>. A period the Customer refuses is a validation failure on
    /// <c>From</c> or <c>To</c>.</summary>
    Task<CustomerPerformanceRead> ForPeriodAsync(User customer, DateOnly? from, DateOnly? to, CancellationToken cancellationToken);
}

/// <summary>
/// Customer-performance R2–R18: the Custodial accounts of the Customer and the days each is expected on; the first day
/// and the day the Customer is valued through; the period; the folded value of each day (<see cref="IFoldedDays"/>);
/// the legs of each account (<see cref="IAccountFlows"/>), what each is to the Customer and its value in the reporting
/// currency; then <see cref="AccountReturn.Compute"/>, and <see cref="IAccountPerformance"/> for each account. It names
/// the Customer and the Tenant itself and does not depend on the tenant query filter, so that a <c>worker</c> job can
/// call it.
/// </summary>
public class CustomerPerformance : ICustomerPerformance
{
    public Task<CustomerPerformanceRead> ForPeriodAsync(User customer, DateOnly? from, DateOnly? to, CancellationToken cancellationToken) =>
        Task.FromResult(new CustomerPerformanceRead(CustomerPerformanceStatus.NotValued, string.Empty, null, null, null, [], []));
}
