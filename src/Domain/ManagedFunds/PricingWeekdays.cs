namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>The weekdays a managed fund is priced on (docs/features/fund-units.md R9): 1 to 7 different ones. It is stored
/// as a bit per weekday, Monday = 1 to Sunday = 64.</summary>
public sealed record PricingWeekdays
{
    private PricingWeekdays(int mask) => Mask = mask;

    public int Mask { get; }

    /// <summary>R9: the starting value.</summary>
    public static PricingWeekdays MondayToFriday { get; } = new(0);

    /// <summary>The weekdays in the order of the week, Monday first.</summary>
    public IReadOnlyList<DayOfWeek> Days => throw new NotImplementedException();

    public static PricingWeekdays Of(IReadOnlyCollection<DayOfWeek> days) => throw new NotImplementedException();

    public static PricingWeekdays FromMask(int mask) => throw new NotImplementedException();

    public bool Contains(DateOnly day) => throw new NotImplementedException();
}
