using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Common.Interfaces;

public interface IApplicationDbContext
{
    DbSet<User> Users { get; }

    DbSet<Tenant> Tenants { get; }

    DbSet<ManagedFund> ManagedFunds { get; }
    DbSet<ClientMoneyAccount> ClientMoneyAccounts { get; }

    DbSet<BankFeedCursor> BankFeedCursors { get; }

    DbSet<MarketDataFeed> MarketDataFeeds { get; }

    DbSet<BankStatementLine> BankStatementLines { get; }

    DbSet<BankReconciliation> BankReconciliations { get; }

    DbSet<BankReconciliationItem> BankReconciliationItems { get; }

    DbSet<NominatedBankAccount> NominatedBankAccounts { get; }

    DbSet<Withdrawal> Withdrawals { get; }

    DbSet<OutgoingPayment> OutgoingPayments { get; }

    DbSet<AccountClosure> AccountClosures { get; }

    DbSet<CustomerTaxProfile> CustomerTaxProfiles { get; }

    DbSet<FactFind> FactFinds { get; }

    DbSet<RiskQuestionnaireVersion> RiskQuestionnaireVersions { get; }

    DbSet<RiskProfileAssessment> RiskProfileAssessments { get; }

    DbSet<ProjectionAssumptionsVersion> ProjectionAssumptionsVersions { get; }

    DbSet<AdviceRecord> AdviceRecords { get; }

    DbSet<AdviceRecommendationGoal> AdviceRecommendationGoals { get; }

    DbSet<AdviceProjection> AdviceProjections { get; }

    DbSet<AssignmentAdviceLink> AssignmentAdviceLinks { get; }

    DbSet<DisclosureStatementVersion> DisclosureStatementVersions { get; }

    DbSet<AdviserStatementVersion> AdviserStatementVersions { get; }

    DbSet<DisclosureLine> DisclosureLines { get; }

    DbSet<DueDiligenceRecord> DueDiligenceRecords { get; }

    DbSet<IdentityDocument> IdentityDocuments { get; }

    DbSet<IdentityVerification> IdentityVerifications { get; }

    DbSet<IdentityVerificationDocument> IdentityVerificationDocuments { get; }

    DbSet<IdentityVerificationIdentityCheck> IdentityVerificationIdentityChecks { get; }

    DbSet<DocumentRead> DocumentReads { get; }

    DbSet<CustomerRestriction> CustomerRestrictions { get; }

    DbSet<BusinessRelationshipEnd> BusinessRelationshipEnds { get; }

    DbSet<RelianceArrangement> RelianceArrangements { get; }

    DbSet<DueDiligenceFileExport> DueDiligenceFileExports { get; }

    DbSet<TenantRiskRating> TenantRiskRatings { get; }

    DbSet<InterestRateSchedule> InterestRateSchedules { get; }

    DbSet<InterestRateBand> InterestRateBands { get; }

    DbSet<InterestAccrual> InterestAccruals { get; }

    DbSet<InterestRun> InterestRuns { get; }

    DbSet<ValuationRun> ValuationRuns { get; }

