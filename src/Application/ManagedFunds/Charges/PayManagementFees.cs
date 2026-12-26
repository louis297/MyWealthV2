using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.ManagedFunds.Charges;

/// <summary>Fund-charges R24: the payment step of one fund in a valuation run.</summary>
public interface IPayManagementFees
{
    /// <summary>Stores the payment of the management fee through the last calendar month that is accrued in full, when it is not
    /// stored yet and is above 0, and starts it. True when a payment was stored. It runs in its own database transaction.</summary>
    Task<bool> PayAsync(ManagedFund fund, ValuationRun run, CancellationToken cancellationToken);
}

public class PayManagementFees : IPayManagementFees
{
    public Task<bool> PayAsync(ManagedFund fund, ValuationRun run, CancellationToken cancellationToken) => Task.FromResult(false);
}
