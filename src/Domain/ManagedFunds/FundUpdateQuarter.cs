namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>Why the figures of a quarter end cannot be read yet (docs/features/fund-update.md R16), in the order they are asked.</summary>
public enum FundUpdateNotReady
{
    /// <summary>The fund has no first price day yet.</summary>
    NoPrice = 1,

    /// <summary>The fund is not dealt through the quarter end.</summary>
    NotDealt = 2,

    /// <summary>The fund is a multi-rate PIE on the quarter end and its income is not attributed through it.</summary>
    NotAttributed = 3
}

/// <summary>The quarter ends of a fund, and whether the figures of one can be read (docs/features/fund-update.md R3, R16).</summary>
public static class FundUpdateQuarter
{
    /// <summary>R3: 31 March, 30 June, 30 September or 31 December.</summary>
    public static bool IsQuarterEnd(DateOnly day) => FundTaxRules.QuarterOf(day).To == day;

    /// <summary>R16: every quarter end from <paramref name="firstDay"/> to <paramref name="today"/>, the latest first.
    /// <paramref name="firstDay"/> is the first price day of the fund, or its start day while it has none.</summary>
    public static IReadOnlyList<DateOnly> QuarterEndsOf(DateOnly firstDay, DateOnly today)
    {
        var ends = new List<DateOnly>();
        for (var end = FundTaxRules.QuarterOf(firstDay).To; end <= today; end = FundTaxRules.QuarterOf(end.AddDays(1)).To)
        {
            ends.Add(end);
        }

        ends.Reverse();
        return ends;
    }

    /// <summary>R16: what <paramref name="quarterEnd"/> waits for; <c>null</c> when it is ready.</summary>
    public static FundUpdateNotReady? Readiness(
        DateOnly? firstPriceDay, DateOnly? dealtThrough, DateOnly? multiRatePieFrom, DateOnly? attributedThrough, DateOnly quarterEnd, DateOnly? multiRatePieTo = null)
    {
        if (firstPriceDay is null)
        {
            return FundUpdateNotReady.NoPrice;
        }

        if (!(dealtThrough >= quarterEnd))
        {
            return FundUpdateNotReady.NotDealt;
        }

        // Fund-limits R25: a day after the last PIE day has no income to wait for.
        var lastDayOfIncome = multiRatePieTo < quarterEnd ? multiRatePieTo : quarterEnd;
        return multiRatePieFrom <= quarterEnd && !(attributedThrough >= lastDayOfIncome) ? FundUpdateNotReady.NotAttributed : null;
    }
}