    DbSet<MyWealthV2.Domain.Valuations.StoredValuation> StoredValuations { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.FundValuation> FundValuations { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.UnitPricingSettings> UnitPricingSettings { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.UnitRegisterLine> UnitRegisterLines { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.UnitPrice> UnitPrices { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.DealingInstruction> DealingInstructions { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.DealingSettlement> DealingSettlements { get; }

    DbSet<FirmBankAccount> FirmBankAccounts { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.ManagementFeeRate> ManagementFeeRates { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.FundExpense> FundExpenses { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.FundChargeAccrual> FundChargeAccruals { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.FundChargePayment> FundChargePayments { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.PricingError> PricingErrors { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.PricingErrorDay> PricingErrorDays { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.PricingErrorDeal> PricingErrorDeals { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.PricingErrorCompensationLine> PricingErrorCompensationLines { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.FundTaxSettings> FundTaxSettings { get; }

    DbSet<InvestorRateNotice> InvestorRateNotices { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.FundAttribution> FundAttributions { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.FundAttributionLine> FundAttributionLines { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.FundTaxQuarter> FundTaxQuarters { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.FundTaxLine> FundTaxLines { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.FundTaxPayment> FundTaxPayments { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.FundTaxPaymentPart> FundTaxPaymentParts { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.InlandRevenueFile> InlandRevenueFiles { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.FundUpdateSettings> FundUpdateSettings { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.FundTargetInvestmentMix> FundTargetInvestmentMixes { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.FundUpdateRelease> FundUpdateReleases { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.FundLimitCheck> FundLimitChecks { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.FundLimitCheckLine> FundLimitCheckLines { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.FundLimitBreach> FundLimitBreaches { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.FundLimitBreachAssessment> FundLimitBreachAssessments { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.FundIncome> FundIncomes { get; }

    DbSet<MyWealthV2.Domain.ManagedFunds.FundIncomeLine> FundIncomeLines { get; }

    DbSet<LedgerReplay> LedgerReplays { get; }

    DbSet<LedgerReplayLeg> LedgerReplayLegs { get; }

    DbSet<AdvisoryFeeSchedule> AdvisoryFeeSchedules { get; }

    DbSet<AdvisoryFeeBand> AdvisoryFeeBands { get; }

    DbSet<AdvisoryFeeAccrual> AdvisoryFeeAccruals { get; }

    DbSet<AdvisoryFeeRun> AdvisoryFeeRuns { get; }

    DbSet<AdvisoryFeeCharge> AdvisoryFeeCharges { get; }

    DbSet<CloseDateChange> CloseDateChanges { get; }

    DbSet<CorporateAction> CorporateActions { get; }

    DbSet<CorporateActionEntitlement> CorporateActionEntitlements { get; }

    DbSet<CorporateActionAnnouncement> CorporateActionAnnouncements { get; }

    DbSet<Order> Orders { get; }

    DbSet<OrderFill> OrderFills { get; }

    DbSet<ExecutionReport> ExecutionReports { get; }

    DbSet<BrokerFeed> BrokerFeeds { get; }

    DbSet<ScreeningConnectionState> ScreeningConnectionStates { get; }

    DbSet<IdentityCheckConnectionState> IdentityCheckConnectionStates { get; }

    DbSet<DueDiligenceIdentityCheck> DueDiligenceIdentityChecks { get; }

    DbSet<DueDiligenceScreening> DueDiligenceScreenings { get; }

    DbSet<ScreeningHit> ScreeningHits { get; }

    DbSet<DueDiligenceReviewReason> DueDiligenceReviewReasons { get; }

    DbSet<NoUpdateDecision> NoUpdateDecisions { get; }

    DbSet<DueDiligenceReviewCheck> DueDiligenceReviewChecks { get; }

    DbSet<AdviceReviewReason> AdviceReviewReasons { get; }

    DbSet<AdviceReviewCheck> AdviceReviewChecks { get; }

    DbSet<NoNewAdviceDecision> AdviceReviewDecisions { get; }

    DbSet<MonitoringAlert> MonitoringAlerts { get; }

    DbSet<MonitoringCheckState> MonitoringCheckStates { get; }

    DbSet<SuspicionRecord> SuspicionRecords { get; }

    DbSet<SuspicionRecordAlert> SuspicionRecordAlerts { get; }

    DbSet<SafekeepingAccount> SafekeepingAccounts { get; }

    DbSet<CustodianFeedCursor> CustodianFeedCursors { get; }

    DbSet<CustodianPosition> CustodianPositions { get; }

    DbSet<CustodyMovement> CustodyMovements { get; }

    DbSet<InKindTransfer> InKindTransfers { get; }

    DbSet<AdjustmentRequest> AdjustmentRequests { get; }

    DbSet<CustodianReconciliation> CustodianReconciliations { get; }

    DbSet<TradeSettlement> TradeSettlements { get; }

    DbSet<Rebalance> Rebalances { get; }

    DbSet<MigrationBatch> MigrationBatches { get; }

    DbSet<Instrument> Instruments { get; }

    DbSet<InstrumentFifTreatment> InstrumentFifTreatments { get; }

    DbSet<InstrumentAssetCategory> InstrumentAssetCategories { get; }

    DbSet<Account> Accounts { get; }

    DbSet<Transaction> Transactions { get; }

    DbSet<TransactionCashLeg> TransactionCashLegs { get; }

    DbSet<TransactionSecurityLeg> TransactionSecurityLegs { get; }

    DbSet<Holding> Holdings { get; }

    DbSet<Portfolio> Portfolios { get; }

    DbSet<PortfolioLine> PortfolioLines { get; }

    DbSet<PortfolioSuitedProfile> PortfolioSuitedProfiles { get; }

    DbSet<AccountPortfolioAssignment> AccountPortfolioAssignments { get; }

    DbSet<TradeFeeSchedule> TradeFeeSchedules { get; }

    DbSet<TradeFeeBand> TradeFeeBands { get; }

    DbSet<TransactionFeeDetail> TransactionFeeDetails { get; }

    DbSet<TransactionTaxDetail> TransactionTaxDetails { get; }

    DbSet<TransactionInterestDetail> TransactionInterestDetails { get; }

    DbSet<TransactionCorporateActionDetail> TransactionCorporateActionDetails { get; }

    DbSet<TransactionDividendDetail> TransactionDividendDetails { get; }

    DbSet<TransactionUnitDealingDetail> TransactionUnitDealingDetails { get; }

    DbSet<TransactionExecutionDetail> TransactionExecutionDetails { get; }

    DbSet<IdempotencyRecord> IdempotencyRecords { get; }

    DbSet<Report> Reports { get; }

    DbSet<TenantReport> TenantReports { get; }

    DbSet<ReportExecution> ReportExecutions { get; }

    DbSet<ReportSchedule> ReportSchedules { get; }

    DbSet<ReportBatch> ReportBatches { get; }

    DbSet<ReportBatchItem> ReportBatchItems { get; }

    DbSet<CustomerAutomaticReport> CustomerAutomaticReports { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>Marks a tracked entity as changed, so the next save writes its row and moves its rowVersion.</summary>
    void MarkModified(object entity);

    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken);

    /// <summary>Runs <paramref name="action"/> in one transaction at <paramref name="isolationLevel"/>, for example
    /// SNAPSHOT for a consistent read that blocks no writer (bank-reconciliation R6).</summary>
    Task ExecuteInTransactionAsync(
        System.Data.IsolationLevel isolationLevel,
        Func<CancellationToken, Task> action,
        CancellationToken cancellationToken);

    Task LockAccountAsync(int accountId, CancellationToken cancellationToken);

    /// <summary>Portfolios R33: an update lock on the Portfolio row, held to the end of the database transaction, so that no
    /// account is assigned a portfolio while it is disabled. Taken before the lock of any Account.</summary>
    Task LockPortfolioAsync(int portfolioId, CancellationToken cancellationToken);

    /// <summary>Managed funds R7, R12, R14: an update lock on the managed fund's row, held to the end of the database
    /// transaction, so that no account of the fund is opened or reopened while the fund is closed. Taken before the lock of
    /// any Account.</summary>
    Task LockManagedFundAsync(int managedFundId, CancellationToken cancellationToken);

    /// <summary>Period-close R12, R15 and closed-day-valuations R16: an exclusive lock on the Tenant row, held to the end
    /// of the database transaction, so that two changes of the close date run one after the other, and an entry or a
    /// stored valuation that read the date under the shared lock is committed first and no later one passes.</summary>
    Task LockTenantAsync(int tenantId, CancellationToken cancellationToken);

    /// <summary>Period-close R15: the close date of the Tenant, read with a shared lock on its row that is held to the end
    /// of the database transaction, so that a change of the date waits for the write that read it.</summary>
    Task<DateOnly?> ReadClosedThroughAsync(int tenantId, CancellationToken cancellationToken);

    void ClearTrackedChanges();

    Task LoadCashLegsAsync(Transaction transaction, CancellationToken cancellationToken);

    Task LoadSecurityLegsAsync(Transaction transaction, CancellationToken cancellationToken);
}
