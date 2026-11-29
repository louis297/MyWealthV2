namespace MyWealthV2.Domain.Entities;

public class TransactionSecurityLeg : BaseAuditableEntity
{
    private TransactionSecurityLeg()
    {
    }

    public int TenantId { get; private set; }

    public int TransactionId { get; private set; }

    public int AccountId { get; private set; }

    public int InstrumentId { get; private set; }

    public decimal Quantity { get; private set; }

    public decimal CostAmount { get; private set; }

    public string CostCurrency { get; private set; } = string.Empty;

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>Ledger-replay R4: called only by <see cref="Transaction.RestateReleasedCost"/>.</summary>
    internal void RestateCost(decimal cost) => CostAmount = cost;

    internal static TransactionSecurityLeg Create(
        int tenantId,
        int accountId,
        int instrumentId,
        decimal quantity,
        decimal costAmount,
        string costCurrency
    ) =>
        new()
        {
            TenantId = tenantId, AccountId = accountId, InstrumentId = instrumentId, Quantity = quantity, CostAmount = costAmount, CostCurrency = costCurrency
        };
}
