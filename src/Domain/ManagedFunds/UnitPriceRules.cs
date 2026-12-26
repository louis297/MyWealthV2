namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>The arithmetic of a unit price and what holds it back (docs/features/fund-units.md R22, R23). Reads no clock and
/// no store.</summary>
public static class UnitPriceRules
{
    /// <summary>R22: the net asset value per unit, rounded half away from zero to <paramref name="decimals"/>.</summary>
    public static decimal Price(decimal netAssetValue, decimal units, int decimals) =>
        units > 0m
            ? decimal.Round(netAssetValue / units, decimals, MidpointRounding.AwayFromZero)
            : throw new DomainException("A net asset value is divided by the units on issue, which must be above 0.");

    /// <summary>R22: the move from <paramref name="previous"/> in percent, to 2 decimals.</summary>
    public static decimal MovePercent(decimal price, decimal previous) =>
        decimal.Round((price - previous) / previous * 100m, 2, MidpointRounding.AwayFromZero);

    /// <summary>R23: whether the move is above <paramref name="limitPercent"/>. Multiplies and never divides, so a move of
    /// exactly the limit is not above it.</summary>
    public static bool ExceedsMoveLimit(decimal price, decimal previous, decimal limitPercent) =>
        Math.Abs(price - previous) * 100m > limitPercent * previous;

    /// <summary>R23: every reason that holds the price back. On the basis <see cref="UnitPriceBasis.Launch"/> only the register
    /// and <paramref name="valueWithoutUnits"/> are asked, because nothing was worked out.</summary>
    public static UnitPriceHoldReasons HoldReasons(
        UnitPriceBasis basis,
        bool valuationComplete,
        decimal? workedOutPrice,
        decimal? previousPrice,
        decimal moveLimitPercent,
        bool registerDiffers,
        bool valueWithoutUnits = false)
    {
        var reasons = registerDiffers ? UnitPriceHoldReasons.RegisterDiffers : UnitPriceHoldReasons.None;
        if (basis == UnitPriceBasis.Launch)
        {
            return valueWithoutUnits ? reasons | UnitPriceHoldReasons.ValueWithoutUnits : reasons;
        }

        var price = workedOutPrice ?? throw new DomainException("A price is worked out before it is checked.");
        if (!valuationComplete)
        {
            reasons |= UnitPriceHoldReasons.IncompleteValuation;
        }

        if (price <= 0m)
        {
            reasons |= UnitPriceHoldReasons.NoValue;
        }

        if (previousPrice is { } previous && ExceedsMoveLimit(price, previous, moveLimitPercent))
        {
            reasons |= UnitPriceHoldReasons.PriceMove;
        }

        return reasons;
    }
}
