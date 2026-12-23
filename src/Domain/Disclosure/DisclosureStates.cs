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
        DateOnly? day = null)
    {
        var versions = statementVersions.Where(version => IsBy(version.WrittenAt)).OrderBy(version => version.Number).ToList();
        var statement = versions.LastOrDefault();
        var counted = lines.Where(line => line.IsInForce && (day is null || line.GivenOn <= day)).ToList();
        var sections = (statement?.SectionsInOrder() ?? []).Select(row => SectionOf(row, versions, counted)).ToList();
        var adviser = AdviserOf(
            adviserVersions.Where(version => IsBy(version.WrittenAt)).MaxBy(version => version.Number), counted);
        return new DisclosureState(
            statement,
            sections,
            adviser,
            StageOf(sections, DisclosureStage.NatureAndScope, adviser.State == AdviserStatementState.Given),
            StageOf(sections, DisclosureStage.Advice, true));

        bool IsBy(DateTimeOffset writtenAt) => day is null || DisclosureDays.Of(writtenAt) <= day;
    }

    /// <summary>R28: the latest of <paramref name="firstDays"/>, those of the advisory fee schedules that are in effect, that is
    /// after the day of the latest line in force that names the fees; null when there is none, or no such line.</summary>
    public static DateOnly? FeeScheduleChangedOn(IEnumerable<DisclosureLine> lines, IEnumerable<DateOnly> firstDays)
    {
        var given = lines.Where(line => line.IsInForce && Names(line, DisclosureSection.Fees)).Max(line => (DateOnly?)line.GivenOn);
        return firstDays.Where(first => first > given).Max(first => (DateOnly?)first);
    }

    private static SectionDisclosure SectionOf(
        DisclosureStatementSection row, IReadOnlyList<DisclosureStatementVersion> versions, IReadOnlyList<DisclosureLine> lines)
    {
        var given = Latest(lines.Where(line => Names(line, row.Section)), line => line.StatementVersion!.Number);
        var state = given is null ? SectionState.NotGiven
            : given.StatementVersion!.Number >= row.ChangedIn ? SectionState.Given
            : SectionState.Changed;
        var changes = given is null
            ? []
            : versions
                .Where(version => version.Number > given.StatementVersion!.Number
                                  && version.SectionOf(row.Section)?.ChangedIn == version.Number)
                .ToList();
        return new SectionDisclosure(row.Section, row.ChangedIn, state, given, changes);
    }

    private static AdviserDisclosure AdviserOf(AdviserStatementVersion? statement, IReadOnlyList<DisclosureLine> lines)
    {
        if (statement is null)
        {
            return new AdviserDisclosure(null, AdviserStatementState.NoStatement, null);
        }

        // R26: a line that names another Adviser counts for nothing here.
        var given = Latest(
            lines.Where(line => line.AdviserStatementVersion?.AdviserId == statement.AdviserId),
            line => line.AdviserStatementVersion!.Number);
        var state = given is null ? AdviserStatementState.NotGiven
            : given.AdviserStatementVersion!.Number >= statement.ChangedIn ? AdviserStatementState.Given
            : AdviserStatementState.Changed;
        return new AdviserDisclosure(statement, state, given);
    }

    /// <summary>R27: a stage with no text has nothing to give and is never complete.</summary>
    private static StageState StageOf(IReadOnlyList<SectionDisclosure> sections, DisclosureStage stage, bool restIsGiven)
    {
        var ofStage = sections.Where(entry => entry.Stage == stage).ToList();
        return restIsGiven && ofStage.Count > 0 && ofStage.TrueForAll(entry => entry.State == SectionState.Given)
            ? StageState.Complete
            : StageState.Incomplete;
    }

    /// <summary>R36: the line of the highest version, the latest day first among equals.</summary>
    private static DisclosureLine? Latest(IEnumerable<DisclosureLine> lines, Func<DisclosureLine, int> version) =>
        lines.OrderByDescending(version).ThenByDescending(line => line.GivenOn).ThenByDescending(line => line.RecordedAt)
            .FirstOrDefault();

    private static bool Names(DisclosureLine line, DisclosureSection section) =>
        line.Sections.Any(row => row.Section == section);
}
