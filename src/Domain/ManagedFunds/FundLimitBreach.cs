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
    public const string MeasuredMessage = "A breach that the platform measured is ended by a check and cannot be withdrawn.";
    public const string NotOpenMessage = "The breach is not open.";
    public const string WithdrawnMessage = "The breach is withdrawn.";
    public const string FirstDayMessage = "FirstDay must be from the start day of the fund to today (UTC).";
    public const string LastDayMessage = "LastDay must be from the first day of the breach to today (UTC).";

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

    /// <summary>How far <see cref="PeakMeasured"/> was from the range of its day, which need not be the range of the first day.</summary>
    public decimal? PeakDistance { get; private set; }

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
    public IReadOnlyList<FundLimitBreachAssessment> Assessments => [.. _assessments.OrderBy(row => row.Id == 0).ThenBy(row => row.Id)];

    /// <summary>R18: the latest assessment; <c>null</c> on a breach that is not assessed.</summary>
    public FundLimitBreachAssessment? CurrentAssessment => null;

    /// <summary>R16: calendar days, the first and the last one counted. A recorded breach that is open runs to <paramref name="today"/>;
    /// <c>null</c> for one that was withdrawn before anyone ended it.</summary>
    public int? Days(DateOnly today) => null;

    /// <summary>R28: the breach is in the document of the quarter that ends on <paramref name="quarterEnd"/>.</summary>
    public bool IsOfQuarter(DateOnly quarterEnd) => false;

    /// <summary>R21, R28: the breach, which nobody withdrew, was outside on a day from <paramref name="from"/> to <paramref name="to"/>, or is
    /// open since before the end of it.</summary>
    public bool WasOutsideIn(DateOnly from, DateOnly to) => false;

    /// <summary>
    /// R15: what the lines of <paramref name="check"/> do to the <paramref name="open"/> measured breaches of the fund: a line outside its range
    /// opens a breach or continues it, one inside ends it, one that was not checked leaves it, and a breach whose limit has no line ends.
    /// Every line outside names its breach.
    /// </summary>
    public static FundLimitBreachChanges Follow(
        FundLimitCheck check, IReadOnlyCollection<FundLimitBreach> open, decimal? netAssetValue, DateTimeOffset now)
    {
        return new FundLimitBreachChanges([], []);
    }

    /// <summary>R17: a breach that a person found. The texts are trimmed.</summary>
    public static FundLimitBreach Record(
        ManagedFund fund, FundLimitGroup group, string title, string description, DateOnly firstDay, decimal? netAssetValue, int byUserId, string byName,
        DateOnly today, DateTimeOffset now)
    {
        return new FundLimitBreach();
    }

    /// <summary>R17: why a person cannot end this breach; <c>null</c> when they can.</summary>
    public string? EndRefusal => null;

    /// <summary>R17: why a person cannot withdraw this breach; <c>null</c> when they can.</summary>
    public string? WithdrawRefusal => null;

    /// <summary>R17: whether <paramref name="lastDay"/> can end this breach.</summary>
    public bool CanEndOn(DateOnly lastDay, DateOnly today) => false;

    /// <summary>R17: a person ends a recorded breach.</summary>
    public void EndByPerson(DateOnly lastDay, DateOnly today)
    {
    }

    /// <summary>R17: a person was wrong to record it. It keeps its last day, if it has one, and loses its end reason.</summary>
    public void Withdraw(string reason, int byUserId, string byName, DateTimeOffset now)
    {
    }

    /// <summary>R18: what the firm says of the breach, kept beside every earlier one.</summary>
    public FundLimitBreachAssessment Assess(LimitBreachStatement statement, int byUserId, string byName, DateOnly today, DateTimeOffset now)
    {
        return null!;
    }
}

/// <summary>What a check did to the measured breaches of a fund (docs/features/fund-limits.md R13, R15).</summary>
public sealed record FundLimitBreachChanges(IReadOnlyList<FundLimitBreach> Opened, IReadOnlyList<FundLimitBreach> Ended);
