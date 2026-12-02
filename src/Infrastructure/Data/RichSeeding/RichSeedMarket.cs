namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>Rich-demo-seed R22: the prices and rates of the seed window.</summary>
public static class RichSeedMarket
{
    /// <summary>The last day of TestSeed's price and rate history, where every series equals its opening value.</summary>
    public static readonly DateOnly AnchorDay = new(2026, 3, 31);

    public static decimal Factor(int seed, string key, DateOnly day) => 0m;
}
