using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Ledger;

namespace MyWealthV2.Application.LedgerReplays;

/// <summary>The plan of one ledger replay and, when the holding was rebuilt, its record (ledger-replay R15).</summary>
public sealed record LedgerReplayResult(HoldingRebuildPlan Plan, LedgerReplay? Record);

/// <summary>
/// Replays one holding (ledger-replay §7). A hand entry and a hand reverse on an External account call the same method
/// inside their own database transaction (backdated-entries R18, R25).
/// </summary>
public interface ILedgerReplays
{
    /// <summary>
    /// R15, R16, R20–R22: must be called inside a database transaction that already holds the lock on the Account row.
    /// Reads the legs and the <c>Holdings</c> row, plans, and on <c>Rebuilt</c> restates the legs, writes the row and
    /// adds the record. It does not commit.
    /// Backdated-entries R18–R21, R29: with <paramref name="causeTransactionId"/>, the entry or the Reversal whose legs
    /// were just saved, the row is stale, so the plan is made as if it agreed: <c>Unchanged</c> writes the row from the
    /// legs and no record, <c>Rebuilt</c> records the row as read as <c>projectionBefore</c>, and <c>Fault</c> or
    /// <c>Unbalanced</c> write nothing and leave the decision to the caller.
    /// Reverse-in-any-order R20: a flow with no person passes <paramref name="createdBy"/>, its system name, for the
    /// rows it adds; a person's request is named by the audit interceptor.
    /// </summary>
    Task<LedgerReplayResult> ReplayHoldingAsync(
        int tenantId,
        int accountId,
        int instrumentId,
        LedgerReplayCause cause,
        int? ranByUserId,
        CancellationToken cancellationToken,
        int? causeTransactionId = null,
        string? createdBy = null);
}

/// <summary>
/// R15, R16, R20–R22: reads the legs and the row of one holding under the caller's Account lock, plans with
/// <see cref="HoldingRebuild.Plan"/>, and on <c>Rebuilt</c> restates each leg through
/// <see cref="Transaction.RestateReleasedCost"/>, writes the row with <c>HoldingProjection</c> and adds the record.
/// Every query names the Tenant; the tenant filter is not relied on, because a SystemAdmin has no Tenant.
/// </summary>
public sealed class LedgerReplays(IApplicationDbContext db, TimeProvider time) : ILedgerReplays
{
    public async Task<LedgerReplayResult> ReplayHoldingAsync(
        int tenantId,
        int accountId,
        int instrumentId,
        LedgerReplayCause cause,
        int? ranByUserId,
        CancellationToken cancellationToken,
        int? causeTransactionId = null,
        string? createdBy = null)
    {
        // R16: the plan is made from what is read here, after the lock.
        var legs = await HoldingPositions.ReadLegsAsync(db, tenantId, accountId, instrumentId, cancellationToken);
        var projection = await db.Holdings.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenantId && row.AccountId == accountId && row.InstrumentId == instrumentId)
            .Select(row => new HoldingFigure(row.Quantity, row.CostAmount))
            .SingleOrDefaultAsync(cancellationToken);

        // Backdated-entries R18, R29: the new leg has made the row stale, so the plan takes the row as agreeing and the
        // record keeps the row as it was read.
        var planned = causeTransactionId is null
            ? projection
            : new HoldingFigure(legs.Sum(leg => leg.Quantity), legs.Sum(leg => leg.Cost));
        var plan = HoldingRebuild.Plan(legs, planned) with { ProjectionBefore = projection };
        if (plan.Outcome != HoldingRebuildOutcome.Rebuilt)
        {
            // Backdated-entries R20: nothing to restate, so the row is written from the legs, with no record.
            if (causeTransactionId is not null && plan.Outcome == HoldingRebuildOutcome.Unchanged)
            {
                await HoldingProjection.SyncAsync(db, tenantId, accountId, [instrumentId], cancellationToken, createdBy);
                await db.SaveChangesAsync(cancellationToken);
            }

            // R25: nothing is written when nothing is rebuilt.
            return new LedgerReplayResult(plan, null);
        }

        // R3–R5: only the cost of each restated leg changes.
        var ids = plan.Restatements.Select(row => row.Leg.TransactionId).ToList();
        var transactions = await db.Transactions.IgnoreQueryFilters()
            .Include(row => row.SecurityLegs)
            .Where(row => row.TenantId == tenantId && ids.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        foreach (var restatement in plan.Restatements)
        {
            transactions[restatement.Leg.TransactionId].RestateReleasedCost(accountId, instrumentId, restatement.CostAfter);
        }

        await db.SaveChangesAsync(cancellationToken);

        // R14: the row is the sum of the legs, which is now the walk.
        await HoldingProjection.SyncAsync(db, tenantId, accountId, [instrumentId], cancellationToken, createdBy);

        // R20: the platform time, read after the lock; the cost currency is the Instrument's quote currency.
        var costCurrency = await db.Instruments.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenantId && row.Id == instrumentId)
            .Select(row => row.QuoteCurrency)
            .SingleAsync(cancellationToken);
        var record = LedgerReplay.Record(
            plan, tenantId, accountId, instrumentId, cause, ranByUserId, time.GetUtcNow(), costCurrency.Trim(), causeTransactionId);
        record.CreatedBy = createdBy;
        db.LedgerReplays.Add(record);

        // R22: the legs, the row and the record are saved in the caller's database transaction.
        await db.SaveChangesAsync(cancellationToken);
        return new LedgerReplayResult(plan, record);
    }
}
