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

/// <summary>An item of <c>GET /ledger-replays</c> (ledger-replay R37).</summary>
public sealed record LedgerReplayDto(
    Guid Id,
    Guid TenantId,
    LedgerCheckAccountRefDto Account,
    LedgerCheckInstrumentRefDto Instrument,
    string Cause,
    Guid? CauseTransactionId,
    DateTimeOffset ReplayedAt,
    LedgerReplayPersonDto? RanBy,
    decimal Quantity,
    string CostCurrency,
    decimal CostBefore,
    decimal CostAfter,
    LedgerReplayFigureDto? ProjectionBefore,
    int RestatedLegs);

/// <summary>The item of <c>GET /ledger-replays/{id}</c>: the list item with its restated legs (ledger-replay R38).</summary>
public sealed record LedgerReplayItemDto(
    Guid Id,
    Guid TenantId,
    LedgerCheckAccountRefDto Account,
    LedgerCheckInstrumentRefDto Instrument,
    string Cause,
    Guid? CauseTransactionId,
    DateTimeOffset ReplayedAt,
    LedgerReplayPersonDto? RanBy,
    decimal Quantity,
    string CostCurrency,
    decimal CostBefore,
    decimal CostAfter,
    LedgerReplayFigureDto? ProjectionBefore,
    int RestatedLegs,
    IReadOnlyList<LedgerReplayLegDto> Legs);

public sealed record LedgerReplayPersonDto(Guid Id, string Name);

/// <summary>The <c>Holdings</c> row before a ledger replay.</summary>
public sealed record LedgerReplayFigureDto(decimal Quantity, decimal Cost);

/// <summary>One restated leg, by its Transaction.</summary>
public sealed record LedgerReplayLegDto(
    Guid TransactionId,
    DateTimeOffset BookedAt,
    string Type,
    decimal Quantity,
    decimal CostBefore,
    decimal CostAfter);
