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
    ComplianceItem? Compliance = null,
    IReadOnlyList<RiskRatingItem>? RiskRatings = null,
    ScreeningSettingsItem? Screening = null,
    IdentityChecksItem? IdentityChecks = null,
    ReviewSettingsItem? Review = null,
    MonitoringSettingsItem? Monitoring = null,
    RecordKeepingItem? RecordKeeping = null,
    AdviceSettingsItem? Advice = null,
    AdviceReviewSettingsItem? AdviceReview = null,
    DisclosureSettingsItem? Disclosure = null);

/// <summary>Due-diligence-decision R23, due-diligence-enhanced R33, due-diligence-review R31: one risk rating of a
/// tenant, in the order of the list. Also the body of a rating on <c>PUT /tenants/{id}</c>.</summary>
public sealed record RiskRatingItem(string Name, string Band, bool RequiresEnhanced, int? ReviewMonths);

/// <summary>Due-diligence-screening R46: <c>screening</c> on the tenant item, with the country of the connection.</summary>
public sealed record ScreeningSettingsItem(
    string? Connection,
    bool ApprovalWaits,
    int? RepeatDays,
    string? Country = null,
    string? CountryName = null);

/// <summary>Due-diligence-identity-checks R35: <c>identityChecks</c> on the tenant item.</summary>
public sealed record IdentityChecksItem(string? Connection, string? Country = null, string? CountryName = null);

/// <summary>Due-diligence-review R30: <c>review</c> on the tenant item and on <c>PUT /tenants/{id}</c>.</summary>
public sealed record ReviewSettingsItem(IReadOnlyList<string> Changes, int? EnhancedReviewMonths);

/// <summary>Account-monitoring R30: one number per band.</summary>
public sealed record BandNumbersItem(int Low, int Medium, int High);

/// <summary>Account-monitoring R30, R33: <c>monitoring</c> on the tenant item and on <c>PUT /tenants/{id}</c>.</summary>
public sealed record MonitoringSettingsItem(
    IReadOnlyList<string> Rules,
    BandNumbersItem ExpectedDepositsPercent,
    BandNumbersItem InAndOutDays,
    int InAndOutPercent,
    BandNumbersItem NewPayeeDays);

/// <summary>Due-diligence-file-and-register R11: <c>recordKeeping</c> on the tenant item and on
/// <c>PUT /tenants/{id}</c>.</summary>
public sealed record RecordKeepingItem(int RetentionYears, int ReviewOverdueDays);

/// <summary>Due-diligence-screening R6: <c>screening</c> as <c>PUT /tenants/{id}</c> takes it, with exactly three
/// members.</summary>
public sealed record ScreeningSettingsInput(string? Connection, bool ApprovalWaits, int? RepeatDays);

/// <summary>Due-diligence-identity-checks R6: <c>identityChecks</c> as <c>PUT /tenants/{id}</c> takes it.</summary>
public sealed record IdentityChecksInput(string? Connection);

/// <summary>Back-office-due-diligence S2: the one group a Save writes. Exactly one member is set; the others are left
/// out of the body.</summary>
public sealed record TenantDueDiligenceUpdate(
    IReadOnlyList<RiskRatingItem>? RiskRatings = null,
    ReviewSettingsItem? Review = null,
    ScreeningSettingsInput? Screening = null,
    IdentityChecksInput? IdentityChecks = null,
    MonitoringSettingsItem? Monitoring = null,
    RecordKeepingItem? RecordKeeping = null);

/// <summary>Advice-assignments R12: <c>advice</c> on the tenant item and on <c>PUT /tenants/{id}</c>.</summary>
public sealed record AdviceSettingsItem(bool AssignmentNeedsAdvice, int AdviceMonths);

/// <summary>Advice-review R34: <c>adviceReview</c> on the tenant item and on <c>PUT /tenants/{id}</c>.</summary>
public sealed record AdviceReviewSettingsItem(int? ReviewMonths, int? RiskProfileMonths, IReadOnlyList<string> Kinds);

/// <summary>Risk-profiles R14: one version of the risk questionnaire of a tenant. <c>CreatedAt</c> is null for the
/// platform's example.</summary>
public sealed record RiskQuestionnaireItem(
    int Version,
    bool Starting,
    string Name,
    DateTimeOffset? CreatedAt,
    IReadOnlyList<RiskProfileItem> Profiles,
    IReadOnlyList<RiskQuestionItem> Questions,
    int LowestScore,
    int HighestScore);

