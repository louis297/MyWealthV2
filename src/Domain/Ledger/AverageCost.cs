namespace MyWealthV2.Domain.Ledger;

/// <summary>
/// The average-cost release (ledger-check R10, buy-sell R15, tax-cost-threshold R7). The one place it is worked out:
/// posting and the holding walk call it with 4 decimal places, the tax cost with NZD's.
/// </summary>
public static class AverageCost
{
    /// <summary>
    /// The cost that leaves with <paramref name="quantityOut"/> of <paramref name="quantityBefore"/>:
    /// <paramref name="cost"/> when everything held goes out, else
    /// <c>Round(cost × quantityOut ÷ quantityBefore, decimalPlaces, AwayFromZero)</c>.
    /// </summary>
    public static decimal Release(decimal cost, decimal quantityOut, decimal quantityBefore, int decimalPlaces) =>
        quantityOut == quantityBefore
            ? cost
            : decimal.Round(cost * quantityOut / quantityBefore, decimalPlaces, MidpointRounding.AwayFromZero);
}
