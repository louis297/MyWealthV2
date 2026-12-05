using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Performance;

namespace MyWealthV2.Application.Performance;

/// <summary>Account-performance R2: whether an Account has a performance to read.</summary>
public enum AccountPerformanceStatus
{
    Ok = 0,
    NotCustodial = 1,
    NotValued = 2
}

/// <summary>The performance of an Account: its status, its first day and last valued day, and the return of the period.</summary>
public sealed record AccountPerformanceRead(
    AccountPerformanceStatus Status, DateOnly? FirstDay, DateOnly? ValuedThrough, AccountReturn? Return);

/// <summary>The one place the performance of an account is worked out (account-performance §7).</summary>
public interface IAccountPerformance
{
    /// <summary>R2–R4: the account, the period and the opening value, the stored valuations and the flows, then
    /// <see cref="AccountReturn.Compute"/>. A period the account refuses is a validation failure on <c>From</c> or <c>To</c>.</summary>
    Task<AccountPerformanceRead> ForPeriodAsync(Account account, DateOnly? from, DateOnly? to, CancellationToken cancellationToken);
}

public class AccountPerformance : IAccountPerformance
{
    public Task<AccountPerformanceRead> ForPeriodAsync(Account account, DateOnly? from, DateOnly? to, CancellationToken cancellationToken) =>
        Task.FromResult(new AccountPerformanceRead(AccountPerformanceStatus.NotValued, null, null, null));
}
