namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>Fund-tax-statements R27: the income and the loss that were attributed to unit holders of one rate.</summary>
public sealed record AttributedAtRate(decimal Income, decimal Loss);

/// <summary>Fund-tax-statements R27: the figures of a quarter under the names of Inland Revenue's periodic return.</summary>
public sealed record QuarterReturnFigures
{
    private static readonly AttributedAtRate None = new(0m, 0m);

    private QuarterReturnFigures()
    {
    }

    public DateOnly PeriodEnd { get; private init; }

    public decimal TotalInvestmentAssetValue { get; private init; }

    public decimal GrossIncome { get; private init; }

    public decimal DeductibleExpenses { get; private init; }

    public decimal NetIncome { get; private init; }

    public decimal CombinedIncome { get; private init; }

    public decimal TaxableIncome { get; private init; }

    public decimal TaxableLoss { get; private init; }

    public decimal IncomeNotAttributed { get; private init; }

    public decimal UnattributedAmount { get; private init; }

    public decimal IncomeOfExitedInvestors { get; private init; }

    public decimal TotalIncomeToAttribute { get; private init; }

    public decimal TotalLossToAttribute { get; private init; }

    public AttributedAtRate Zero { get; private init; } = None;

    public AttributedAtRate Low { get; private init; } = None;

    public AttributedAtRate Mid { get; private init; } = None;

    public AttributedAtRate Top { get; private init; } = None;

    public decimal TaxLiability { get; private init; }

    public decimal ExitedInvestorsTaxPayment { get; private init; }

    public decimal NetTaxLiability { get; private init; }

    public decimal ForeignTaxCredit { get; private init; }

    public decimal ImputationCredit { get; private init; }

    public bool Complete { get; private init; }

    public IReadOnlyList<DateOnly> IncompleteDays { get; private init; } = [];

    public DateOnly ReturnDueOn { get; private init; }

    public static QuarterReturnFigures From(
        FundTaxQuarter quarter, IReadOnlyCollection<FundIncome> incomes, IReadOnlyCollection<FundAttribution> attributions, decimal assets) => new();
}
