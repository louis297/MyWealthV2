using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Domain.Disclosure;

/// <summary>
/// Advice-disclosure R18, R19: what the record of a giving carries, as it was sent. A day, a channel or a section that cannot be
/// read is <c>null</c>. <see cref="Refusals"/> says what of the shape cannot be recorded, and <see cref="RefusalsAgainst"/> what
/// the named versions do not allow.
/// </summary>
public sealed record DisclosureLineContent
{
    public const int NoteMaxLength = 1000;

    public const string GivenOnMessage =
        "GivenOn is required and must be a date from 1900-01-01 to the day after the current UTC day, and not before the New Zealand day a named version was written.";

    public const string ChannelMessage = "Channel is required and must be InPerson, Phone, VideoCall, Email, Post or Other.";

    public const string InWritingMessage = "InWriting is required, true or false.";

    public const string WrittenOfferedMessage =
        "WrittenOffered is required, true or false, when InWriting is false, and is not taken when it is true.";

    public const string StatementVersionMessage =
        "StatementVersion must be a version of the firm's disclosure statement. It is required with a section and not taken without one.";

    public const string SectionsMessage =
        "Sections must be a list of sections that have a text in the named version, each at most once. A disclosure line names a section or an adviser.";

    public const string AdviserVersionMessage =
        "AdviserVersion must be a version of the adviser's statement. It is required with AdviserId and not taken without it.";

    public const string NoteMessage = "Note must be at most 1000 characters.";

    /// <summary>The first day a line can name.</summary>
    public static readonly DateOnly EarliestDay = new(1900, 1, 1);

    public DateOnly? GivenOn { get; init; }

    public AdviceChannel? Channel { get; init; }

    public bool? InWriting { get; init; }

    public bool? WrittenOffered { get; init; }

    public int? StatementVersion { get; init; }

    public IReadOnlyList<DisclosureSection?> Sections { get; init; } = [];

    /// <summary>Whether the line names an Adviser, whose statement was given.</summary>
    public bool NamesAdviser { get; init; }

    public int? AdviserVersion { get; init; }

    public string? Note { get; init; }

    /// <summary>What of the shape cannot be recorded, each key once; empty when it can. <paramref name="latestDay"/> is the day
    /// after the current UTC day.</summary>
    public IReadOnlyList<DisclosureRefusal> Refusals(DateOnly latestDay)
    {
        var refusals = new List<DisclosureRefusal>();
        AddIf(!(GivenOn >= EarliestDay && GivenOn <= latestDay), nameof(GivenOn), GivenOnMessage);
        AddIf(Channel is null, nameof(Channel), ChannelMessage);
        AddIf(InWriting is null, nameof(InWriting), InWritingMessage);
        AddIf(InWriting is { } written && written == WrittenOffered.HasValue, nameof(WrittenOffered), WrittenOfferedMessage);
        AddIf(StatementVersion.HasValue != Sections.Count > 0, nameof(StatementVersion), StatementVersionMessage);
        AddIf(
            Sections.Contains(null) || Sections.Distinct().Count() != Sections.Count || (Sections.Count == 0 && !NamesAdviser),
            nameof(Sections),
            SectionsMessage);
        AddIf(AdviserVersion.HasValue != NamesAdviser, nameof(AdviserVersion), AdviserVersionMessage);
        AddIf(DisclosureStatementContent.Normalise(Note)?.Length > NoteMaxLength, nameof(Note), NoteMessage);
        return refusals;

        void AddIf(bool refused, string field, string message)
        {
            if (refused)
            {
                refusals.Add(new DisclosureRefusal(field, message));
            }
        }
    }

    /// <summary>R18: what the versions that the line names do not allow, each null when there is no such version: a version that
    /// does not exist, a section with no text in it, and a day before a version was written.</summary>
    public IReadOnlyList<DisclosureRefusal> RefusalsAgainst(
        DisclosureStatementVersion? statement, AdviserStatementVersion? adviserStatement)
    {
        var refusals = new List<DisclosureRefusal>();
        if (Sections.Count > 0 && statement is null)
        {
            refusals.Add(new DisclosureRefusal(nameof(StatementVersion), StatementVersionMessage));
        }

        if (statement is not null && Sections.Any(section => section is null || statement.SectionOf(section.Value) is null))
        {
            refusals.Add(new DisclosureRefusal(nameof(Sections), SectionsMessage));
        }

        if (NamesAdviser && adviserStatement is null)
        {
            refusals.Add(new DisclosureRefusal(nameof(AdviserVersion), AdviserVersionMessage));
        }

        if (GivenOn < WrittenDay(statement?.WrittenAt) || GivenOn < WrittenDay(adviserStatement?.WrittenAt))
        {
            refusals.Add(new DisclosureRefusal(nameof(GivenOn), GivenOnMessage));
        }

        return refusals;
    }

    private static DateOnly? WrittenDay(DateTimeOffset? at) => at is { } written ? DisclosureDays.Of(written) : null;
}
