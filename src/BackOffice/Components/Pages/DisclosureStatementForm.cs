namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>A section of the form with its text and its checkbox (BO-DS10 to BO-DS12).</summary>
public sealed class DisclosureSectionRow(DisclosureSectionItem current)
{
    public string Section { get; } = current.Section;

    public string Stage { get; } = current.Stage;

    public string Text { get; set; } = "";

    public bool IsFirstText => false;

    public bool CanTick => false;

    public bool Ticked { get; set; }

    public int Left => 0;

    public bool IsTooLong => false;
}

/// <summary>Back-office-disclosure "The form of a new version" (BO-DS10 to BO-DS14): the document of a new version and the checks
/// the page makes itself.</summary>
public sealed class DisclosureStatementForm
{
    public const int TextLength = 0;

    public const int NoteLength = 0;

    private DisclosureStatementForm(DisclosureStatementItem current) =>
        Rows = current.Sections.Select(section => new DisclosureSectionRow(section)).ToList();

    public int Replaces => -1;

    public IReadOnlyList<DisclosureSectionRow> Rows { get; }

    public string ChangeNote { get; set; } = "";

    public int NoteLeft => 0;

    public bool IsChanged => false;

    public bool CanGoOn => false;

    public static DisclosureStatementForm From(DisclosureStatementItem current) => new(current);
}
