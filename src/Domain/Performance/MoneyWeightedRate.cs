namespace MyWealthV2.Domain.Performance;

/// <summary>The money-weighted rate of a period (account-performance R19, R20). Reads no clock and no store.</summary>
public static class MoneyWeightedRate
{
    /// <summary>
    /// The daily factor <c>g</c> at which <paramref name="openingValue"/> and every flow, each grown from its own day to
    /// the end of the period, add up to <paramref name="closingValue"/>; none when no rate solves it.
    /// </summary>
    /// <param name="flows">Each flow with its day, numbered 1 to <paramref name="dayCount"/>, and its signed amount.</param>
    public static double? Solve(
        decimal openingValue, IReadOnlyList<(int Day, decimal Amount)> flows, decimal closingValue, int dayCount) => null;
}
