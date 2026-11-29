using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Ledger;

namespace MyWealthV2.Application.LedgerReplays;

/// <summary>The plan of one ledger replay and, when the holding was rebuilt, its record (ledger-replay R15).</summary>
public sealed record LedgerReplayResult(HoldingRebuildPlan Plan, LedgerReplay? Record);

/// <summary>
/// Replays one holding (ledger-replay §7). Roadmap LR3 and LR4 call the same method inside the database transaction of
/// the entry or the Reversal that causes the replay.
/// </summary>
public interface ILedgerReplays
{
    /// <summary>
    /// R15, R16, R20–R22: must be called inside a database transaction that already holds the lock on the Account row.
    /// Reads the legs and the <c>Holdings</c> row, plans, and on <c>Rebuilt</c> restates the legs, writes the row and
    /// adds the record. It does not commit.
    /// </summary>
    Task<LedgerReplayResult> ReplayHoldingAsync(
        int tenantId,
        int accountId,
        int instrumentId,
        LedgerReplayCause cause,
        int? ranByUserId,
        CancellationToken cancellationToken);
}

public sealed class LedgerReplays : ILedgerReplays
{
    public Task<LedgerReplayResult> ReplayHoldingAsync(
        int tenantId,
        int accountId,
        int instrumentId,
        LedgerReplayCause cause,
        int? ranByUserId,
        CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
