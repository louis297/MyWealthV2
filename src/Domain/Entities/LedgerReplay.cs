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

    /// <summary>Backdated-entries R28: the hand entry or the Reversal that caused the record; none for a repair.</summary>
    public int? CauseTransactionId { get; private set; }

    public IReadOnlyList<LedgerReplayLeg> Legs => _legs;

    /// <summary>R20, R21: the record of a <see cref="HoldingRebuildOutcome.Rebuilt"/> plan; any other outcome is
    /// refused (R25). Backdated-entries R28: an <c>Entry</c> or a <c>Reversal</c> names the Transaction that caused it,
    /// and an <c>Entry</c> its person.</summary>
    public static LedgerReplay Record(
        HoldingRebuildPlan plan,
        int tenantId,
        int accountId,
        int instrumentId,
        LedgerReplayCause cause,
        int? ranByUserId,
        DateTimeOffset replayedAt,
        string costCurrency,
        int? causeTransactionId = null,
        Guid? publicId = null)
    {
        if (plan.Outcome != HoldingRebuildOutcome.Rebuilt || plan.After is not { } after)
        {
            throw new DomainException("Only a rebuilt holding is recorded.");
        }

        if (!Enum.IsDefined(cause))
        {
            throw new DomainException("Unknown ledger replay cause.");
        }

        if (cause == LedgerReplayCause.Repair && ranByUserId is null)
        {
            throw new DomainException("A ledger repair names the person who ran it.");
        }

        // Backdated-entries R28: an entry or a reverse names the Transaction that caused it; a repair names none.
        if ((cause == LedgerReplayCause.Repair) != (causeTransactionId is null))
        {
            throw new DomainException(cause == LedgerReplayCause.Repair
                ? "A ledger repair names no Transaction."
                : "A ledger replay caused by an entry or a reverse names its Transaction.");
        }

        if (cause == LedgerReplayCause.Entry && ranByUserId is null)
        {
            throw new DomainException("A ledger replay caused by an entry names the person who entered it.");
        }

        var record = new LedgerReplay
        {
            PublicId = publicId ?? Guid.NewGuid(),
            TenantId = tenantId,
            AccountId = accountId,
            InstrumentId = instrumentId,
            Cause = cause,
            RanByUserId = ranByUserId,
            ReplayedAt = replayedAt,
            Quantity = after.Quantity,
            CostCurrency = costCurrency,
            CostBefore = plan.Before.Cost,
            CostAfter = after.Cost,
            ProjectionQuantityBefore = plan.ProjectionBefore?.Quantity,
            ProjectionCostBefore = plan.ProjectionBefore?.Cost,
            RestatedLegs = plan.Restatements.Count,
            CauseTransactionId = causeTransactionId
        };
        record._legs.AddRange(plan.Restatements.Select(row =>
            LedgerReplayLeg.Create(tenantId, row.Leg.TransactionId, row.CostBefore, row.CostAfter)));
        return record;
    }
}
