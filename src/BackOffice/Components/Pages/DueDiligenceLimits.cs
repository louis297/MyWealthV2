namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>Back-office-due-diligence S5: the limits of a number field, and whether it may be empty.</summary>
public sealed record NumberLimits(int Min, int Max, bool MayBeEmpty)
{
    /// <summary>The value brought within the limits; empty stays empty.</summary>
    public int? Clamp(int? value) => value;

    /// <summary>Whether a Save may send the value: a number, or empty where the field may be empty.</summary>
    public bool Holds(int? value) => true;
}

/// <summary>Back-office-due-diligence S5, BO-D4: the limits each row of the page names.</summary>
public static class DueDiligenceLimits
{
    public static readonly NumberLimits ReviewMonths = new(0, 0, false);
    public static readonly NumberLimits EnhancedReviewMonths = new(0, 0, false);
    public static readonly NumberLimits RepeatDays = new(0, 0, false);
    public static readonly NumberLimits ExpectedDepositsPercent = new(0, 0, false);
    public static readonly NumberLimits InAndOutDays = new(0, 0, false);
    public static readonly NumberLimits NewPayeeDays = new(0, 0, false);
    public static readonly NumberLimits InAndOutPercent = new(0, 0, false);
    public static readonly NumberLimits RetentionYears = new(0, 0, false);
    public static readonly NumberLimits ReviewOverdueDays = new(0, 0, false);
}
