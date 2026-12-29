namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>A quarter of a tax year, by the days of a managed fund (docs/features/fund-tax.md R13): quarter 1 is April to June, and
/// quarter 4 January to March.</summary>
public readonly record struct FundTaxPeriod(int TaxYear, int Quarter, DateOnly From, DateOnly To);

/// <summary>R15 to R17: the tax of one Account for a quarter and what its credits do to it, in NZD.</summary>
public sealed record FundTaxFigures(
    decimal Tax,
    decimal ForeignTaxCreditsUsed,
    decimal ForeignTaxCreditsCarriedForward,
    decimal ForeignTaxCreditsForfeited,
    decimal ImputationCreditsUsed)
{
    /// <summary>R16: above 0 it is taken from the unit holder, below 0 it is given to them.</summary>
    public decimal NetTax => Tax - ForeignTaxCreditsUsed - ImputationCreditsUsed;
}

/// <summary>R20 to R22: what is done with a line: the rate that was applied, the units that are cancelled or issued, and what the
/// fund owes Inland Revenue for it (below 0, is owed).</summary>
public sealed record FundTaxDecision(FundTaxLineOutcome Outcome, decimal AppliedRatePercent, decimal Units, decimal Amount);

/// <summary>The arithmetic of the tax of a managed fund's unit holders (docs/features/fund-tax.md R11, R13, R15 to R17, R20 to R22).
/// Reads no clock and no store.</summary>
public static class FundTaxRules
{
    /// <summary>R8: six weeks.</summary>
    private const int DaysForTheIrdNumber = 42;

    /// <summary>R11: a share of a day is kept to 8 decimals.</summary>
    public const int ShareDecimals = 8;

    /// <summary>R15: tax and credits are in NZD.</summary>
    public const int MoneyDecimals = 2;

    /// <summary>R16: January to March, at whose end foreign tax that is not used is lost.</summary>
    public const int LastQuarter = 4;

    /// <summary>R13: the quarter <paramref name="day"/> is in, as the date is written.</summary>
    public static FundTaxPeriod QuarterOf(DateOnly day)
    {
        var first = new DateOnly(day.Year, ((day.Month - 1) / 3 * 3) + 1, 1);
        // April is the first month of a tax year, so January to March is its fourth quarter.
        var quarter = first.Month == 1 ? 4 : first.Month / 3;
        return new FundTaxPeriod(Domain.Tax.TaxYear.OfDay(day), quarter, first, first.AddMonths(3).AddDays(-1));
    }

    /// <summary>R13, and fund-limits R25: the quarter of <paramref name="day"/> for a fund that is a multi-rate PIE from
    /// <paramref name="multiRatePieFrom"/>, and through <paramref name="multiRatePieTo"/> when the firm states a last PIE day.</summary>
    public static FundTaxPeriod QuarterOf(DateOnly day, DateOnly multiRatePieFrom, DateOnly? multiRatePieTo = null)
    {
        var quarter = QuarterOf(day);
        return quarter with
        {
            From = multiRatePieFrom > quarter.From ? multiRatePieFrom : quarter.From, To = multiRatePieTo < quarter.To ? multiRatePieTo.Value : quarter.To
        };
    }

    /// <summary>R11: the part of <paramref name="figure"/> that <paramref name="units"/> have, out of
    /// <paramref name="unitsOnIssue"/>.</summary>
    public static decimal Share(decimal figure, decimal units, decimal unitsOnIssue) =>
        decimal.Round(figure * units / unitsOnIssue, ShareDecimals, MidpointRounding.AwayFromZero);

    /// <summary>R14: a sum of shares as the credit of a quarter, rounded once.</summary>
    public static decimal Money(decimal sum) => decimal.Round(sum, MoneyDecimals, MidpointRounding.AwayFromZero);

    /// <summary>R15: the rate times the amount, rounded once. Below 0 for a net loss.</summary>
    public static decimal Tax(decimal ratePercent, decimal attributedAmount) => Money(ratePercent / 100m * attributedAmount);

