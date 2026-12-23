using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Domain.Disclosure;

/// <summary>A section of a write as it was sent: the section, <c>null</c> when its name is none of the seven, and its text or
/// none.</summary>
public sealed record DisclosureSectionEntry(DisclosureSection? Section, string? Text);

/// <summary>
/// Advice-disclosure R6, R8, R9: what one write of a disclosure statement carries, as it was sent: the sections, the names of
/// those it changes materially, and the note on what it changes. A name that is none of the seven is <c>null</c> here, and so is
/// a list that was not sent; <see cref="Refusals"/> says what cannot be stored.
/// </summary>
public sealed class DisclosureStatementContent(
    IReadOnlyList<DisclosureSectionEntry>? sections, IReadOnlyList<DisclosureSection?>? materialChanges, string? changeNote)
{
    public const int TextMaxLength = 4000;

    public const int ChangeNoteMaxLength = 1000;

    public const string SectionsMessage =
        "Sections must be a list of the sections Products, Limits, Reliability, Fees, Conflicts, Complaints and Duties, each at most once, with a text of at most 4000 characters.";

    public const string MaterialChangesMessage =
        "MaterialChanges must be a list of sections that have a text in this version, each at most once.";

    public const string ChangeNoteMessage = "ChangeNote must be at most 1000 characters.";

    public IReadOnlyList<DisclosureSectionEntry>? Sections { get; } = sections;

    public IReadOnlyList<DisclosureSection?>? MaterialChanges { get; } = materialChanges;

    public string? ChangeNote { get; } = changeNote;

    /// <summary>R6, R8, R9: what of the shape cannot be stored, each key once; empty when it can.</summary>
    public IReadOnlyList<DisclosureRefusal> Refusals()
    {
        var refusals = new List<DisclosureRefusal>();
        if (Sections is null
            || Sections.Any(entry => entry.Section is null || Normalise(entry.Text)?.Length > TextMaxLength)
            || Repeats(Sections.Select(entry => entry.Section)))
        {
            refusals.Add(new DisclosureRefusal(nameof(Sections), SectionsMessage));
        }

        if (MaterialChanges is null
            || MaterialChanges.Any(section => section is null || TextOf(section.Value) is null)
            || Repeats(MaterialChanges))
        {
            refusals.Add(new DisclosureRefusal(nameof(MaterialChanges), MaterialChangesMessage));
        }

        if (Normalise(ChangeNote)?.Length > ChangeNoteMaxLength)
        {
            refusals.Add(new DisclosureRefusal(nameof(ChangeNote), ChangeNoteMessage));
        }

        return refusals;
    }

    /// <summary>R6: the text of a section as it is stored, or none.</summary>
    public string? TextOf(DisclosureSection section) =>
        Normalise(Sections?.FirstOrDefault(entry => entry.Section == section)?.Text);

    /// <summary>A text trimmed, or <c>null</c> when nothing is left.</summary>
    public static string? Normalise(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static bool Repeats(IEnumerable<DisclosureSection?> sections) =>
        sections.GroupBy(section => section).Any(group => group.Count() > 1);
}
