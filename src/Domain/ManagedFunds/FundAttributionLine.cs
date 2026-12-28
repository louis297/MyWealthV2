namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>The share of one Account in the income of a managed fund of one day (docs/features/fund-tax.md R10, R11). Never changed
/// after it is stored.</summary>
public class FundAttributionLine
{
    private FundAttributionLine()
    {
    }

    public long Id { get; private set; }

    public int TenantId { get; private set; }

    public long FundAttributionId { get; private set; }

    public int AccountId { get; private set; }

    /// <summary>What the Account held at the end of the day before; above 0.</summary>
    public decimal Units { get; private set; }

    /// <summary>Below 0: a share of the tax loss of the day.</summary>
    public decimal Amount { get; private set; }

    public decimal ImputationCredit { get; private set; }

    public decimal ForeignTaxCredit { get; private set; }

    internal static FundAttributionLine Of(FundIncome income, int accountId, decimal units, decimal unitsOnIssue) => new()
    {
        TenantId = income.TenantId,
        AccountId = accountId,
        Units = units,
        Amount = FundTaxRules.Share(income.TaxableAmount, units, unitsOnIssue),
        ImputationCredit = FundTaxRules.Share(income.ImputationCredits, units, unitsOnIssue),
        ForeignTaxCredit = FundTaxRules.Share(income.ForeignTaxCredits, units, unitsOnIssue)
    };
}
