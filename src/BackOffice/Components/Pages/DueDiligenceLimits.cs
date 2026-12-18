namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>Back-office-due-diligence S5: the limits of a number field, and whether it may be empty.</summary>
public sealed record NumberLimits(int Min, int Max, bool MayBeEmpty)
{
    /// <summary>The value brought within the limits; empty stays empty.</summary>
    public int? Clamp(int? value) => value is { } number ? Math.Clamp(number, Min, Max) : null;

    /// <summary>Whether a Save may send the value: a number, or empty where the field may be empty.</summary>
    public bool Holds(int? value) => value is not null || MayBeEmpty;
}

/// <summary>Back-office-due-diligence S5, BO-D4: the limits each row of the page names.</summary>
public static class DueDiligenceLimits
{
    public static readonly NumberLimits ReviewMonths = new(1, 120, true);
    public static readonly NumberLimits EnhancedReviewMonths = new(1, 120, true);
    public static readonly NumberLimits RepeatDays = new(1, 366, true);
    public static readonly NumberLimits ExpectedDepositsPercent = new(100, 1000, false);
    public static readonly NumberLimits InAndOutDays = new(1, 90, false);
    public static readonly NumberLimits NewPayeeDays = new(1, 90, false);
    public static readonly NumberLimits InAndOutPercent = new(1, 100, false);
    public static readonly NumberLimits RetentionYears = new(5, 50, false);
    public static readonly NumberLimits ReviewOverdueDays = new(1, 365, false);
}
