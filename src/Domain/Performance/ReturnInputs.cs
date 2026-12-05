namespace MyWealthV2.Domain.Performance;

/// <summary>A day of a period: the stored total and whether its stored valuation is complete (account-performance R5).
/// <see cref="Total"/> is none only when the day has no stored valuation.</summary>
public sealed record ReturnDay(DateOnly Date, decimal? Total, bool Complete);

/// <summary>
/// One leg of a period with an effect other than <see cref="LegEffect.None"/> (account-performance R7, R26): its day,
/// its effect and its signed amount in the Account's currency, none for a security flow with no value (R9). The other
/// members are what the answer lists of it.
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
}
