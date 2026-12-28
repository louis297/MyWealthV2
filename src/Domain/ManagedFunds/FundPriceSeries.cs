namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>The published unit price of a pricing day.</summary>
public readonly record struct FundPriceOfDay(DateOnly Date, decimal Price);

/// <summary>
/// The published unit prices of a managed fund by day (docs/features/fund-update.md R3, R9). A day that is no pricing day, or whose
/// price was passed over, has the last price published before it: none is worked out, carried or estimated.
/// </summary>
public sealed class FundPriceSeries
{
    /// <summary>Oldest first.</summary>
    private readonly IReadOnlyList<FundPriceOfDay> _prices;

    private FundPriceSeries(IReadOnlyList<FundPriceOfDay> prices) => _prices = prices;

    /// <summary>The day of the earliest published price; none for a fund with no price yet.</summary>
    public DateOnly? FirstPriceDay => _prices.Count == 0 ? null : _prices[0].Date;

    /// <summary>The series of the <paramref name="published"/> prices of one fund, in any order.</summary>
    public static FundPriceSeries Of(IEnumerable<FundPriceOfDay> published)
    {
        ArgumentNullException.ThrowIfNull(published);
        return new FundPriceSeries([.. published.OrderBy(price => price.Date)]);
    }

    /// <summary>R3: the latest price dated on or before <paramref name="day"/>, with the day it is of.</summary>
    public FundPriceOfDay PriceOf(DateOnly day)
    {
        var (low, high) = (0, _prices.Count);
        while (low < high)
        {
            var middle = (low + high) / 2;
            (low, high) = _prices[middle].Date <= day ? (middle + 1, high) : (low, middle);
        }

        return low > 0 ? _prices[low - 1] : throw new DomainException("A managed fund has no unit price before its first price day.");
    }
}
