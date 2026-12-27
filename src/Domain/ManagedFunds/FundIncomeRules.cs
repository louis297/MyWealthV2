namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What the FIF treatment of an Instrument makes of a holding, a dividend or a sale of a fund (docs/features/fund-income.md
/// R10): the status and the reason of its line, no line at all, or a fund that waits until a person has classified it.</summary>
public readonly record struct FundIncomeTreatment(FundIncomeLineStatus? Status, FundIncomeLineReason? Reason, bool Waits)
{
    public static readonly FundIncomeTreatment NoLine = new(null, null, false);

    public static readonly FundIncomeTreatment Wait = new(null, null, true);

    public static FundIncomeTreatment Line(FundIncomeLineStatus status, FundIncomeLineReason? reason = null) => new(status, reason, false);
}

/// <summary>The figures of a line that the totals of its day read (R18, R19). <paramref name="Amount"/> and the credits are in
/// NZD.</summary>
public readonly record struct FundIncomeFigures(
    FundIncomeLineStatus Status, decimal? Amount, decimal? ImputationCredit = null, decimal? ForeignTax = null);

/// <summary>R18 to R20: the totals of one day, in NZD.</summary>
public sealed record FundIncomeTotals(
    decimal AssessableIncome,
    decimal Deductions,
    decimal NotIncomeAmount,
    decimal ImputationCredits,
    decimal ForeignTaxCredits,
    int IncompleteLines)
{
    public decimal NetAmount => AssessableIncome - Deductions;

    /// <summary>R18: above 0 the taxable income of the day, below 0 its tax loss. The platform has no other loss to take off.</summary>
    public decimal TaxableAmount => NetAmount;

    public bool Complete => IncompleteLines == 0;
}

/// <summary>The arithmetic of the income of a managed fund (docs/features/fund-income.md R10, R11, R18, R19). Reads no clock and no
/// store.</summary>
public static class FundIncomeRules
{
    /// <summary>R11: an amount of the periodic method is kept to 8 decimals, as a fund charge accrual is.</summary>
    public const int AmountDecimals = 8;

    /// <summary>R11: <c>rate × openingValue ÷ daysInTaxYear</c>, for one day.</summary>
    public static decimal PeriodicAmount(decimal openingValue, decimal rate, int daysInTaxYear) =>
        decimal.Round(rate * openingValue / daysInTaxYear, AmountDecimals, MidpointRounding.AwayFromZero);

    /// <summary>R11: a holding held at the start of the day.</summary>
    public static FundIncomeTreatment ForHolding(FifTreatment treatment) => treatment switch
    {
        FifTreatment.NotForeign or FifTreatment.ExemptAsxListed => FundIncomeTreatment.NoLine,
        FifTreatment.Attributing => FundIncomeTreatment.Line(FundIncomeLineStatus.Income),
        _ => Other(treatment)
    };

    /// <summary>R12: a dividend that is counted on the day.</summary>
    public static FundIncomeTreatment ForDividend(FifTreatment treatment) => treatment switch
    {
        FifTreatment.NotForeign or FifTreatment.ExemptAsxListed => FundIncomeTreatment.Line(FundIncomeLineStatus.Income),
        FifTreatment.Attributing =>
            FundIncomeTreatment.Line(FundIncomeLineStatus.NotIncome, FundIncomeLineReason.FairDividendRateMethod),
        _ => Other(treatment)
    };

    /// <summary>R14: a sale booked on the day.</summary>
    public static FundIncomeTreatment ForDisposal(FifTreatment treatment) => treatment switch
    {
        FifTreatment.NotForeign or FifTreatment.ExemptAsxListed =>
            FundIncomeTreatment.Line(FundIncomeLineStatus.NotIncome, FundIncomeLineReason.ExcludedShareProceeds),
        FifTreatment.Attributing =>
            FundIncomeTreatment.Line(FundIncomeLineStatus.NotIncome, FundIncomeLineReason.FairDividendRateMethod),
        _ => Other(treatment)
    };

    /// <summary>R18 to R20: the totals of the <paramref name="lines"/> of a day. A line that is not worked out is counted as one and
    /// is in no total.</summary>
    public static FundIncomeTotals Totals(IEnumerable<FundIncomeFigures> lines)
    {
        var rows = lines.ToList();
        return new FundIncomeTotals(
            Of(FundIncomeLineStatus.Income).Sum(line => line.Amount ?? 0m),
            Of(FundIncomeLineStatus.Deduction).Sum(line => line.Amount ?? 0m),
            Of(FundIncomeLineStatus.NotIncome).Sum(line => line.Amount ?? 0m),
            Of(FundIncomeLineStatus.Income).Sum(line => line.ImputationCredit ?? 0m),
            Of(FundIncomeLineStatus.Income).Concat(Of(FundIncomeLineStatus.NotIncome)).Sum(line => line.ForeignTax ?? 0m),
            Of(FundIncomeLineStatus.NotWorkedOut).Count());

        IEnumerable<FundIncomeFigures> Of(FundIncomeLineStatus status) => rows.Where(line => line.Status == status);
    }

    /// <summary>R10: a person has said what the holding is and the platform has no rule for it, or nobody has said.</summary>
    private static FundIncomeTreatment Other(FifTreatment treatment) => treatment switch
    {
        FifTreatment.ExemptOther or FifTreatment.AttributingNoFdr =>
            FundIncomeTreatment.Line(FundIncomeLineStatus.NotWorkedOut, FundIncomeLineReason.Treatment),
        FifTreatment.NotClassified => FundIncomeTreatment.Wait,
        _ => throw new DomainException("Unknown FIF treatment.")
    };
}
