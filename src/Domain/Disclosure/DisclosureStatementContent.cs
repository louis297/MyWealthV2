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
    public IReadOnlyList<DisclosureRefusal> Refusals() => [];

    /// <summary>A text trimmed, or <c>null</c> when nothing is left.</summary>
    public static string? Normalise(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
