namespace MyWealthV2.Domain.Disclosure;

/// <summary>Advice-disclosure R18, R29: the UTC day of a moment.</summary>
public static class DisclosureDays
{
    public static DateOnly Of(DateTimeOffset moment) => DateOnly.FromDateTime(moment.UtcDateTime);
}
