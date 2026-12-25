namespace MyWealthV2.Application.LedgerChecks;

/// <summary>The item of <c>GET /tenants/{tenantId}/ledger-check</c> (ledger-check R25, §8.1).</summary>
public sealed record LedgerCheckDto(
    Guid TenantId,
    Guid? AccountId,
    DateTimeOffset LedgerReadAt,
    LedgerCheckCountsDto Checked,
    bool Agrees,
    IReadOnlyList<LedgerCheckHoldingDto> Holdings,
    IReadOnlyList<LedgerCheckAccountDto> Accounts);

/// <summary>How many holdings and how many Accounts were walked.</summary>
public sealed record LedgerCheckCountsDto(int Holdings, int Accounts);

/// <summary>The Account with its owner: <c>customerId</c>, or on a fund account <c>managedFundId</c> and
/// <c>managedFundName</c> (managed-funds R15).</summary>
public sealed record LedgerCheckAccountRefDto(
    Guid Id, string Name, Guid? CustomerId, Guid? ManagedFundId, string? ManagedFundName, string CustodyMode, string Currency);

public sealed record LedgerCheckInstrumentRefDto(Guid Id, string Symbol, string Name, string QuoteCurrency);

/// <summary>A quantity and a cost. The cost of a walk is <c>null</c> after a fault.</summary>
public sealed record LedgerFigureDto(decimal Quantity, decimal? Cost);

public sealed record LedgerCheckHoldingDto(
    LedgerCheckAccountRefDto Account,
    LedgerCheckInstrumentRefDto Instrument,
    string Status,
    LedgerFigureDto Legs,
    LedgerFigureDto? Projection,
    bool ProjectionAgrees,
    LedgerFigureDto Walk,
    decimal? CostDifference,
    int DifferingLegs,
    int LeftOutLegs,
    LedgerWalkFaultDto? Fault,
    IReadOnlyList<LedgerWalkStepDto> Steps);

public sealed record LedgerWalkFaultDto(string Kind, int Sequence, Guid TransactionId, DateTimeOffset BookedAt);

public sealed record LedgerWalkStepDto(
    int Sequence,
    Guid TransactionId,
    DateTimeOffset BookedAt,
    string Type,
    bool Releases,
    decimal Quantity,
    decimal Cost,
    decimal? ExpectedCost,
    bool Differs,
    decimal QuantityAfter,
    decimal? CostAfter);

public sealed record LedgerCheckAccountDto(LedgerCheckAccountRefDto Account, decimal Balance, LedgerCashStepDto FirstBelowZero);

public sealed record LedgerCashStepDto(Guid TransactionId, DateTimeOffset BookedAt, string Type, decimal Amount, decimal BalanceAfter);
