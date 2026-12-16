using MyWealthV2.Domain.Exceptions;

namespace MyWealthV2.Domain.DueDiligence;

/// <summary>
/// Due-diligence-file-and-register R11: the record keeping settings of a Tenant. <see cref="RetentionYears"/> is the years
/// after the end of a business relationship for which the firm keeps its records (R9), and
/// <see cref="ReviewOverdueDays"/> the days after which a record that is due for review is overdue (R13). The two functions
/// depend on what they are given, and on nothing else: no clock.
/// </summary>
public sealed record RecordKeepingSettings
{
    /// <summary>R12: the Act's floor, "at least 5 years" (section 50(3)(a); regulation 15N(2)).</summary>
    public const int RetentionYearsMin = 5;

    public const int RetentionYearsMax = 50;

    public const int ReviewOverdueDaysMin = 1;

    public const int ReviewOverdueDaysMax = 365;

    public const string ShapeMessage =
        "RecordKeeping must give retentionYears from 5 to 50 and reviewOverdueDays from 1 to 365.";

    private RecordKeepingSettings(int retentionYears, int reviewOverdueDays)
    {
        RetentionYears = retentionYears;
        ReviewOverdueDays = reviewOverdueDays;
    }

    public int RetentionYears { get; }

    public int ReviewOverdueDays { get; }

    /// <summary>R11, R12: 5 years and 30 days. Starting values; only the 5 is a floor of law.</summary>
    public static RecordKeepingSettings Starting { get; } = new(5, 30);

    /// <summary>R11: both numbers within their limits.</summary>
    public static RecordKeepingSettings Create(int retentionYears, int reviewOverdueDays)
    {
        if (retentionYears is < RetentionYearsMin or > RetentionYearsMax
            || reviewOverdueDays is < ReviewOverdueDaysMin or > ReviewOverdueDaysMax)
        {
            throw new DomainException(ShapeMessage);
        }

        return new RecordKeepingSettings(retentionYears, reviewOverdueDays);
    }

    /// <summary>R9: the keep-until day, <paramref name="endedOn"/> plus <see cref="RetentionYears"/> in calendar years;
    /// a 29 February becomes 28 February. Nothing happens on it.</summary>
    public DateOnly KeepUntil(DateOnly endedOn) => endedOn.AddYears(RetentionYears);

    /// <summary>R13: whether a record due for review since <paramref name="dueSince"/> is overdue on
    /// <paramref name="today"/>: the UTC day of <paramref name="dueSince"/> plus <see cref="ReviewOverdueDays"/> is before
    /// it.</summary>
    public bool IsOverdue(DateTimeOffset dueSince, DateOnly today) =>
        DayOf(dueSince).AddDays(ReviewOverdueDays) < today;

    /// <summary>R13: the days from the UTC day of <paramref name="dueSince"/> to <paramref name="today"/>.</summary>
    public static int DueDays(DateTimeOffset dueSince, DateOnly today) => today.DayNumber - DayOf(dueSince).DayNumber;

    private static DateOnly DayOf(DateTimeOffset instant) => DateOnly.FromDateTime(instant.UtcDateTime);
}
