namespace MyWealthV2.Domain.Disclosure;

/// <summary>Advice-disclosure R18, R21, R29: the days that the rules of disclosure take from a moment.</summary>
public static class DisclosureDays
{
    /// <summary>R18, R29: the UTC day on which something was written.</summary>
    public static DateOnly Of(DateTimeOffset moment) => DateOnly.FromDateTime(moment.UtcDateTime);

    /// <summary>R18, R21: the latest day that a person may type at <paramref name="now"/>, the day after the UTC day.</summary>
    public static DateOnly LatestTypedDay(DateTimeOffset now) => DateOnly.FromDateTime(now.UtcDateTime).AddDays(1);
}
