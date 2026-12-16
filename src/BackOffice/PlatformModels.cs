namespace MyWealthV2.BackOffice;

public sealed record TenantItem(
    Guid Id,
    string Name,
    string Code,
    string ReportingCurrency,
    IReadOnlyList<string> AllowedCustodyModes,
    bool IsActive,
    string RowVersion,
    string? BrokerConnection = null,
    DateOnly? ClosedThrough = null,
    FirmDetailsItem? FirmDetails = null,
    ComplianceItem? Compliance = null);

/// <summary>Compliance-role R14 (BO39): whether only the compliance officers of the tenant hold the compliance
/// permissions.</summary>
public sealed record ComplianceItem(bool Reserved);

/// <summary>Customer-statement R30: the firm details of a tenant, each a text or null.</summary>
public sealed record FirmDetailsItem(string? Name, string? Address, string? Contact, string? Note);

public sealed record TenantPage(
    IReadOnlyList<TenantItem> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record TenantAdminItem(
    Guid Id,
    Guid TenantId,
    string Name,
    string Email,
    string Status,
    bool IsActive,
    string RowVersion);

public sealed record TenantAdminPage(
    IReadOnlyList<TenantAdminItem> Items,
    int Page,
    int PageSize,
    int TotalCount);

/// <summary>BO37: a compliance officer, the item of a TenantAdmin.</summary>
public sealed record ComplianceOfficerItem(
    Guid Id,
    Guid TenantId,
    string Name,
    string Email,
    string Status,
    bool IsActive,
    string RowVersion);

public sealed record ComplianceOfficerPage(
    IReadOnlyList<ComplianceOfficerItem> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record ReportGrantItem(
    Guid Id,
    string Code,
    string Name,
    string Scope,
    bool IsActive,
    bool Granted);

public sealed record PlatformReportItem(
    Guid Id,
    string Code,
    string Name,
    string Scope,
    IReadOnlyList<string> AllowedTriggers,
    bool IsActive);

public sealed record CurrencyItem(string Code, string Name, bool IsActive);

public sealed record InstrumentItem(
    Guid Id,
    Guid TenantId,
    string Symbol,
    string Name,
    string QuoteCurrency,
    bool IsActive,
    string RowVersion,
    string? MarketDataConnection = null,
    string? IssuerCountry = null,
    IReadOnlyList<FifTreatmentItem>? FifTreatments = null);

/// <summary>One FIF treatment row of an instrument (instrument-tax-attributes §8.1).</summary>
public sealed record FifTreatmentItem(int TaxYear, string Treatment, string? Note);

/// <summary>One entry of <c>GET /countries</c>: an ISO 3166-1 alpha-2 code and its English short name.</summary>
public sealed record CountryItem(string Code, string Name);

public sealed record InstrumentPage(
    IReadOnlyList<InstrumentItem> Items,
    int Page,
    int PageSize,
    int TotalCount);

/// <summary>A tenant's client money account (docs/features/client-money-accounts.md §8.1).</summary>
public sealed record ClientMoneyAccountItem(
    Guid Id,
    Guid TenantId,
    string Currency,
    string BankName,
    string AccountName,
    string AccountNumber,
    bool IsActive,
    string RowVersion,
    DateTimeOffset Created,
    string BankConnection = "",
    ClientMoneyAccountFeed? BankFeed = null);

/// <summary>How the last read of a client money account's statement went (docs/features/deposit-matching.md R4).</summary>
public sealed record ClientMoneyAccountFeed(DateTimeOffset? LastSucceededAt, DateTimeOffset? LastFailedAt, string? LastFailure);

/// <summary>A tenant's safekeeping account at a custodian (docs/features/in-kind-transfers.md R7).</summary>
public sealed record SafekeepingAccountItem(
    Guid Id,
    string Currency,
    string CustodianName,
    string AccountName,
    string AccountNumber,
    string CustodianConnection,
    bool IsActive,
    string RowVersion,
    CustodianFeedState? CustodianFeed = null);

/// <summary>How the last read of a safekeeping account's custodian feed went, and when its positions are from (R7).</summary>
public sealed record CustodianFeedState(
    DateTimeOffset? LastSucceededAt, DateTimeOffset? LastFailedAt, string? LastFailure, DateTimeOffset? PositionsAt);

public sealed record SafekeepingAccountPage(IReadOnlyList<SafekeepingAccountItem> Items, int Page, int PageSize, int TotalCount);

/// <summary>A configured custodian connection (in-kind-transfers R1).</summary>
public sealed record CustodianConnectionItem(string Name, string Adapter);

public sealed record CustodianConnectionPage(IReadOnlyList<CustodianConnectionItem> Items, int Page, int PageSize, int TotalCount);

/// <summary>A configured bank connection (deposit-matching R3).</summary>
public sealed record BankConnectionItem(string Name, string Adapter);

public sealed record BankConnectionPage(IReadOnlyList<BankConnectionItem> Items, int Page, int PageSize, int TotalCount);

/// <summary>How the last read of a market data feed went (docs/features/simulated-instruments.md R5).</summary>
public sealed record MarketDataFeed(DateTimeOffset? LastSucceededAt, DateTimeOffset? LastFailedAt, string? LastFailure);

/// <summary>A configured market data connection and the state of its price feed (simulated-instruments R5) and its
/// corporate action feed (corporate-actions R38).</summary>
public sealed record MarketDataConnectionItem(
    string Name,
    string Adapter,
    string SymbolSuffix,
    MarketDataFeed? Prices,
    MarketDataFeed? CorporateActions);

/// <summary>A stored corporate action announcement (corporate-actions R14).</summary>
public sealed record CorporateActionAnnouncementItem(
    Guid Id,
    string Connection,
    string OutsideId,
    string PartyActionId,
    int Version,
    string PartyStatus,
    string Symbol,
    string Currency,
    string? Kind,
    int? RatioNew,
    int? RatioHeld,
    DateOnly ExDate,
    DateOnly? RecordDate,
    DateOnly? PaymentDate,
    DateTimeOffset ReceivedAt,
    string Status,
    string? SkipReason,
    DateTimeOffset? ProcessedAt,
    decimal? AmountPerShare = null,
    string? TaxSource = null,
    decimal? ImputationCreditPerShare = null,
    decimal? ForeignTaxRatePercent = null,
    decimal? ReinvestmentPrice = null);

public sealed record CorporateActionAnnouncementPage(IReadOnlyList<CorporateActionAnnouncementItem> Items, int Page, int PageSize, int TotalCount);

/// <summary>The state of a broker connection's report feed (orders R4).</summary>
public sealed record BrokerFeedState(DateTimeOffset? LastSucceededAt, DateTimeOffset? LastFailedAt, string? LastFailure);

/// <summary>A configured broker connection (orders R4).</summary>
public sealed record BrokerConnectionItem(
    string Name,
    string Adapter,
    BrokerFeedState? Reports,
    IReadOnlyList<string>? SettlementCurrencies = null);

public sealed record BrokerConnectionPage(IReadOnlyList<BrokerConnectionItem> Items, int Page, int PageSize, int TotalCount);

/// <summary>A stored execution report (orders R30). <see cref="Kind"/> is null for a kind the adapter did not know.</summary>
public sealed record ExecutionReportItem(
    Guid Id,
    string Connection,
    string OutsideId,
    string? Kind,
    string? ClientOrderId,
    string? BrokerOrderId,
    decimal? Quantity,
    decimal? Price,
    DateOnly? TradeDate,
    DateOnly? SettlementDate,
    string? ContractNote,
    string? FillOutsideId,
    DateOnly? SettledDate,
    string? Reason,
    DateTimeOffset ReceivedAt,
    string Status,
    string? SkipReason,
    DateTimeOffset? ProcessedAt,
    string? SettlementId = null);

public sealed record ExecutionReportPage(IReadOnlyList<ExecutionReportItem> Items, int Page, int PageSize, int TotalCount);

public sealed record MarketDataConnectionPage(IReadOnlyList<MarketDataConnectionItem> Items, int Page, int PageSize, int TotalCount);

public sealed record ClientMoneyAccountPage(
    IReadOnlyList<ClientMoneyAccountItem> Items,
    int Page,
    int PageSize,
    int TotalCount);

/// <summary>An interest run of a tenant (docs/features/interest-run.md R37).</summary>
public sealed record InterestRunItem(
    Guid Id,
    DateOnly AsOfDate,
    DateOnly PostingDate,
    string Trigger,
    int AccountsProcessed,
    int AccountsFailed,
    int PostingCount,
    IReadOnlyList<InterestRunTotal> Totals);

public sealed record InterestRunTotal(string Currency, int PostingCount, decimal GrossAmount, decimal TaxAmount);

public sealed record InterestRunPage(IReadOnlyList<InterestRunItem> Items, int Page, int PageSize, int TotalCount);

/// <summary>A valuation run of a tenant (docs/features/valuation-run.md R22).</summary>
public sealed record ValuationRunItem(
    Guid Id,
    DateOnly ThroughDate,
    string Trigger,
    int AccountsProcessed,
    int AccountsFailed,
    int DaysValued,
    int DaysIncomplete);

public sealed record ValuationRunPage(IReadOnlyList<ValuationRunItem> Items, int Page, int PageSize, int TotalCount);

/// <summary>An advisory fee run of a tenant (advisory-fee-accrual R28, advisory-fee-collection R30, advisory-fee-at-closure
/// R15).</summary>
public sealed record AdvisoryFeeRunItem(
    Guid Id,
    DateOnly ThroughDate,
    DateOnly BillingDate,
    string Trigger,
    AdvisoryFeeRunPerson? RanBy,
    Guid? AccountId,
    int AccountsProcessed,
    int AccountsFailed,
    int DaysAccrued,
    int DaysIncomplete,
    int ChargesCreated,
    int CollectionsPosted,
    IReadOnlyList<AdvisoryFeeRunTotal> Totals);

public sealed record AdvisoryFeeRunPerson(Guid Id, string Name);

public sealed record AdvisoryFeeRunTotal(string Currency, int DaysAccrued, decimal Amount, decimal ChargedAmount, decimal CollectedAmount);

public sealed record AdvisoryFeeRunPage(IReadOnlyList<AdvisoryFeeRunItem> Items, int Page, int PageSize, int TotalCount);

/// <summary>An advisory fee schedule row of a tenant; the Back Office reads its currency (BO-A3).</summary>
public sealed record AdvisoryFeeScheduleItem(Guid Id, string Currency, DateOnly EffectiveFrom);

public sealed record AdvisoryFeeSchedulePage(IReadOnlyList<AdvisoryFeeScheduleItem> Items, int Page, int PageSize, int TotalCount);

/// <summary>The item of <c>GET /tenants/{tenantId}/ledger-check</c> (ledger-check R25).</summary>
public sealed record LedgerCheckItem(
    Guid TenantId,
    Guid? AccountId,
    DateTimeOffset LedgerReadAt,
    LedgerCheckCounts Checked,
    bool Agrees,
    IReadOnlyList<LedgerCheckHolding> Holdings,
    IReadOnlyList<LedgerCheckAccount> Accounts);

public sealed record LedgerCheckCounts(int Holdings, int Accounts);

/// <summary>An Account as the ledger check and the ledger replay records name it.</summary>
public sealed record LedgerAccountRef(Guid Id, string Name, Guid CustomerId, string CustodyMode, string Currency);

public sealed record LedgerInstrumentRef(Guid Id, string Symbol, string Name, string QuoteCurrency);

/// <summary>A quantity and a cost; the cost of a walk is null after a fault.</summary>
public sealed record LedgerFigure(decimal Quantity, decimal? Cost);

public sealed record LedgerCheckHolding(
    LedgerAccountRef Account,
    LedgerInstrumentRef Instrument,
    string Status,
    LedgerFigure Legs,
    LedgerFigure? Projection,
    bool ProjectionAgrees,
    LedgerFigure Walk,
    decimal? CostDifference,
    int DifferingLegs,
    int LeftOutLegs,
    LedgerWalkFault? Fault,
    IReadOnlyList<LedgerWalkStep> Steps);

public sealed record LedgerWalkFault(string Kind, int Sequence, Guid TransactionId, DateTimeOffset BookedAt);

public sealed record LedgerWalkStep(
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

public sealed record LedgerCheckAccount(LedgerAccountRef Account, decimal Balance, LedgerCashStep FirstBelowZero);

public sealed record LedgerCashStep(Guid TransactionId, DateTimeOffset BookedAt, string Type, decimal Amount, decimal BalanceAfter);

/// <summary>The result of <c>POST /ledger-replays</c> (ledger-replay R33).</summary>
public sealed record RepairLedgerResult(
    Guid TenantId,
    Guid? AccountId,
    Guid? InstrumentId,
    int Checked,
    int Unchanged,
    IReadOnlyList<RebuiltHolding> Rebuilt,
    IReadOnlyList<NotRebuiltHolding> NotRebuilt);

/// <summary>A rebuilt holding; <paramref name="Id"/> is its ledger replay record.</summary>
public sealed record RebuiltHolding(
    Guid Id,
    LedgerAccountRef Account,
    LedgerInstrumentRef Instrument,
    decimal Quantity,
    string CostCurrency,
    decimal CostBefore,
    decimal CostAfter,
    int RestatedLegs);

/// <summary>A holding that was not rebuilt: <c>Fault</c> with its fault, or <c>Unbalanced</c>.</summary>
public sealed record NotRebuiltHolding(
    LedgerAccountRef Account,
    LedgerInstrumentRef Instrument,
    string Reason,
    LedgerWalkFault? Fault);

/// <summary>An item of <c>GET /ledger-replays</c> (ledger-replay R37).</summary>
public sealed record LedgerReplayItem(
    Guid Id,
    Guid TenantId,
    LedgerAccountRef Account,
    LedgerInstrumentRef Instrument,
    string Cause,
    Guid? CauseTransactionId,
    DateTimeOffset ReplayedAt,
    LedgerReplayPerson? RanBy,
    decimal Quantity,
    string CostCurrency,
    decimal CostBefore,
    decimal CostAfter,
    LedgerReplayFigure? ProjectionBefore,
    int RestatedLegs,
    IReadOnlyList<LedgerReplayLeg>? Legs = null);

public sealed record LedgerReplayPerson(Guid Id, string Name);

/// <summary>The <c>Holdings</c> row before a ledger replay.</summary>
public sealed record LedgerReplayFigure(decimal Quantity, decimal Cost);

/// <summary>One restated leg of a record (ledger-replay R38).</summary>
public sealed record LedgerReplayLeg(
    Guid TransactionId,
    DateTimeOffset BookedAt,
    string Type,
    decimal Quantity,
    decimal CostBefore,
    decimal CostAfter);

public sealed record LedgerReplayPage(IReadOnlyList<LedgerReplayItem> Items, int Page, int PageSize, int TotalCount);

public sealed class PlatformApiException(int status, string body) : Exception(body)
{
    public int Status { get; } = status;
}
