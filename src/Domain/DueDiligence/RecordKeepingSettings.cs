namespace MyWealthV2.Domain.DueDiligence;

/// <summary>
/// Due-diligence-file-and-register R11: the record keeping settings of a Tenant. <see cref="RetentionYears"/> is the years
/// after the end of a business relationship for which the firm keeps its records (R9), and
/// <see cref="ReviewOverdueDays"/> the days after which a record that is due for review is overdue (R13). The two functions
/// depend on what they are given, and on nothing else: no clock.
/// </summary>
public sealed record RecordKeepingSettings
{
    public const string ShapeMessage =
        "RecordKeeping must give retentionYears from 5 to 50 and reviewOverdueDays from 1 to 365.";

    private RecordKeepingSettings(int retentionYears, int reviewOverdueDays)
    {
        RetentionYears = retentionYears;
        ReviewOverdueDays = reviewOverdueDays;
    }

    public int RetentionYears { get; }

    public int ReviewOverdueDays { get; }

    public static RecordKeepingSettings Starting { get; } = new(0, 0);

    public static RecordKeepingSettings Create(int retentionYears, int reviewOverdueDays) =>
        new(retentionYears, reviewOverdueDays);

    public DateOnly KeepUntil(DateOnly endedOn) => endedOn;

    public bool IsOverdue(DateTimeOffset dueSince, DateOnly today) => false;

    public static int DueDays(DateTimeOffset dueSince, DateOnly today) => 0;
}