    /// <summary>R15 to R17: the tax at <paramref name="ratePercent"/>, foreign tax used first and only up to it, then the imputation
    /// credits in full. Foreign tax that is not used is carried forward in quarters 1 to 3 and forfeited in quarter 4.</summary>
    public static FundTaxFigures Work(
        decimal ratePercent, decimal attributedAmount, decimal foreignTaxCreditsBroughtForward, decimal foreignTaxCredits,
        decimal imputationCredits, int quarter)
    {
        if (ratePercent == 0m)
        {
            // R17: the credits of the quarter are the unit holder's own to return.
            return new FundTaxFigures(0m, 0m, 0m, foreignTaxCreditsBroughtForward, 0m);
        }

        var tax = Tax(ratePercent, attributedAmount);
        var available = foreignTaxCreditsBroughtForward + foreignTaxCredits;
        var used = Math.Min(available, Math.Max(tax, 0m));
        var left = available - used;
        return quarter == LastQuarter
            ? new FundTaxFigures(tax, used, 0m, left, imputationCredits)
            : new FundTaxFigures(tax, used, left, 0m, imputationCredits);
    }

    /// <summary>R20: what <paramref name="held"/> units are worth at <paramref name="price"/>, rounded down.</summary>
    public static decimal Value(decimal held, decimal price, int moneyDecimals) =>
        decimal.Round(held * price, moneyDecimals, MidpointRounding.ToZero);

    /// <summary>R21: the tax the fund would owe for the unit holder is as much as what they hold is worth, or more.</summary>
    public static bool IsExiting(decimal tax, decimal value) => Math.Max(tax, 0m) >= value;

    /// <summary>R22: the units that pay <paramref name="netTax"/>, rounded up and never more than <paramref name="held"/>.</summary>
    public static decimal UnitsToCancel(decimal netTax, decimal price, int unitDecimals, decimal held) =>
        Math.Min(held, decimal.Round(netTax / price, unitDecimals, MidpointRounding.ToPositiveInfinity));

    /// <summary>R22: the units that a credit of minus <paramref name="netTax"/> gives, rounded down.</summary>
    public static decimal UnitsToIssue(decimal netTax, decimal price, int unitDecimals) =>
        decimal.Round(-netTax / price, unitDecimals, MidpointRounding.ToZero);

    /// <summary>R20: what is done with a line of an Account that holds <paramref name="held"/> units at <paramref name="price"/>.</summary>
    public static FundTaxDecision Decide(
        decimal ratePercent, decimal tax, decimal netTax, decimal held, decimal price, int unitDecimals, int moneyDecimals)
    {
        if (ratePercent == 0m)
        {
            return new FundTaxDecision(FundTaxLineOutcome.ZeroRated, 0m, 0m, 0m);
        }

        var value = Value(held, price, moneyDecimals);
        if (IsExiting(tax, value))
        {
            return new FundTaxDecision(FundTaxLineOutcome.Exited, 0m, held, value);
        }

        if (netTax > 0m)
        {
            return new FundTaxDecision(
                FundTaxLineOutcome.UnitsCancelled, ratePercent, UnitsToCancel(netTax, price, unitDecimals, held), netTax);
        }

        return UnitsToIssue(netTax, price, unitDecimals) is var units and > 0m
            ? new FundTaxDecision(FundTaxLineOutcome.UnitsIssued, ratePercent, units, netTax)
            : new FundTaxDecision(FundTaxLineOutcome.NothingToAdjust, ratePercent, 0m, netTax);
    }

    /// <summary>R30: the last day of the month after a quarter that ends on <paramref name="to"/>, by which the Act asks for the
    /// payment.</summary>
    public static DateOnly PaymentDueOn(DateOnly to) => EndOfMonthAfter(to, 1);

    /// <summary>R30: the last day of the second month after it, by which the Act asks for the adjustment of the unit
    /// holders.</summary>
    public static DateOnly AdjustmentDueOn(DateOnly to) => EndOfMonthAfter(to, 2);

    /// <summary>The last quarter of a fund that stops being a PIE can end inside a month (fund-limits R25).</summary>
    private static DateOnly EndOfMonthAfter(DateOnly to, int months) => new DateOnly(to.Year, to.Month, 1).AddMonths(months + 1).AddDays(-1);

    /// <summary>R8: the last day for the IRD number of who became a unit holder on <paramref name="becameHolderOn"/>.</summary>
    public static DateOnly IrdNumberDueBy(DateOnly becameHolderOn) => becameHolderOn.AddDays(DaysForTheIrdNumber);

    /// <summary>R8: whether a New Zealand resident has not given their IRD number, and the day for it has passed.</summary>
    public static bool IsIrdNumberOverdue(CustomerTaxProfile profile, DateOnly becameHolderOn, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return profile is { TaxResidency: TaxResidency.NewZealand, IrdNumberHeld: false } && today > IrdNumberDueBy(becameHolderOn);
    }
}
