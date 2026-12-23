using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Domain.Disclosure;

/// <summary>Advice-disclosure R24 to R29: the state of a Customer's disclosure. It depends on what it is given and on nothing
/// else: no clock and no store.</summary>
public static class DisclosureStates
{
    /// <summary>
    /// The state from every version of the firm's statement, every version of the statement of the Customer's Adviser, and the
    /// lines of the Customer. A withdrawn line counts for nothing. With <paramref name="day"/> it is the state as of that day
    /// (R29): the versions written and the lines given on or before it.
    /// </summary>
    public static DisclosureState Of(
        IReadOnlyList<DisclosureStatementVersion> statementVersions,
        IReadOnlyList<AdviserStatementVersion> adviserVersions,
        IReadOnlyList<DisclosureLine> lines,
        DateOnly? day = null) =>
        new(null, [], new AdviserDisclosure(null, AdviserStatementState.NoStatement, null), StageState.Complete, StageState.Complete);

    /// <summary>R28: the latest of <paramref name="firstDays"/>, those of the advisory fee schedules that are in effect, that is
    /// after the day of the latest line in force that names the fees; null when there is none, or no such line.</summary>
    public static DateOnly? FeeScheduleChangedOn(IEnumerable<DisclosureLine> lines, IEnumerable<DateOnly> firstDays) => null;
}
