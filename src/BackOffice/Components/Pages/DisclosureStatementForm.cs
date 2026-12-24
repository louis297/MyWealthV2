namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>A section of the form with its text and its checkbox (BO-DS10 to BO-DS12).</summary>
public sealed class DisclosureSectionRow(DisclosureSectionItem current)
{
    private readonly string _stored = DisclosureStatementForm.Normalise(current.Text);

    private bool _ticked;

    public string Section { get; } = current.Section;

    public string Stage { get; } = current.Stage;

    public string Text { get; set; } = current.Text ?? "";

    public bool HasText => Content.Length > 0;

    /// <summary>BO-DS11: a section that has no text in the current version and has one here.</summary>
    public bool IsFirstText => HasText && _stored.Length == 0;

    /// <summary>Whether a person decides on the checkbox: the section has a text now and has one here.</summary>
    public bool CanTick => HasText && _stored.Length > 0;

    /// <summary>What a person ticked is kept while the text is away.</summary>
    public bool Ticked
    {
        get => IsFirstText || (CanTick && _ticked);
        set
        {
            if (CanTick)
            {
                _ticked = value;
            }
        }
    }

    public bool IsAnother => Content != _stored;

    public bool LosesItsText => _stored.Length > 0 && !HasText;

    public int Left => DisclosureStatementForm.TextLength - Text.Trim().Length;

    public bool IsTooLong => Left < 0;

    private string Content => DisclosureStatementForm.Normalise(Text);
}

/// <summary>Back-office-disclosure "The form of a new version" (BO-DS10 to BO-DS14): the document of a new version, the checks the
/// page makes itself, what the step says, and the body.</summary>
public sealed class DisclosureStatementForm
{
    public const int TextLength = 4000;

    public const int NoteLength = 1000;

    private DisclosureStatementForm(DisclosureStatementItem current)
    {
        Replaces = current.Version;
        Rows = current.Sections.Select(section => new DisclosureSectionRow(section)).ToList();
    }

    /// <summary>The number of the version the form started from, 0 while the firm has none.</summary>
    public int Replaces { get; }

    /// <summary>The seven sections in the order of the read.</summary>
    public IReadOnlyList<DisclosureSectionRow> Rows { get; }

    public string ChangeNote { get; set; } = "";

    public int NoteLeft => NoteLength - ChangeNote.Trim().Length;

    /// <summary>BO-DS12: a text is another or a checkbox is ticked. The note alone is no change.</summary>
    public bool IsChanged => Rows.Any(row => row.IsAnother || row.Ticked);

    public bool HasProblem => NoteLeft < 0 || Rows.Any(row => row.IsTooLong);

    /// <summary>Whether Save shows the step.</summary>
    public bool CanGoOn => IsChanged && !HasProblem;

    public static DisclosureStatementForm From(DisclosureStatementItem current) => new(current);

    /// <summary>BO-DS13: what the write does, as far as it applies. <paramref name="adviceNeedsDisclosure"/> is the setting of the
    /// Tenant.</summary>
    public IReadOnlyList<string> Step(bool adviceNeedsDisclosure)
    {
        var ticked = Rows.Where(row => row.Ticked).ToList();
        var changedUnticked = Rows.Where(row => row.HasText && row.IsAnother && !row.Ticked).ToList();
        var losing = Rows.Where(row => row.LosesItsText).ToList();
        var firstStage = Rows.Where(row => row.Stage == DisclosureSectionItem.NatureAndScope).ToList();
        var firstStageIsEmpty = !firstStage.Any(row => row.HasText);

        var sentences = new List<string>
        {
            DisclosureText.Becomes(Replaces + 1),
            ticked.Count > 0 ? DisclosureText.ChangedMaterially(Names(ticked)) : DisclosureText.NothingChangedMaterially
        };
        if (changedUnticked.Count > 0)
        {
            sentences.Add(DisclosureText.AnotherText(Names(changedUnticked)));
        }

        if (losing.Count > 0)
        {
            sentences.Add(DisclosureText.NoTextAnyMore(Names(losing)));
        }

        if (firstStageIsEmpty)
        {
            sentences.Add(DisclosureText.FirstStageIsEmpty);
        }

        if (adviceNeedsDisclosure && (firstStageIsEmpty || firstStage.Any(row => row.Ticked)))
        {
            sentences.Add(DisclosureText.SettingIsOn);
        }

        sentences.Add(DisclosureText.NothingIsSent);
        return sentences;
    }

    /// <summary>BO-DS14: each section that has a text, and the ticked ones.</summary>
    public DisclosureStatementInput ToBody() => new(
        Replaces,
        Rows.Where(row => row.HasText).Select(row => new DisclosureSectionInput(row.Section, row.Text.Trim())).ToList(),
        Rows.Where(row => row.Ticked).Select(row => row.Section).ToList(),
        string.IsNullOrWhiteSpace(ChangeNote) ? null : ChangeNote.Trim());

    private static string Names(IEnumerable<DisclosureSectionRow> rows) => DisclosureText.Sections(rows.Select(row => row.Section));

    /// <summary>A text as it is compared: without the spaces around it, and with one kind of line end, since a browser changes
    /// them.</summary>
    internal static string Normalise(string? text) => (text ?? "").ReplaceLineEndings("\n").Trim();
}
