using MyWealthV2.Domain.Ledger;

namespace MyWealthV2.Application.LedgerChecks;

/// <summary>The check of one holding, by its internal keys (ledger-check R17–R20).</summary>
public sealed record HoldingCheckRow(int AccountId, int InstrumentId, HoldingCheck Check);

/// <summary>The cash walk of one Account, by its internal key (ledger-check R14–R16).</summary>
public sealed record CashCheckRow(int AccountId, CashWalkResult Walk);

/// <summary>Every holding and every Account walked, and the platform time of the read (ledger-check R26).</summary>
public sealed record LedgerCheckRead(
    DateTimeOffset ReadAt,
    IReadOnlyList<HoldingCheckRow> Holdings,
    IReadOnlyList<CashCheckRow> Accounts);

/// <summary>
/// Works the ledger check out from the ledger as it stands (ledger-check §7). Roadmap LR2 calls the same walk before
/// it writes.
/// </summary>
public interface ILedgerChecks
{
    /// <summary>
    /// R17, R26: walks every holding with a security leg and every Account with a cash leg of the Tenant, or of one of
    /// its Accounts, from one read at SNAPSHOT. Writes nothing.
    /// </summary>
    Task<LedgerCheckRead> CheckAsync(int tenantId, int? accountId, CancellationToken cancellationToken);
}

public sealed class LedgerChecks : ILedgerChecks
{
    public Task<LedgerCheckRead> CheckAsync(int tenantId, int? accountId, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
