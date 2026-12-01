using MyWealthV2.Domain.Tax;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Domain.Ledger;

/// <summary>
/// Period-close R5: the closed period of a Tenant is every instant before the end of its close date, 00:00 UTC of the
/// day after it. With no close date nothing is closed. Reads no clock and no store.
/// </summary>
public static class ClosedPeriod
{
    /// <summary>Whether <paramref name="instant"/> is in the closed period of <paramref name="closedThrough"/>.</summary>
    public static bool Contains(DateOnly? closedThrough, DateTimeOffset instant) =>
        closedThrough is { } day && instant < LedgerDay.End(day);

    /// <summary>
    /// Closed-tax-year R3: whether all of tax year <paramref name="taxYear"/> is in the closed period of
    /// <paramref name="closedThrough"/>, that is, the close date is 31 March of the tax year or later.
    /// </summary>
    public static bool CoversTaxYear(DateOnly? closedThrough, int taxYear) =>
        closedThrough is { } day && TaxYear.End(taxYear) <= LedgerDay.End(day);

    /// <summary>
    /// Closed-day-market-data R3: the instant the closed day <paramref name="day"/> is closed since, the
    /// <c>ChangedAt</c> of the close that last took it into the closed period; none when the day is not closed.
    /// <paramref name="changes"/> are the Tenant's close date changes, oldest first.
    /// </summary>
    public static DateTimeOffset? ClosedSince(
        IReadOnlyList<(DateOnly? ClosedThroughAfter, DateTimeOffset ChangedAt)> changes,
        DateOnly day)
    {
        DateTimeOffset? since = null;
        for (var index = changes.Count - 1; index >= 0; index--)
        {
            if (changes[index].ClosedThroughAfter is not { } closedThrough || closedThrough < day)
            {
                break;
            }

            since = changes[index].ChangedAt;
        }

        return since;
    }

    /// <summary>The first instant of the open period: 00:00 UTC of the day after <paramref name="closedThrough"/>.</summary>
    public static DateTimeOffset OpensAt(DateOnly closedThrough) => LedgerDay.End(closedThrough);
}
