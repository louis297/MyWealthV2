using MyWealthV2.Application.LedgerChecks;

namespace MyWealthV2.Application.LedgerReplays;

/// <summary>The result of <c>POST /ledger-replays</c> (ledger-replay R33, §8.1).</summary>
public sealed record RepairLedgerResultDto(
    Guid TenantId,
    Guid? AccountId,
    Guid? InstrumentId,
    int Checked,
    int Unchanged,
    IReadOnlyList<RebuiltHoldingDto> Rebuilt,
    IReadOnlyList<NotRebuiltHoldingDto> NotRebuilt);

/// <summary>A holding with outcome <c>Rebuilt</c>; <paramref name="Id"/> is the <c>LedgerReplay</c>.</summary>
public sealed record RebuiltHoldingDto(
    Guid Id,
    LedgerCheckAccountRefDto Account,
    LedgerCheckInstrumentRefDto Instrument,
    decimal Quantity,
    string CostCurrency,
    decimal CostBefore,
    decimal CostAfter,
    int RestatedLegs);

/// <summary>A candidate with outcome <c>Fault</c> or <c>Unbalanced</c>; <paramref name="Fault"/> is <c>null</c> for
/// <c>Unbalanced</c>.</summary>
public sealed record NotRebuiltHoldingDto(
    LedgerCheckAccountRefDto Account,
    LedgerCheckInstrumentRefDto Instrument,
    string Reason,
    LedgerWalkFaultDto? Fault);