/// <summary>Risk-profiles R9: a risk profile, in the order from the least risk to the most. Also its shape on the
/// PUT.</summary>
public sealed record RiskProfileItem(string Name, string? Description, int? ScoreFrom);

/// <summary>Risk-profiles R10: a question with its answers.</summary>
public sealed record RiskQuestionItem(int Number, string Kind, string Text, IReadOnlyList<RiskAnswerItem> Answers)
{
    /// <summary>The kind whose answers have a score.</summary>
    public const string Tolerance = "Tolerance";

    /// <summary>The kind whose answers may have a ceiling.</summary>
    public const string Capacity = "Capacity";
}

/// <summary>Risk-profiles R10: an answer, with the score of a Tolerance question or the ceiling of a Capacity one.</summary>
public sealed record RiskAnswerItem(int Number, string Text, int? Score, string? Ceiling);

/// <summary>Risk-profiles R12: the whole document of <c>PUT /tenants/{tenantId}/risk-questionnaire</c>, with the number
/// of the version it was written from.</summary>
public sealed record RiskQuestionnaireInput(
    string Name, IReadOnlyList<RiskProfileItem> Profiles, IReadOnlyList<RiskQuestionInput> Questions, int Replaces);

public sealed record RiskQuestionInput(string Kind, string Text, IReadOnlyList<RiskAnswerInput> Answers);

public sealed record RiskAnswerInput(string Text, int? Score, string? Ceiling);

/// <summary>Goal-projections R10: one version of the projection assumptions of a tenant. <c>CreatedAt</c> is null for the
/// starting values of the platform.</summary>
public sealed record ProjectionAssumptionsItem(
    int Version,
    bool Starting,
    DateTimeOffset? CreatedAt,
    string? Basis,
    decimal InflationPercent,
    decimal ContributionGrowthPercent,
    decimal SpendingReturnPercent,
    IReadOnlyList<ProfileReturnItem> Returns,
    IReadOnlyList<string> ProfilesWithoutReturn);

/// <summary>The assumed return of a risk profile, and whether the firm's current list has the profile.</summary>
public sealed record ProfileReturnItem(string Profile, decimal Percent, bool OnList);

/// <summary>Goal-projections R9: the whole document of a new version, as the PUT takes it.</summary>
public sealed record ProjectionAssumptionsInput(
    int Replaces,
    string? Basis,
    decimal? InflationPercent,
    decimal? ContributionGrowthPercent,
    decimal? SpendingReturnPercent,
    IReadOnlyList<ProfileReturnInput> Returns);

public sealed record ProfileReturnInput(string Profile, decimal? Percent);

/// <summary>Advice-disclosure R30: whether an advice record is given only after disclosure. Also its shape on the PUT.</summary>
public sealed record DisclosureSettingsItem(bool AdviceNeedsDisclosure);

/// <summary>Advice-disclosure R12, R35: a version of the disclosure statement of a tenant, version 0 while none was written. The
/// read of one version by its number carries no fee schedules and no list of versions.</summary>
public sealed record DisclosureStatementItem(
    int Version,
    DateTimeOffset? WrittenAt,
    string? ChangeNote,
    IReadOnlyList<DisclosureSectionItem> Sections,
    IReadOnlyList<DisclosureFeeScheduleItem>? AdvisoryFeeSchedules = null,
    IReadOnlyList<DisclosureVersionItem>? Versions = null);

/// <summary>Advice-disclosure R5, R6, R9: a section with its stage, its text or null, and the number of the version that last
/// changed it materially.</summary>
public sealed record DisclosureSectionItem(string Section, string Stage, string? Text, int? ChangedIn)
{
    /// <summary>The stage that the setting of a tenant asks for.</summary>
    public const string NatureAndScope = "NatureAndScope";

    /// <summary>The section that the advisory fee schedules are shown beside.</summary>
    public const string Fees = "Fees";
}

public sealed record DisclosureFeeScheduleItem(string Currency, DateOnly EffectiveFrom, IReadOnlyList<DisclosureFeeBandItem> Bands);

public sealed record DisclosureFeeBandItem(decimal From, decimal RatePercent);

