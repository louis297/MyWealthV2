namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>The arithmetic of a unit price and what holds it back (docs/features/fund-units.md R22, R23). Reads no clock and
/// no store.</summary>
public static class UnitPriceRules
{
    /// <summary>R22: the net asset value per unit, rounded half away from zero to <paramref name="decimals"/>.</summary>
    public static decimal Price(decimal netAssetValue, decimal units, int decimals) => throw new NotImplementedException();

    /// <summary>R22: the move from <paramref name="previous"/> in percent, to 2 decimals.</summary>
    public static decimal MovePercent(decimal price, decimal previous) => throw new NotImplementedException();

    /// <summary>R23: whether the move is above <paramref name="limitPercent"/>. Multiplies and never divides, so a move of
    /// exactly the limit is not above it.</summary>
    public static bool ExceedsMoveLimit(decimal price, decimal previous, decimal limitPercent) => throw new NotImplementedException();

    /// <summary>R23: every reason that holds the price back. On the basis <see cref="UnitPriceBasis.Launch"/> only the register
    /// is asked, because nothing was worked out.</summary>
    public static UnitPriceHoldReasons HoldReasons(
        UnitPriceBasis basis,
        bool valuationComplete,
        decimal? workedOutPrice,
        decimal? previousPrice,
        decimal moveLimitPercent,
        bool registerDiffers) => throw new NotImplementedException();
}
