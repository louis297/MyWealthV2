using MyWealthV2.Domain.Tax;

namespace MyWealthV2.Domain.Disclosure;

/// <summary>Advice-disclosure R18, R21, R29: the days that the rules of disclosure take from a moment.</summary>
public static class DisclosureDays
{
    /// <summary>R18, R29: the day on which something was written, which is the day in New Zealand: it is compared with a day that
    /// a person there typed. The UTC day is the day before until noon or 13:00. A moment before the rule of
    /// <see cref="NewZealandTime"/> has its UTC day; no version is that old.</summary>
    public static DateOnly Of(DateTimeOffset moment) =>
        DateOnly.FromDateTime(NewZealandTime.Local(moment) ?? moment.UtcDateTime);

    /// <summary>R18, R21: the latest day that a person may type at <paramref name="now"/>, the day after the UTC day. It is never
    /// before the day in New Zealand.</summary>
    public static DateOnly LatestTypedDay(DateTimeOffset now) => DateOnly.FromDateTime(now.UtcDateTime).AddDays(1);
}