public sealed record DisclosureVersionItem(
    int Version, DateTimeOffset WrittenAt, IReadOnlyList<string> MaterialChanges, string? ChangeNote);

/// <summary>Advice-disclosure R8: the whole document of a new version, as the PUT takes it.</summary>
public sealed record DisclosureStatementInput(
    int Replaces,
    IReadOnlyList<DisclosureSectionInput> Sections,
    IReadOnlyList<string> MaterialChanges,
    string? ChangeNote);

public sealed record DisclosureSectionInput(string Section, string Text);

/// <summary>Portfolio-purpose R26: a portfolio of a tenant, with the risk profiles the firm says it suits.</summary>
public sealed record PortfolioItem(Guid Id, string Name, IReadOnlyList<SuitedProfileItem>? SuitedProfiles = null);

public sealed record SuitedProfileItem(string Name, bool OnList);

public sealed record PortfolioPage(IReadOnlyList<PortfolioItem> Items, int Page, int PageSize, int TotalCount);

/// <summary>Due-diligence-screening R23, due-diligence-identity-checks R22: the state of the last send to a provider,
/// null until the first one was tried.</summary>
public sealed record ProviderChecksItem(DateTimeOffset? LastSucceededAt, DateTimeOffset? LastFailedAt, string? LastFailure);

/// <summary>Due-diligence-screening R7: a configured screening connection.</summary>
public sealed record ScreeningConnectionItem(string Name, string Adapter, string Country, string? CountryName, ProviderChecksItem? Checks);

public sealed record ScreeningConnectionPage(IReadOnlyList<ScreeningConnectionItem> Items, int Page, int PageSize, int TotalCount);

/// <summary>Due-diligence-identity-checks R7: a configured identity check connection.</summary>
public sealed record IdentityCheckConnectionItem(string Name, string Adapter, string Country, string? CountryName, ProviderChecksItem? Checks);

public sealed record IdentityCheckConnectionPage(IReadOnlyList<IdentityCheckConnectionItem> Items, int Page, int PageSize, int TotalCount);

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
    IReadOnlyList<FifTreatmentItem>? FifTreatments = null,
    IReadOnlyList<AssetCategoryItem>? AssetCategories = null,
    string? AssetCategoryNote = null,
    Guid? ManagedFundId = null,
    string? ManagedFundName = null);

/// <summary>One FIF treatment row of an instrument (instrument-tax-attributes §8.1).</summary>
public sealed record FifTreatmentItem(int TaxYear, string Treatment, string? Note);

/// <summary>One asset category row of an instrument (portfolio-purpose §8.1). On a write either may be missing or wrong as a
/// person left it, and the API answers for it.</summary>
public sealed record AssetCategoryItem(string? Category, decimal? Percent);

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

/// <summary>A bank account of the firm itself (docs/features/fund-charges.md R22). It has no bank connection and no feed.</summary>
public sealed record FirmBankAccountItem(
    Guid Id,
    string Currency,
    string BankName,
    string AccountName,
    string AccountNumber,
    bool IsActive,
    string RowVersion);

public sealed record FirmBankAccountPage(IReadOnlyList<FirmBankAccountItem> Items, int Page, int PageSize, int TotalCount);

/// <summary>A managed fund of a tenant (docs/features/managed-funds.md R8), as the list has it: with the fields the Back Office
/// shows. From <paramref name="MultiRatePieFrom"/> on, how far its tax, its fund updates and its limits have come (fund-income R28,
/// fund-tax R42, fund-update R42, fund-limits R34).</summary>
public sealed record ManagedFundItem(
    Guid Id,
    Guid TenantId,
    string Name,
    string BaseCurrency,
    DateOnly StartDate,
    string? SupervisorName,
    string? CustodianName,
    string Status,
    DateOnly? ValuedThrough,
    ManagedFundUnitItem? Unit,
    IReadOnlyList<ManagedFundAccountItem> Accounts,
    DateOnly? MultiRatePieFrom = null,
    DateOnly? MultiRatePieTo = null,
    DateOnly? IncomeThrough = null,
    DateOnly? AttributedThrough = null,
    int OpenFundTaxQuarters = 0,
    DateOnly? LatestFundUpdate = null,
    DateOnly? LimitsCheckedThrough = null,
    int OpenLimitBreaches = 0,
    int UnassessedLimitBreaches = 0)
{
    /// <summary>The status of a fund that takes no new account (managed-funds R7).</summary>
    public const string Closed = "Closed";
}

