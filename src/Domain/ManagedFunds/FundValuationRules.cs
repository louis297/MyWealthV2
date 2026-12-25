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
        decimal amount, string currency, string baseCurrency, int decimalPlaces, StoredRate? rate, DateOnly day)
    {
        if (amount == 0m)
        {
            return new FundLineFold(FundValuationLineStatus.Counted, null, 0m);
        }

        var line = FxFold.Line(currency, amount, baseCurrency, decimalPlaces, rate, day);
        var status = line.Status switch
        {
            FoldLineStatus.Folded => FundValuationLineStatus.Counted,
            FoldLineStatus.NoRate => FundValuationLineStatus.NoRate,
            FoldLineStatus.StaleRate => FundValuationLineStatus.StaleRate,
            _ => throw new DomainException("Unknown fold status.")
        };
        return new FundLineFold(status, line.Fx, line.Value);
    }

    /// <summary>R10: the first day the price of the share is without the dividend, as the platform stores it: the
    /// <c>exDate</c> of a <c>Manual</c> dividend, and the UTC date a <c>Feed</c> dividend became effective, because the
    /// feed's own ex-date is the party's date and is not a platform day.</summary>
    public static DateOnly ExDay(CorporateAction dividend)
    {
        ArgumentNullException.ThrowIfNull(dividend);
        if (dividend.Kind != CorporateActionKind.Dividend)
        {
            throw new DomainException("Only a dividend has an ex day in a fund valuation.");
        }

        if (dividend.Origin == CorporateActionOrigin.Manual)
        {
            return dividend.ExDate;
        }

        return dividend.EffectiveAt is { } effectiveAt
            ? LedgerDay.Of(effectiveAt)
            : throw new DomainException("A feed dividend has no ex day before it is effective.");
    }

    /// <summary>R10: whether <paramref name="entitlement"/> of a dividend with the ex day <paramref name="exDay"/> is money
    /// to come at the end of <paramref name="day"/>. <paramref name="bookedAt"/> is the <c>bookedAt</c> of the Transaction
    /// that posted it.</summary>
    public static bool CountsOn(
        CorporateActionEntitlement entitlement, DateOnly exDay, DateTimeOffset? bookedAt, DateOnly day)
    {
        ArgumentNullException.ThrowIfNull(entitlement);
        if (exDay > day)
        {
            return false;
        }

        return entitlement.Status switch
        {
            EntitlementStatus.Pending => true,
            EntitlementStatus.Posted => bookedAt is { } booked
                ? booked >= LedgerDay.End(day)
                : throw new DomainException("A posted entitlement is read with the time its Transaction was booked."),
            _ => false
        };
    }

    /// <summary>R11: what the posting of <paramref name="entitlement"/> adds to the cash of the fund account: the gross less
    /// the foreign tax. No New Zealand tax is taken off, and the imputation credit is not money the fund will receive.</summary>
    public static decimal DividendAmount(CorporateActionEntitlement entitlement)
    {
        ArgumentNullException.ThrowIfNull(entitlement);
        return entitlement is { GrossAmount: { } gross, ForeignTax: { } foreignTax }
            ? gross - foreignTax
            : throw new DomainException("Only the entitlement of a dividend has an amount to come.");
    }
}
