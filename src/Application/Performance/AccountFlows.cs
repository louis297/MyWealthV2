using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Performance;

namespace MyWealthV2.Application.Performance;

/// <summary>The legs of a period of one Account with their effect and value (account-performance §7).</summary>
public interface IAccountFlows
{
    /// <summary>
    /// Every cash and security leg on <paramref name="account"/> whose Transaction is booked on a day from
    /// <paramref name="from"/> to <paramref name="to"/> and has an effect other than <see cref="LegEffect.None"/>
    /// (R6–R11). With <paramref name="fromFirstDay"/>, a leg booked before <paramref name="from"/> counts on it (R6).
    /// </summary>
    Task<IReadOnlyList<ReturnFlow>> ReadAsync(Account account, DateOnly from, DateOnly to, bool fromFirstDay, CancellationToken cancellationToken);
}

public class AccountFlows : IAccountFlows
{
    public Task<IReadOnlyList<ReturnFlow>> ReadAsync(
        Account account, DateOnly from, DateOnly to, bool fromFirstDay, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ReturnFlow>>([]);
}
