using MyWealthV2.Domain.Tax;

namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>Fund-tax-statements R27: the income and the loss that were attributed to unit holders of one rate, each 0 or
/// more.</summary>
public sealed record AttributedAtRate(decimal Income, decimal Loss);

/// <summary>
/// The figures of an applied quarter of a managed fund under the names of Inland Revenue's periodic return, with its positions
/// (docs/features/fund-tax-statements.md R27 to R29, R31, R32). In NZD, to the cent. Worked out when they are asked for, from rows that
/// no longer change, and stored nowhere. A position that is always 0.00 for a fund of the platform is not here.
/// </summary>
public sealed record QuarterReturnFigures
{
    private QuarterReturnFigures()
    {
    }

    /// <summary>Position 5.</summary>
    public required DateOnly PeriodEnd { get; init; }

    /// <summary>Position 6: the assets of the fund valuation of the last day.</summary>
    public required decimal TotalInvestmentAssetValue { get; init; }

    /// <summary>Position 7.</summary>
    public required decimal GrossIncome { get; init; }

    /// <summary>Position 8.</summary>
    public required decimal DeductibleExpenses { get; init; }

    /// <summary>Position 9.</summary>
    public decimal NetIncome => GrossIncome - DeductibleExpenses;

    /// <summary>Position 11: no fund has a land class income.</summary>
    public decimal CombinedIncome => NetIncome;

    /// <summary>Position 16: the fund charges no fee to one unit holder.</summary>
    public decimal TaxableIncome => TotalIncomeToAttribute;

    /// <summary>Position 17.</summary>
    public decimal TaxableLoss => TotalLossToAttribute;

    /// <summary>Position 18, R29: the income of nobody. The platform works out no tax on it.</summary>
    public decimal IncomeNotAttributed => FundTaxRules.Money(UnattributedAmount);

    /// <summary>R29: the same with its 8 decimals.</summary>
    public required decimal UnattributedAmount { get; init; }

    /// <summary>Position 19: it is in <see cref="Zero"/> too.</summary>
    public required decimal IncomeOfExitedInvestors { get; init; }

    /// <summary>Position 21.</summary>
    public decimal TotalIncomeToAttribute => Zero.Income + Low.Income + Mid.Income + Top.Income;

    /// <summary>Position 22.</summary>
    public decimal TotalLossToAttribute => Zero.Loss + Low.Loss + Mid.Loss + Top.Loss;

    /// <summary>Positions 23 and 24: who notified 0% and who left.</summary>
    public required AttributedAtRate Zero { get; init; }

    /// <summary>Positions 25 and 26: 10.5%.</summary>
    public required AttributedAtRate Low { get; init; }

    /// <summary>Positions 27 and 28: 17.5%.</summary>
    public required AttributedAtRate Mid { get; init; }

    /// <summary>Positions 29 and 30: 28%.</summary>
    public required AttributedAtRate Top { get; init; }

    /// <summary>Position 31; below 0 it is a credit.</summary>
    public required decimal TaxLiability { get; init; }

    /// <summary>Position 32: the value of the holdings that were cancelled whole.</summary>
    public required decimal ExitedInvestorsTaxPayment { get; init; }

    /// <summary>Position 33: the tax payable of the quarter.</summary>
    public decimal NetTaxLiability => TaxLiability + ExitedInvestorsTaxPayment;

    /// <summary>Position 34.</summary>
    public required decimal ForeignTaxCredit { get; init; }

    /// <summary>Position 36.</summary>
    public required decimal ImputationCredit { get; init; }

    /// <summary>R31: false for a quarter that was held and released.</summary>
    public required bool Complete { get; init; }

    /// <summary>R31: the days whose income left something out, oldest first.</summary>
    public required IReadOnlyList<DateOnly> IncompleteDays { get; init; }

    /// <summary>R32: the day the Act names for the return of the quarter, and for its payment.</summary>
    public required DateOnly ReturnDueOn { get; init; }

    /// <summary>R27: the figures of <paramref name="quarter"/>, with its lines, from the fund incomes and the attributions of its days
    /// and the <paramref name="assets"/> of the fund valuation of its last day. The only way to build them.</summary>
    public static QuarterReturnFigures From(
        FundTaxQuarter quarter, IReadOnlyCollection<FundIncome> incomes, IReadOnlyCollection<FundAttribution> attributions, decimal assets)
    {
        ArgumentNullException.ThrowIfNull(quarter);
        ArgumentNullException.ThrowIfNull(incomes);
        ArgumentNullException.ThrowIfNull(attributions);
        if (quarter.Status != FundTaxQuarterStatus.Applied)
        {
            throw new DomainException("A quarter has return figures once it is applied.");
        }

        if (incomes.Select(income => income.Date).Concat(attributions.Select(attribution => attribution.Date))
            .Any(day => day < quarter.From || day > quarter.To))
        {
            throw new DomainException("The return figures of a quarter read its own days.");
        }

        var taxed = quarter.Lines.Where(line => KindOf(line) == TaxLineKind.Taxed).ToList();
        var exited = quarter.Lines.Where(line => line.Outcome == FundTaxLineOutcome.Exited).ToList();
        var figures = new QuarterReturnFigures
        {
            PeriodEnd = quarter.To,
            TotalInvestmentAssetValue = FundTaxRules.Money(assets),
            GrossIncome = FundTaxRules.Money(incomes.Sum(income => income.AssessableIncome)),
            DeductibleExpenses = FundTaxRules.Money(incomes.Sum(income => income.Deductions)),
            UnattributedAmount = attributions.Sum(attribution => attribution.UnattributedAmount),
            IncomeOfExitedInvestors = exited.Sum(UnitHolderTaxSummary.IncomeOf),
            Zero = Attributed(quarter.Lines.Where(line => KindOf(line) == TaxLineKind.ZeroRated)),
            Low = Attributed(taxed.Where(line => line.RatePercent == PrescribedInvestorRates.Low)),
            Mid = Attributed(taxed.Where(line => line.RatePercent == PrescribedInvestorRates.Mid)),
            Top = Attributed(taxed.Where(line => line.RatePercent == PrescribedInvestorRates.Default)),
            TaxLiability = taxed.Sum(line => line.NetTax),
            ExitedInvestorsTaxPayment = exited.Sum(line => line.Amount!.Value),
            ForeignTaxCredit = taxed.Sum(line => line.ForeignTaxCreditsUsed),
            ImputationCredit = taxed.Sum(line => line.ImputationCreditsUsed),
            Complete = quarter.Complete,
            IncompleteDays = attributions.Where(attribution => !attribution.Complete).Select(attribution => attribution.Date).Order().ToList(),
            ReturnDueOn = FundTaxRules.PaymentDueOn(quarter.To)
        };

        // R28: by construction. A quarter whose figures do not come to what the fund owes is a fault, and no figure of it is given.
        return figures.NetTaxLiability == quarter.TaxPayable
            ? figures
            : throw new InvalidOperationException("The return figures of the quarter do not come to its tax payable.");
    }

    private static TaxLineKind KindOf(FundTaxLine line) => TaxLineKinds.Of(line.Outcome!.Value);

    private static AttributedAtRate Attributed(IEnumerable<FundTaxLine> lines)
    {
        var amounts = lines.Select(UnitHolderTaxSummary.IncomeOf).ToList();
        return new AttributedAtRate(amounts.Where(amount => amount > 0m).Sum(), -amounts.Where(amount => amount < 0m).Sum());
    }
}
