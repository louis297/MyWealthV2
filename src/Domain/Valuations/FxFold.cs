namespace MyWealthV2.Domain.Valuations;

/// <summary>One currency of an FX fold: its total, the rate row it used (none for the reporting currency, or when no
/// row was found) and its value in the reporting currency, which only a <see cref="FoldLineStatus.Folded"/> line has.</summary>
public sealed record FoldLine(string Currency, decimal Total, FoldLineStatus Status, StoredRate? Fx, decimal? Value);

/// <summary>The per-currency totals of one day folded into the reporting currency (valuation-history R10, R11).</summary>
public sealed record FoldedTotal(string Currency, IReadOnlyList<FoldLine> Lines, decimal Total, bool Complete);

/// <summary>The FX fold of one day (valuation-history R10, R11). Reads no clock and no store.</summary>
public static class FxFold
{
    /// <param name="totals">One total per currency.</param>
    /// <param name="reportingCurrency">The currency every other total is folded into.</param>
    /// <param name="decimalPlaces">The decimal places of the reporting currency.</param>
    /// <param name="rates">The stored row of the directed pair from each other currency into the reporting currency,
    /// as of <paramref name="day"/>; a currency with no entry has no row.</param>
    /// <param name="day">The day the totals are of.</param>
    public static FoldedTotal Compute(
        IReadOnlyDictionary<string, decimal> totals,
        string reportingCurrency,
        int decimalPlaces,
        IReadOnlyDictionary<string, StoredRate> rates,
        DateOnly day)
    {
        var lines = totals
            .OrderBy(entry => entry.Key, StringComparer.Ordinal)
            .Select(entry => Line(entry.Key, entry.Value, reportingCurrency, decimalPlaces, rates.GetValueOrDefault(entry.Key), day))
            .ToList();
        var total = lines.Where(line => line.Status == FoldLineStatus.Folded).Sum(line => line.Value!.Value);
        return new FoldedTotal(reportingCurrency, lines, total, lines.All(line => line.Status == FoldLineStatus.Folded));
    }

    /// <summary>
    /// Customer-performance R12, R13: <paramref name="amount"/>, in the currency of <paramref name="line"/>, at the rate of
    /// that line: the amount itself on a line of the reporting currency, <c>Round(amount × rate)</c> to
    /// <paramref name="decimalPlaces"/> away from zero on another folded line, and none on a line that is not
    /// <see cref="FoldLineStatus.Folded"/> or for no amount.
    /// </summary>
    public static decimal? ValueOf(decimal? amount, FoldLine line, int decimalPlaces)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (amount is not { } value || line.Status != FoldLineStatus.Folded)
        {
            return null;
        }

        return line.Fx is { } rate
            ? decimal.Round(value * rate.Rate, decimalPlaces, MidpointRounding.AwayFromZero)
            : value;
    }

    /// <summary>The fold of one amount: <paramref name="total"/> in <paramref name="currency"/>, with the stored row of the
    /// directed pair into the reporting currency as of <paramref name="day"/>, or none.</summary>
    public static FoldLine Line(
        string currency, decimal total, string reportingCurrency, int decimalPlaces, StoredRate? rate, DateOnly day)
    {
        if (currency == reportingCurrency)
        {
            return new FoldLine(currency, total, FoldLineStatus.Folded, null, total);
        }

        if (rate is null)
        {
            return new FoldLine(currency, total, FoldLineStatus.NoRate, null, null);
        }

        if (!ValuationRules.IsFresh(rate.AsOfDate, day))
        {
            return new FoldLine(currency, total, FoldLineStatus.StaleRate, rate, null);
        }

        var value = decimal.Round(total * rate.Rate, decimalPlaces, MidpointRounding.AwayFromZero);
        return new FoldLine(currency, total, FoldLineStatus.Folded, rate, value);
    }
}
