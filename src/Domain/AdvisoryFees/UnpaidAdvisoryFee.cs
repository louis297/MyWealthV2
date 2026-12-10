namespace MyWealthV2.Domain.AdvisoryFees;

/// <summary>One collection of an advisory fee charge: the amount a <c>Fee</c> Transaction took, positive, and when it
/// was booked.</summary>
public sealed record AdvisoryFeeCollection(decimal Amount, DateTimeOffset BookedAt);

/// <summary>
/// Fee-income-report R8: the unpaid part of an advisory fee charge at a past instant, from the times of the charge, of
/// its collections and of its waiver, each written once. Reads no clock and no store.
/// </summary>
public static class UnpaidAdvisoryFee
{
    /// <summary>
    /// The unpaid part of a charge just before <paramref name="instant"/>: 0 when it was billed at or after it;
    /// otherwise <paramref name="amount"/>, less the collections booked before it, less <paramref name="waivedAmount"/>
    /// when it was waived before it. The end of a day <c>T</c> is <c>LedgerDay.End(T)</c>.
    /// </summary>
    public static decimal At(
        decimal amount,
        DateTimeOffset chargedAt,
        IReadOnlyList<AdvisoryFeeCollection> collections,
        decimal waivedAmount,
        DateTimeOffset? waivedAt,
        DateTimeOffset instant)
    {
        ArgumentNullException.ThrowIfNull(collections);
        if (chargedAt >= instant)
        {
            return 0m;
        }

        var collected = collections.Where(collection => collection.BookedAt < instant).Sum(collection => collection.Amount);
        var waived = waivedAt is { } waiver && waiver < instant ? waivedAmount : 0m;
        return amount - collected - waived;
    }
}
