namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>The published unit price of a pricing day.</summary>
public readonly record struct FundPriceOfDay(DateOnly Date, decimal Price);

/// <summary>
/// The published unit prices of a managed fund by day (docs/features/fund-update.md R3, R9). A day that is no pricing day, or whose
/// price was passed over, has the last price published before it: none is worked out, carried or estimated.
/// </summary>
public sealed class FundPriceSeries
{
    private readonly IReadOnlyList<FundPriceOfDay> _prices;

    private FundPriceSeries(IReadOnlyList<FundPriceOfDay> prices) => _prices = prices;

    /// <summary>The day of the earliest published price; none for a fund with no price yet.</summary>
    public DateOnly? FirstPriceDay => null;

    /// <summary>The series of the <paramref name="published"/> prices of one fund, in any order.</summary>
    public static FundPriceSeries Of(IEnumerable<FundPriceOfDay> published) => new([.. published]);

    /// <summary>R3: the latest price dated on or before <paramref name="day"/>, with the day it is of.</summary>
    public FundPriceOfDay PriceOf(DateOnly day) => default;
}
