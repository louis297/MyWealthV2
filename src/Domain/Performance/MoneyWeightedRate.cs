namespace MyWealthV2.Domain.Performance;

/// <summary>The money-weighted rate of a period (account-performance R19, R20). Reads no clock and no store.</summary>
public static class MoneyWeightedRate
{
    /// <summary>R20: the most halvings of the interval.</summary>
    public const int MaxHalvings = 200;

    /// <summary>
    /// The daily factor <c>g</c> at which <paramref name="openingValue"/> and every flow, each grown from its own day to
    /// the end of the period, add up to <paramref name="closingValue"/>: money in from the start of its day
    /// (<c>g^(T − t + 1)</c>) and money out from the end (<c>g^(T − t)</c>). It is searched between
    /// <c>(10^−6)^(1/T)</c> and <c>(10^6)^(1/T)</c> by halving; none when <c>f</c> has the same sign at both ends.
    /// </summary>
    /// <param name="flows">Each flow with its day, numbered 1 to <paramref name="dayCount"/>, and its signed amount.</param>
    public static double? Solve(
        decimal openingValue, IReadOnlyList<(int Day, decimal Amount)> flows, decimal closingValue, int dayCount)
    {
        ArgumentNullException.ThrowIfNull(flows);
        ArgumentOutOfRangeException.ThrowIfLessThan(dayCount, 1);

        var opening = (double)openingValue;
        var closing = (double)closingValue;
        var terms = flows
            .Select(flow => (Amount: (double)flow.Amount, Power: flow.Amount > 0m ? dayCount - flow.Day + 1 : dayCount - flow.Day))
            .ToList();

        double F(double g) => opening * Math.Pow(g, dayCount) + terms.Sum(term => term.Amount * Math.Pow(g, term.Power)) - closing;

        var low = Math.Pow(1e-6, 1d / dayCount);
        var high = Math.Pow(1e6, 1d / dayCount);
        var (fLow, fHigh) = (F(low), F(high));
        if (fLow == 0d)
        {
            return low;
        }

        if (fHigh == 0d)
        {
            return high;
        }

        if (Math.Sign(fLow) == Math.Sign(fHigh))
        {
            return null;
        }

        for (var i = 0; i < MaxHalvings; i++)
        {
            var middle = (low + high) / 2d;
            if (middle <= low || middle >= high)
            {
                break;
            }

            var fMiddle = F(middle);
            if (fMiddle == 0d)
            {
                return middle;
            }

            if (Math.Sign(fMiddle) == Math.Sign(fLow))
            {
                (low, fLow) = (middle, fMiddle);
            }
            else
            {
                high = middle;
            }
        }

        return (low + high) / 2d;
    }
}
