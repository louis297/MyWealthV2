namespace MyWealthV2.Domain.Valuations;

/// <summary>
/// The position of a day (docs/features/account-valuation.md R3, R4): the cash and the ledger quantity of each
/// Instrument at the end of <see cref="Day"/>, from the legs booked before <see cref="LedgerDay.End"/>. An Instrument
/// whose quantity is 0 has no line. <see cref="CutAt"/> is the instant the position was cut at, which R18 compares the
/// <c>bookedAt</c> of an entitlement posting with: the end of the day for a position of a day, the start or end of a
/// tax year for the tax year read (docs/features/tax-year-events.md R22).
/// </summary>
public sealed record AccountPosition(DateOnly Day, decimal Cash, IReadOnlyList<PositionLine> Lines, DateTimeOffset CutAt)
{
    /// <summary>A position of a day: cut at <see cref="LedgerDay.End"/> of <paramref name="day"/>.</summary>
    public AccountPosition(DateOnly day, decimal cash, IReadOnlyList<PositionLine> lines)
        : this(day, cash, lines, LedgerDay.End(day))
    {
    }
}

/// <summary>One Instrument of a position with the sum of its security legs: the ledger quantity, and what the position
/// knows of its cost (cost-on-a-past-day §5). <paramref name="Cost"/> is none for a position built without cost (R26).</summary>
public sealed record PositionLine(int InstrumentId, decimal LedgerQuantity, PositionCost? Cost = null);

/// <summary>
/// Cost-on-a-past-day R9, R10: the cost at the end of the holding walk of one line, cut where the position was cut, in
/// the Instrument's quote currency <paramref name="Currency"/>. <paramref name="Amount"/> is <c>null</c> when the walk
/// has a fault.
/// </summary>
public sealed record PositionCost(decimal? Amount, string Currency);
