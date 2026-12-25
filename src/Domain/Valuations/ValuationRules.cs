namespace MyWealthV2.Domain.Valuations;

/// <summary>The age limit of a price or a rate in a valuation (docs/features/account-valuation.md R11), the last final
/// day, and the days of an Account a valuation run stores (valuation-run R3, closed-day-valuations R4, R5).</summary>
public static class ValuationRules
{
    /// <summary>The most calendar days a price or rate row may be older than the day, the limit of orders R10 and
    /// fx-conversions R10.</summary>
    public const int MaxAgeDays = 4;

    /// <summary>Fund-units R40: the most calendar days the price row of a unit of a managed fund may be older than the day. It
    /// is published two days after its day.</summary>
    public const int UnitPriceMaxAgeDays = 6;

    /// <summary>True when <paramref name="day"/> minus <paramref name="asOfDate"/> is at most <paramref name="maxAgeDays"/>,
    /// <see cref="MaxAgeDays"/> unless the row is the price of a unit of a managed fund.</summary>
    public static bool IsFresh(DateOnly asOfDate, DateOnly day, int maxAgeDays = MaxAgeDays) =>
        day.DayNumber - asOfDate.DayNumber <= maxAgeDays;

    /// <summary>Valuation-run R4: the latest day a stored valuation may be made for on <paramref name="today"/> (UTC).</summary>
    public static DateOnly LastFinalDay(DateOnly today) => today.AddDays(-2);

    /// <summary>Closed-day valuations R4 (valuation-run R3): the first day of an Account.</summary>
    /// <remarks>A Custodial account starts on the UTC day it was created. An External account starts on the earlier of
    /// that day and the UTC day of the earliest <c>bookedAt</c> of a Transaction with a leg on it, a reversed one and a
    /// Reversal too, because a caller can date an entry before the Account was created (backdated-entries R5).</remarks>
    public static DateOnly FirstDay(CustodyMode custodyMode, DateTimeOffset created, DateTimeOffset? earliestBookedAt)
    {
        var createdDay = LedgerDay.Of(created);
        return custodyMode == CustodyMode.External && earliestBookedAt is { } earliest && LedgerDay.Of(earliest) < createdDay
            ? LedgerDay.Of(earliest)
            : createdDay;
    }

    /// <summary>Closed-day valuations R5 (valuation-run R3): the last day of an Account for a run through
    /// <paramref name="throughDate"/>, or none.</summary>
    public static DateOnly? LastDay(
        CustodyMode custodyMode,
        AccountStatus status,
        DateOnly throughDate,
        DateOnly? closedThrough,
        DateTimeOffset? closureCompletedAt,
        DateOnly firstDay,
        DateTimeOffset? latestBookedAt)
    {
        if (custodyMode == CustodyMode.Custodial)
        {
            // Valuation-run R3: a Closed account ends on the day its latest completed closure completed.
            return status == AccountStatus.Closed && closureCompletedAt is { } completed && LedgerDay.Of(completed) < throughDate
                ? LedgerDay.Of(completed)
                : throughDate;
        }

        // R3: an External account is stored only for a closed day, so with no close date it has no last day.
        if (closedThrough is not { } closed)
        {
            return null;
        }

        var last = Earlier(throughDate, closed);
        if (status == AccountStatus.Closed)
        {
            // A Closed account takes no Transaction, so every day after its latest one is empty.
            last = Earlier(last, latestBookedAt is { } latest ? LedgerDay.Of(latest) : firstDay);
        }

        return last;
    }

    private static DateOnly Earlier(DateOnly first, DateOnly second) => first < second ? first : second;
}
