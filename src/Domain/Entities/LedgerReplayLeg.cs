namespace MyWealthV2.Domain.Entities;

/// <summary>
/// One restated leg of a ledger replay (ledger-replay R21): the Transaction of the leg, the cost before and the cost
/// after. The Account and the Instrument are those of the <see cref="LedgerReplay"/>. Never changed (R23).
/// </summary>
public class LedgerReplayLeg
{
    private LedgerReplayLeg()
    {
    }

    public long Id { get; private set; }

    public int TenantId { get; private set; }

    public int LedgerReplayId { get; private set; }

    public int TransactionId { get; private set; }

    public decimal CostBefore { get; private set; }

    public decimal CostAfter { get; private set; }

    internal static LedgerReplayLeg Create(int tenantId, int transactionId, decimal costBefore, decimal costAfter) =>
        new() { TenantId = tenantId, TransactionId = transactionId, CostBefore = costBefore, CostAfter = costAfter };
}
