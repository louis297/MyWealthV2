namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>Who found a limit breach (docs/features/fund-limits.md R16).</summary>
public enum LimitBreachSource
{
    /// <summary>The checks of the days: they open it, continue it and end it.</summary>
    Measured = 0,

    /// <summary>A person, for a limit that the platform does not measure.</summary>
    Recorded = 1
}

public enum LimitBreachStatus
{
    Open = 0,
    Ended = 1,

    /// <summary>A person was wrong to record it. It is kept, and is in no count and no document.</summary>
    Withdrawn = 2
}

/// <summary>Why a limit breach ended (docs/features/fund-limits.md R15, R17).</summary>
public enum LimitBreachEndReason
{
    BackInside = 0,

    /// <summary>The row has no range any more, or the fund is no longer taxed.</summary>
    LimitRemoved = 1,
    ByPerson = 2
}

/// <summary>
/// The stretch of days on which one limit of a managed fund was outside its range, or a breach that a person recorded
/// (docs/features/fund-limits.md R15 to R18). A measured one is opened, continued and ended by the checks of the days and by nobody
/// else; a recorded one is ended or withdrawn by a person. Never deleted.
/// </summary>
public class FundLimitBreach : BaseEntity
{
    public const int TitleMaxLength = 200;
    public const int DescriptionMaxLength = 2000;
    public const int WithdrawnReasonMaxLength = 500;

    private readonly List<FundLimitBreachAssessment> _assessments = [];

    private FundLimitBreach()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int ManagedFundId { get; private set; }

    public LimitBreachSource Source { get; private set; }

    public FundLimitGroup Group { get; private set; }

    /// <summary><c>null</c> on a recorded breach, as the category, the range and the measures are.</summary>
    public FundLimitKind? Kind { get; private set; }

    public AssetCategory? Category { get; private set; }

    /// <summary>With the description, of a recorded breach only.</summary>
    public string? Title { get; private set; }

    public string? Description { get; private set; }

    public LimitBreachStatus Status { get; private set; }

    public LimitBreachEndReason? EndReason { get; private set; }

    public DateOnly FirstDay { get; private set; }

    /// <summary>The last day the limit was outside; <c>null</c> on a recorded breach that nobody ended.</summary>
    public DateOnly? LastDay { get; private set; }

    /// <summary>The range of the first day.</summary>
    public int? Min { get; private set; }

    public int? Max { get; private set; }

    public decimal? FirstMeasured { get; private set; }

    public decimal? LastMeasured { get; private set; }

    /// <summary>The measure of the day on which it was furthest from the range of that day.</summary>
    public decimal? PeakMeasured { get; private set; }

    /// <summary><c>null</c> when the first day has no fund valuation.</summary>
    public decimal? NetAssetValueOnFirstDay { get; private set; }

    /// <summary>When the check that opened it was stored, or a person recorded it.</summary>
    public DateTimeOffset FoundAt { get; private set; }

    public int? RecordedByUserId { get; private set; }

    /// <summary>The name as it was then.</summary>
    public string? RecordedByName { get; private set; }

    /// <summary>R17: with the three below, set by a withdrawal.</summary>
    public string? WithdrawnReason { get; private set; }

    public int? WithdrawnByUserId { get; private set; }

    public string? WithdrawnByName { get; private set; }

    public DateTimeOffset? WithdrawnAt { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>In the order in which they were made.</summary>
    public IReadOnlyList<FundLimitBreachAssessment> Assessments => _assessments;
}
