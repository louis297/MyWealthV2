namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>The weekdays a managed fund is priced on (docs/features/fund-units.md R9): 1 to 7 different ones. It is stored
/// as a bit per weekday, Monday = 1 to Sunday = 64.</summary>
public sealed record PricingWeekdays
{
    /// <summary>The refusal of every set that is not 1 to 7 different weekdays.</summary>
    public const string Message = "PricingWeekdays must name 1 to 7 different weekdays, Monday to Sunday.";

    private const int All = 127;

    private PricingWeekdays(int mask) => Mask = mask;

    public int Mask { get; }

    /// <summary>R9: the starting value.</summary>
    public static PricingWeekdays MondayToFriday { get; } = new(31);

    /// <summary>The weekdays in the order of the week, Monday first.</summary>
    public IReadOnlyList<DayOfWeek> Days =>
        Enumerable.Range(1, 7).Select(number => (DayOfWeek)(number % 7)).Where(day => (Mask & Bit(day)) != 0).ToList();

    public static PricingWeekdays Of(IReadOnlyCollection<DayOfWeek> days)
    {
        ArgumentNullException.ThrowIfNull(days);
        if (days.Count == 0 || days.Distinct().Count() != days.Count || days.Any(day => !Enum.IsDefined(day)))
        {
            throw new DomainException(Message);
        }

        return new PricingWeekdays(days.Sum(Bit));
    }

    public static PricingWeekdays FromMask(int mask) =>
        mask is >= 1 and <= All ? new PricingWeekdays(mask) : throw new DomainException(Message);

    public bool Contains(DateOnly day) => (Mask & Bit(day.DayOfWeek)) != 0;

    /// <summary>Monday is the first bit; .NET counts Sunday as 0.</summary>
    private static int Bit(DayOfWeek day) => 1 << (((int)day + 6) % 7);
}