/// <summary>The unit of a managed fund (fund-units R41, fund-dealing R45, fund-pricing-errors R44). <c>HeldDate</c> is the day whose
/// price is held.</summary>
public sealed record ManagedFundUnitItem(
    string Symbol, DateOnly? PricedThrough, DateOnly? HeldDate, DateOnly? DealtThrough, int OpenPricingErrors = 0);

/// <summary>The tax settings of a managed fund (fund-income R28): the members the Back Office shows. The answer also has the IRD
/// number of the fund, which no page of this host shows (back-office-fund-tax BO-T9).</summary>
public sealed record FundTaxSettingsItem(string State, bool Ended, FundIncomeWaitItem? WaitingFor);

/// <summary>The day whose income is not worked out, and the Instruments it waits for (fund-income R21).</summary>
public sealed record FundIncomeWaitItem(DateOnly Date, IReadOnlyList<FundIncomeInstrumentItem> Instruments);

public sealed record FundIncomeInstrumentItem(Guid InstrumentId, string Symbol, string Name);

/// <summary>An account of a managed fund (managed-funds R8).</summary>
public sealed record ManagedFundAccountItem(Guid Id, string Currency, string Name, string Status);

public sealed record ManagedFundPage(IReadOnlyList<ManagedFundItem> Items, int Page, int PageSize, int TotalCount);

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

/// <summary>A valuation run of a tenant (docs/features/valuation-run.md R22). From <paramref name="AccountsWaiting"/> on, the
/// counts that are about its managed funds (fund-valuation R22, fund-units R37, fund-dealing R22, fund-charges R24,
/// fund-pricing-errors R31, fund-income R26, fund-tax R26, fund-limits R13).</summary>
public sealed record ValuationRunItem(
    Guid Id,
    DateOnly ThroughDate,
    string Trigger,
    int AccountsProcessed,
    int AccountsFailed,
    int DaysValued,
    int DaysIncomplete,
    int AccountsWaiting = 0,
    int FundsProcessed = 0,
    int FundsFailed = 0,
    int FundsWaiting = 0,
    int FundDaysValued = 0,
    int FundDaysIncomplete = 0,
    int UnitPricesPublished = 0,
    int UnitPricesHeld = 0,
    int InstructionsDealt = 0,
    int InstructionsRejected = 0,
    int FundChargePayments = 0,
    int PricingErrorsApplied = 0,
    int FundIncomeDays = 0,
    int FundIncomeDaysIncomplete = 0,
    int FundsIncomeWaiting = 0,
    int FundAttributionDays = 0,
    int FundTaxQuartersWorkedOut = 0,
    int FundTaxQuartersHeld = 0,
    int FundTaxLinesApplied = 0,
    int FundLimitChecks = 0,
    int FundLimitBreachesOpened = 0,
    int FundLimitBreachesEnded = 0);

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
    IReadOnlyList<LedgerCheckAccount> Accounts,
    IReadOnlyList<LedgerCheckUnitRegister>? UnitRegisters = null);

/// <summary>What was walked, and the unit registers of how many managed funds were compared (fund-units R19).</summary>
public sealed record LedgerCheckCounts(int Holdings, int Accounts, int UnitRegisters = 0);

/// <summary>An Account whose units on the register of a fund are not the units it holds (fund-units R19).
/// <c>Difference</c> is the units held less the units on the register.</summary>
public sealed record LedgerCheckUnitRegister(
    LedgerManagedFundRef ManagedFund,
    LedgerUnitRef Instrument,
    LedgerAccountRef Account,
    decimal RegisterUnits,
    decimal HoldingQuantity,
    decimal Difference);

public sealed record LedgerManagedFundRef(Guid Id, string Name);

public sealed record LedgerUnitRef(Guid Id, string Symbol);

/// <summary>An Account as the ledger check and the ledger replay records name it, with its owner: the Customer, or on an
/// account of a managed fund the fund (managed-funds R15).</summary>
public sealed record LedgerAccountRef(
    Guid Id,
    string Name,
    Guid? CustomerId,
    string CustodyMode,
    string Currency,
    Guid? ManagedFundId = null,
    string? ManagedFundName = null);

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
