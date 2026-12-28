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
    /// <summary>R11: a share of a day is kept to 8 decimals.</summary>
    public const int ShareDecimals = 8;

    /// <summary>R15: tax and credits are in NZD.</summary>
    public const int MoneyDecimals = 2;

    /// <summary>R13: the quarter <paramref name="day"/> is in, as the date is written.</summary>
    public static FundTaxPeriod QuarterOf(DateOnly day) => default;

    /// <summary>R13: the quarter of <paramref name="day"/> for a fund that is a multi-rate PIE from
    /// <paramref name="multiRatePieFrom"/>.</summary>
    public static FundTaxPeriod QuarterOf(DateOnly day, DateOnly multiRatePieFrom) => default;

    /// <summary>R11: the part of <paramref name="figure"/> that <paramref name="units"/> have, out of
    /// <paramref name="unitsOnIssue"/>.</summary>
    public static decimal Share(decimal figure, decimal units, decimal unitsOnIssue) => 0m;

    /// <summary>R14: a sum of shares as the credit of a quarter, rounded once.</summary>
    public static decimal Money(decimal sum) => 0m;

    /// <summary>R15: the rate times the amount, rounded once. Below 0 for a net loss.</summary>
    public static decimal Tax(decimal ratePercent, decimal attributedAmount) => 0m;

    /// <summary>R15 to R17: the tax at <paramref name="ratePercent"/>, foreign tax used first and only up to it, then the imputation
    /// credits in full. Foreign tax that is not used is carried forward in quarters 1 to 3 and forfeited in quarter 4.</summary>
    public static FundTaxFigures Work(
        decimal ratePercent, decimal attributedAmount, decimal foreignTaxCreditsBroughtForward, decimal foreignTaxCredits,
        decimal imputationCredits, int quarter) => new(0m, 0m, 0m, 0m, 0m);

    /// <summary>R20: what <paramref name="held"/> units are worth at <paramref name="price"/>, rounded down.</summary>
    public static decimal Value(decimal held, decimal price, int moneyDecimals) => 0m;

    /// <summary>R21: the tax the fund would owe for the unit holder is as much as what they hold is worth, or more.</summary>
    public static bool IsExiting(decimal tax, decimal value) => false;

    /// <summary>R22: the units that pay <paramref name="netTax"/>, rounded up and never more than <paramref name="held"/>.</summary>
    public static decimal UnitsToCancel(decimal netTax, decimal price, int unitDecimals, decimal held) => 0m;

    /// <summary>R22: the units that a credit of minus <paramref name="netTax"/> gives, rounded down.</summary>
    public static decimal UnitsToIssue(decimal netTax, decimal price, int unitDecimals) => 0m;

    /// <summary>R20: what is done with a line of an Account that holds <paramref name="held"/> units at <paramref name="price"/>.</summary>
    public static FundTaxDecision Decide(
        decimal ratePercent, decimal tax, decimal netTax, decimal held, decimal price, int unitDecimals, int moneyDecimals) =>
        new(FundTaxLineOutcome.NothingToAdjust, 0m, 0m, 0m);
}
