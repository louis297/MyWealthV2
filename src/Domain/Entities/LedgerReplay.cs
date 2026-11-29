using MyWealthV2.Domain.Ledger;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// The record of one ledger replay of one holding (ledger-replay R20, ADR 0022 rule 12): the cause, the person, the
/// quantity, the cost before and after, the <c>Holdings</c> row before, and one leg per restated leg. Written in the
/// database transaction of the change and never changed (R22, R23).
/// </summary>
public class LedgerReplay : BaseAuditableEntity
{
    private readonly List<LedgerReplayLeg> _legs = [];

    private LedgerReplay()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int AccountId { get; private set; }

    public int InstrumentId { get; private set; }

    public LedgerReplayCause Cause { get; private set; }

    public int? RanByUserId { get; private set; }

    public DateTimeOffset ReplayedAt { get; private set; }

    public decimal Quantity { get; private set; }

    public string CostCurrency { get; private set; } = string.Empty;

    public decimal CostBefore { get; private set; }

    public decimal CostAfter { get; private set; }

    public decimal? ProjectionQuantityBefore { get; private set; }

    public decimal? ProjectionCostBefore { get; private set; }

    public int RestatedLegs { get; private set; }

    public IReadOnlyList<LedgerReplayLeg> Legs => _legs;

    /// <summary>R20, R21: the record of a <see cref="HoldingRebuildOutcome.Rebuilt"/> plan; any other outcome is
    /// refused (R25).</summary>
    public static LedgerReplay Record(
        HoldingRebuildPlan plan,
        int tenantId,
        int accountId,
        int instrumentId,
        LedgerReplayCause cause,
        int? ranByUserId,
        DateTimeOffset replayedAt,
        string costCurrency,
        Guid? publicId = null) =>
        new();
}
