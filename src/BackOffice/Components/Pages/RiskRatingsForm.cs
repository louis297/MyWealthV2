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

    public static readonly IReadOnlyList<string> Bands = [];

    public IReadOnlyList<RiskRatingRow> Rows => [];

    public static RiskRatingsForm From(IReadOnlyList<RiskRatingItem>? stored) => new();

    public bool CanAdd => false;

    public bool CanRemove => false;

    public bool CanMoveUp(int index) => false;

    public bool CanMoveDown(int index) => false;

    public void Add()
    {
    }

    public void Remove(int index)
    {
    }

    public void MoveUp(int index)
    {
    }

    public void MoveDown(int index)
    {
    }

    public void SetBand(RiskRatingRow row, string band)
    {
    }

    public bool CanSave => false;

    public IReadOnlyList<string> NamesTakenOff() => [];

    public string? ConfirmSentence() => null;

    public IReadOnlyList<RiskRatingItem> ToBody() => [];
}
