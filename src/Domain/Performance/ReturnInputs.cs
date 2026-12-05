namespace MyWealthV2.Domain.Performance;

/// <summary>A day of a period: the stored total and whether its stored valuation is complete (account-performance R5).
/// <see cref="Total"/> is none only when the day has no stored valuation.</summary>
public sealed record ReturnDay(DateOnly Date, decimal? Total, bool Complete);

/// <summary>
/// One leg of a period with an effect other than <see cref="LegEffect.None"/> (account-performance R7, R26): its day,
/// its effect and its signed amount in the Account's currency, none for a security flow with no value (R9). The other
/// members are what the answer lists of it. In the inputs of a Customer the amount is the leg's value in the reporting
/// currency, none when its currency is not folded on its day (customer-performance R12, R13).
/// </summary>
public sealed record ReturnFlow(DateOnly Date, LegEffect Effect, decimal? Amount)
{
    public DateTimeOffset BookedAt { get; init; }

    public Guid TransactionId { get; init; }

    /// <summary>The Transaction's own type: <c>Reversal</c> for a Reversal.</summary>
    public TransactionType Type { get; init; }

    public Guid? InstrumentId { get; init; }

    public decimal? Quantity { get; init; }

    public ReturnFlowSource? ValuedFrom { get; init; }

    /// <summary>The type the effect was read by: the original's for a Reversal, else the Transaction's own
    /// (account-performance R8). <see cref="LegEffects.ForCustomer"/> reads it.</summary>
    public TransactionType? BasisType { get; init; }

    /// <summary>The Account of the leg, as the performance of a Customer lists it (customer-performance R21).</summary>
    public Guid? AccountId { get; init; }

    /// <summary>The Account's currency, as the performance of a Customer lists it (customer-performance R21).</summary>
    public string? Currency { get; init; }

    /// <summary>The signed amount in the Account's currency, when <see cref="Amount"/> is its value in another
    /// currency: in the inputs of a Customer, <see cref="Amount"/> is the value in the reporting currency
    /// (customer-performance R10, R12).</summary>
    public decimal? AccountAmount { get; init; }
}
