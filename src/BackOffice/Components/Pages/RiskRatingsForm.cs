namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>One row of the table of risk ratings.</summary>
public sealed class RiskRatingRow
{
    public string Name { get; set; } = "";

    public string Band { get; set; } = "Low";

    public bool RequiresEnhanced { get; set; }

    public int? ReviewMonths { get; set; }
}

/// <summary>Back-office-due-diligence "Risk ratings" (BO-D5 to BO-D8): the rows, their moves, the values of a band,
/// the names a Save takes off the list with its confirm step, and the body.</summary>
public sealed class RiskRatingsForm
{
    public const int MaxRows = 10;

    public const int NameLength = 50;

    public static readonly IReadOnlyList<string> Bands = ["Low", "Medium", "High"];

    private const string ConfirmTail =
        "Every approved due diligence record that carries one of these names gets a review reason at the next review check, and has no scheduled review until a person of the firm approves it again with a rating of the list. The reason stays if the name is put back later.";

    private readonly List<RiskRatingRow> _rows;
    private readonly IReadOnlyList<string> _stored;

    private RiskRatingsForm(IReadOnlyList<RiskRatingItem> stored)
    {
        _stored = stored.Select(rating => rating.Name).ToList();
        _rows = stored.Select(rating => new RiskRatingRow
        {
            Name = rating.Name,
            Band = rating.Band,
            RequiresEnhanced = rating.RequiresEnhanced,
            ReviewMonths = rating.ReviewMonths
        }).ToList();
    }

    public IReadOnlyList<RiskRatingRow> Rows => _rows;

    public static RiskRatingsForm From(IReadOnlyList<RiskRatingItem>? stored) => new(stored ?? []);

    public bool CanAdd => _rows.Count < MaxRows;

    public bool CanRemove => _rows.Count > 1;

    public bool CanMoveUp(int index) => index > 0 && index < _rows.Count;

    public bool CanMoveDown(int index) => index >= 0 && index < _rows.Count - 1;

    /// <summary>A row at the end with an empty name and the band Low, with the values of Low.</summary>
    public void Add()
    {
        if (CanAdd)
        {
            _rows.Add(new RiskRatingRow());
        }
    }

    public void Remove(int index)
    {
        if (CanRemove && index >= 0 && index < _rows.Count)
        {
            _rows.RemoveAt(index);
        }
    }

    public void MoveUp(int index)
    {
        if (CanMoveUp(index))
        {
            (_rows[index - 1], _rows[index]) = (_rows[index], _rows[index - 1]);
        }
    }

    public void MoveDown(int index)
    {
        if (CanMoveDown(index))
        {
            (_rows[index + 1], _rows[index]) = (_rows[index], _rows[index + 1]);
        }
    }

    /// <summary>BO-D6: the flag and the months the server gives the band when they are left out
    /// (due-diligence-enhanced R33, due-diligence-review R31).</summary>
    public void SetBand(RiskRatingRow row, string band)
    {
        row.Band = band;
        (row.RequiresEnhanced, row.ReviewMonths) = band switch
        {
            "High" => (true, (int?)12),
            "Medium" => (false, 24),
            _ => (false, null)
        };
    }

    public bool CanSave => _rows.All(row => DueDiligenceLimits.ReviewMonths.Holds(row.ReviewMonths));

    /// <summary>BO-D8: the names of the item that no row carries, compared without regard to case and to spaces at
    /// either end, in the order of the item.</summary>
    public IReadOnlyList<string> NamesTakenOff()
    {
        var kept = _rows.Select(row => row.Name.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return _stored.Where(name => !kept.Contains(name.Trim())).ToList();
    }

    /// <summary>BO-D8: the confirm step of a Save that takes names off, or null when it takes none.</summary>
    public string? ConfirmSentence()
    {
        var names = NamesTakenOff();
        return names.Count == 0 ? null : $"Taken off the list: {string.Join(", ", names)}. {ConfirmTail}";
    }

    /// <summary>BO-D7: the rows in their order, each with all four members.</summary>
    public IReadOnlyList<RiskRatingItem> ToBody() =>
        _rows.Select(row => new RiskRatingItem(
            row.Name.Length > NameLength ? row.Name[..NameLength] : row.Name,
            row.Band,
            row.RequiresEnhanced,
            DueDiligenceLimits.ReviewMonths.Clamp(row.ReviewMonths))).ToList();
}
