using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>The fold of one line of a fund valuation (fund-valuation R12): the rate row it used (none for the base currency,
/// for an amount of 0, or when there is no row) and its value in the base currency, which only a
/// <see cref="FundValuationLineStatus.Counted"/> line has.</summary>
public sealed record FundLineFold(FundValuationLineStatus Status, StoredRate? Fx, decimal? Value);

/// <summary>The rules of a line of a fund valuation (docs/features/fund-valuation.md R10, R12). Reads no clock and no
/// store.</summary>
public static class FundValuationRules
{
    /// <summary>R12: <paramref name="amount"/> in <paramref name="currency"/> folded into <paramref name="baseCurrency"/>,
    /// which has <paramref name="decimalPlaces"/>, with the row of the directed pair as of <paramref name="day"/>.</summary>
    public static FundLineFold Fold(
        decimal amount, string currency, string baseCurrency, int decimalPlaces, StoredRate? rate, DateOnly day) =>
        throw new NotImplementedException();

    /// <summary>R10: the first day the price of the share is without the dividend, as the platform stores it.</summary>
    public static DateOnly ExDay(CorporateAction dividend) => throw new NotImplementedException();

    /// <summary>R10: whether <paramref name="entitlement"/> of a dividend with the ex day <paramref name="exDay"/> is money
    /// to come at the end of <paramref name="day"/>. <paramref name="bookedAt"/> is the <c>bookedAt</c> of the Transaction
    /// that posted it.</summary>
    public static bool CountsOn(
        CorporateActionEntitlement entitlement, DateOnly exDay, DateTimeOffset? bookedAt, DateOnly day) =>
        throw new NotImplementedException();
}
