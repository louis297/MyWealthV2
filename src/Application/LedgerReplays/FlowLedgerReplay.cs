using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Ledger;

namespace MyWealthV2.Application.LedgerReplays;

/// <summary>
/// Outside-date booking R22, R23: a fill or an in-kind transfer booked on its outside date ends with a ledger replay of
/// its holding, in the database transaction of the flow and under the Account lock it holds, in place of the
/// projection upsert. Its record has the cause <c>Entry</c>, the flow's Transaction and no person.
/// </summary>
internal static class FlowLedgerReplay
{
    public static async Task AfterEntryAsync(
        ILedgerReplays ledgerReplays,
        int tenantId,
        int accountId,
        int instrumentId,
        int transactionId,
        CancellationToken cancellationToken)
    {
        var replay = await ledgerReplays.ReplayHoldingAsync(
            tenantId, accountId, instrumentId, LedgerReplayCause.Entry, null, cancellationToken, transactionId, SystemActor.Name);

        // R25: the plan with the leg in its place was neither Fault nor Unbalanced before the Transaction was built.
        if (replay.Plan.Outcome is HoldingRebuildOutcome.Fault or HoldingRebuildOutcome.Unbalanced)
        {
            throw new InvalidOperationException(
                $"The ledger replay after Transaction {transactionId} was {replay.Plan.Outcome}; the fit check let it through.");
        }
    }
}
