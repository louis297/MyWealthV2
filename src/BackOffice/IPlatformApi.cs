namespace MyWealthV2.BackOffice;

public interface IPlatformApi
{
    Task<TenantPage> ListTenantsAsync(int page, int pageSize, bool? isEnabled, string? search, CancellationToken cancellationToken = default);

    Task<TenantItem> GetTenantAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Orders BO26: <paramref name="brokerConnection"/> is a configured connection, or null for none.</summary>
    Task<Guid> CreateTenantAsync(string name, string code, string reportingCurrency, IReadOnlyList<string> allowedCustodyModes, string? brokerConnection = null, FirmDetailsItem? firmDetails = null, CancellationToken cancellationToken = default);

    /// <summary>Orders BO26: a null <paramref name="brokerConnection"/> leaves the tenant's connection as it is. BO39: a null
    /// <paramref name="compliance"/> sends no <c>compliance</c>.</summary>
    Task UpdateTenantAsync(Guid id, string name, string reportingCurrency, IReadOnlyList<string> allowedCustodyModes, string rowVersion, string? brokerConnection = null, FirmDetailsItem? firmDetails = null, ComplianceItem? compliance = null, CancellationToken cancellationToken = default);

    /// <summary>Back-office-due-diligence S2: <c>PUT /tenants/{id}</c> with the name as read, the rowVersion and the one
    /// group of <paramref name="update"/>, and nothing else of the tenant.</summary>
    Task UpdateTenantDueDiligenceAsync(Guid id, string name, string rowVersion, TenantDueDiligenceUpdate update, CancellationToken cancellationToken = default);

    /// <summary>Back-office-advice BO-A2: <c>PUT /tenants/{id}</c> with the name as read, the rowVersion and
    /// <c>advice</c>, and nothing else of the tenant.</summary>
    Task UpdateTenantAdviceAsync(Guid id, string name, string rowVersion, AdviceSettingsItem advice, CancellationToken cancellationToken = default);

    /// <summary>Back-office-advice BO-A21: <c>PUT /tenants/{id}</c> with the name as read, the rowVersion and
    /// <c>adviceReview</c>, and nothing else of the tenant.</summary>
    Task UpdateTenantAdviceReviewAsync(Guid id, string name, string rowVersion, AdviceReviewSettingsItem adviceReview, CancellationToken cancellationToken = default);

    /// <summary>Back-office-disclosure BO-DS6: <c>PUT /tenants/{id}</c> with the name as read, the rowVersion and
    /// <c>disclosure</c>, and nothing else of the tenant.</summary>
    Task UpdateTenantDisclosureAsync(Guid id, string name, string rowVersion, DisclosureSettingsItem disclosure, CancellationToken cancellationToken = default);

    /// <summary>Risk-profiles R14: the current version.</summary>
    Task<RiskQuestionnaireItem> GetRiskQuestionnaireAsync(Guid tenantId, CancellationToken cancellationToken = default);

    Task<RiskQuestionnaireItem> GetRiskQuestionnaireVersionAsync(Guid tenantId, int number, CancellationToken cancellationToken = default);

    /// <summary>Risk-profiles R12: writes the document as the next version. A 409 when <c>Replaces</c> is not the current
    /// one.</summary>
    Task WriteRiskQuestionnaireAsync(Guid tenantId, RiskQuestionnaireInput questionnaire, CancellationToken cancellationToken = default);

    /// <summary>Goal-projections R10: the current version of the projection assumptions.</summary>
    Task<ProjectionAssumptionsItem> GetProjectionAssumptionsAsync(Guid tenantId, CancellationToken cancellationToken = default);

    Task<ProjectionAssumptionsItem> GetProjectionAssumptionsVersionAsync(Guid tenantId, int number, CancellationToken cancellationToken = default);

    /// <summary>Goal-projections R9: writes the document as the next version. A 409 when <c>Replaces</c> is not the current
    /// one.</summary>
    Task WriteProjectionAssumptionsAsync(Guid tenantId, ProjectionAssumptionsInput assumptions, CancellationToken cancellationToken = default);

    /// <summary>Advice-disclosure R35: the current version of the disclosure statement, with the fee schedules of the day and the
    /// list of versions.</summary>
    Task<DisclosureStatementItem> GetDisclosureStatementAsync(Guid tenantId, CancellationToken cancellationToken = default);

    Task<DisclosureStatementItem> GetDisclosureStatementVersionAsync(Guid tenantId, int number, CancellationToken cancellationToken = default);

    /// <summary>Advice-disclosure R8: writes the document as the next version. A 409 when <c>Replaces</c> is not the current
    /// one.</summary>
    Task WriteDisclosureStatementAsync(Guid tenantId, DisclosureStatementInput statement, CancellationToken cancellationToken = default);

    /// <summary>Portfolios R17: every portfolio of the tenant, page after page.</summary>
    Task<IReadOnlyList<PortfolioItem>> ListPortfoliosAsync(Guid tenantId, CancellationToken cancellationToken = default);

    /// <summary>Due-diligence-screening R7: the configured screening connections, every entry on page 1.</summary>
    Task<IReadOnlyList<ScreeningConnectionItem>> ListScreeningConnectionsAsync(CancellationToken cancellationToken = default);

    /// <summary>Due-diligence-identity-checks R7: the configured identity check connections, every entry on page 1.</summary>
    Task<IReadOnlyList<IdentityCheckConnectionItem>> ListIdentityCheckConnectionsAsync(CancellationToken cancellationToken = default);

    Task DisableTenantAsync(Guid id, string rowVersion, CancellationToken cancellationToken = default);

    Task EnableTenantAsync(Guid id, string rowVersion, CancellationToken cancellationToken = default);

    Task<TenantAdminPage> ListTenantAdminsAsync(int page, int pageSize, Guid? tenantId, bool? enabledOnly, string? search, CancellationToken cancellationToken = default);

    Task<TenantAdminItem> GetTenantAdminAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Guid> CreateTenantAdminAsync(Guid tenantId, string name, string email, string password, CancellationToken cancellationToken = default);

    Task UpdateTenantAdminAsync(Guid id, string name, string rowVersion, CancellationToken cancellationToken = default);

    Task DisableTenantAdminAsync(Guid id, string rowVersion, CancellationToken cancellationToken = default);

    Task EnableTenantAdminAsync(Guid id, string rowVersion, CancellationToken cancellationToken = default);

    /// <summary>BO37: the people of the role ComplianceOfficer, as the TenantAdmins.</summary>
    Task<ComplianceOfficerPage> ListComplianceOfficersAsync(int page, int pageSize, Guid? tenantId, bool? enabledOnly, string? search, CancellationToken cancellationToken = default);

    Task<ComplianceOfficerItem> GetComplianceOfficerAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Guid> CreateComplianceOfficerAsync(Guid tenantId, string name, string email, string password, CancellationToken cancellationToken = default);

    Task UpdateComplianceOfficerAsync(Guid id, string name, string rowVersion, CancellationToken cancellationToken = default);

    Task DisableComplianceOfficerAsync(Guid id, string rowVersion, CancellationToken cancellationToken = default);

    Task EnableComplianceOfficerAsync(Guid id, string rowVersion, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ReportGrantItem>> ListReportGrantsAsync(Guid tenantId, CancellationToken cancellationToken = default);

    Task GrantReportAsync(Guid tenantId, Guid reportId, CancellationToken cancellationToken = default);

    Task RevokeReportAsync(Guid tenantId, Guid reportId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PlatformReportItem>> ListReportCatalogAsync(CancellationToken cancellationToken = default);

    Task UpdateReportCatalogAsync(
        Guid reportId,
        bool? isActive,
        IReadOnlyList<string>? allowedTriggers,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ClientMoneyAccountItem>> ListClientMoneyAccountsAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default);

    Task<ClientMoneyAccountItem> GetClientMoneyAccountAsync(
        Guid tenantId,
        Guid id,
        CancellationToken cancellationToken = default);

    Task<Guid> CreateClientMoneyAccountAsync(
        Guid tenantId,
        string currency,
        string bankName,
        string accountName,
        string accountNumber,
        string bankConnection,
        CancellationToken cancellationToken = default);

    /// <summary>In-kind transfers BO30: the tenant's safekeeping accounts with their feed.</summary>
    Task<IReadOnlyList<SafekeepingAccountItem>> ListSafekeepingAccountsAsync(Guid tenantId, CancellationToken cancellationToken = default);

    /// <summary>The bank accounts of the firm itself, that its managed funds pay their charges into (back-office-managed-funds
    /// BO-F6).</summary>
    Task<IReadOnlyList<FirmBankAccountItem>> ListFirmBankAccountsAsync(Guid tenantId, CancellationToken cancellationToken = default);

    Task<Guid> CreateFirmBankAccountAsync(
        Guid tenantId,
        string currency,
        string bankName,
        string accountName,
        string accountNumber,
        CancellationToken cancellationToken = default);

    Task DisableFirmBankAccountAsync(Guid tenantId, Guid id, string rowVersion, CancellationToken cancellationToken = default);

    Task EnableFirmBankAccountAsync(Guid tenantId, Guid id, string rowVersion, CancellationToken cancellationToken = default);

    /// <summary>The managed funds of the tenant, in the order of the read (back-office-managed-funds BO-F1).</summary>
    Task<IReadOnlyList<ManagedFundItem>> ListManagedFundsAsync(Guid tenantId, CancellationToken cancellationToken = default);

    /// <summary>One managed fund, of whichever tenant (back-office-managed-funds BO-F2).</summary>
    Task<ManagedFundItem> GetManagedFundAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>The tax settings of a managed fund, of whichever tenant; a 404 for a fund with none (back-office-fund-tax BO-T5).</summary>
    Task<FundTaxSettingsItem> GetFundTaxSettingsAsync(Guid fundId, CancellationToken cancellationToken = default);

    /// <summary>The bank accounts of a managed fund, with the feed of each (back-office-managed-funds BO-F3).</summary>
    Task<IReadOnlyList<ClientMoneyAccountItem>> ListFundBankAccountsAsync(
        Guid tenantId,
        Guid fundId,
        CancellationToken cancellationToken = default);

    Task<Guid> CreateFundBankAccountAsync(
        Guid tenantId,
        Guid fundId,
        string currency,
        string bankName,
        string accountName,
        string accountNumber,
        string bankConnection,
        CancellationToken cancellationToken = default);

    Task DisableFundBankAccountAsync(Guid tenantId, Guid fundId, Guid id, string rowVersion, CancellationToken cancellationToken = default);

    Task EnableFundBankAccountAsync(Guid tenantId, Guid fundId, Guid id, string rowVersion, CancellationToken cancellationToken = default);

    /// <summary>The safekeeping accounts of a managed fund, with the feed of each (back-office-managed-funds BO-F5).</summary>
    Task<IReadOnlyList<SafekeepingAccountItem>> ListFundSafekeepingAccountsAsync(
        Guid tenantId,
        Guid fundId,
        CancellationToken cancellationToken = default);

    Task<Guid> CreateFundSafekeepingAccountAsync(
        Guid tenantId,
        Guid fundId,
        string currency,
        string custodianName,
        string accountName,
        string accountNumber,
        string custodianConnection,
        CancellationToken cancellationToken = default);

    Task DisableFundSafekeepingAccountAsync(
        Guid tenantId, Guid fundId, Guid id, string rowVersion, CancellationToken cancellationToken = default);

    Task EnableFundSafekeepingAccountAsync(
        Guid tenantId, Guid fundId, Guid id, string rowVersion, CancellationToken cancellationToken = default);

    Task<Guid> CreateSafekeepingAccountAsync(
        Guid tenantId,
        string currency,
        string custodianName,
        string accountName,
        string accountNumber,
        string custodianConnection,
        CancellationToken cancellationToken = default);

    Task DisableSafekeepingAccountAsync(Guid tenantId, Guid id, string rowVersion, CancellationToken cancellationToken = default);

    Task EnableSafekeepingAccountAsync(Guid tenantId, Guid id, string rowVersion, CancellationToken cancellationToken = default);

    /// <summary>In-kind transfers BO31: the configured custodian connections.</summary>
    Task<IReadOnlyList<CustodianConnectionItem>> ListCustodianConnectionsAsync(CancellationToken cancellationToken = default);

    /// <summary>The configured bank connections (deposit-matching R3).</summary>
    Task<IReadOnlyList<BankConnectionItem>> ListBankConnectionsAsync(CancellationToken cancellationToken = default);

    /// <summary>The configured market data connections with their price feed state (simulated-instruments R5).</summary>
    Task<IReadOnlyList<MarketDataConnectionItem>> ListMarketDataConnectionsAsync(CancellationToken cancellationToken = default);

    /// <summary>Orders BO27: the configured broker connections with the state of their report feed.</summary>
    Task<IReadOnlyList<BrokerConnectionItem>> ListBrokerConnectionsAsync(CancellationToken cancellationToken = default);

    /// <summary>Orders BO28: the newest twenty execution reports, optionally of one status.</summary>
    Task<IReadOnlyList<ExecutionReportItem>> ListExecutionReportsAsync(string? status, CancellationToken cancellationToken = default);

    /// <summary>Corporate actions BO25: the newest twenty announcements, optionally of one status.</summary>
    Task<IReadOnlyList<CorporateActionAnnouncementItem>> ListCorporateActionAnnouncementsAsync(
        string? status,
        CancellationToken cancellationToken = default);

    Task DisableClientMoneyAccountAsync(Guid tenantId, Guid id, string rowVersion, CancellationToken cancellationToken = default);

    Task EnableClientMoneyAccountAsync(Guid tenantId, Guid id, string rowVersion, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CurrencyItem>> ListCurrenciesAsync(CancellationToken cancellationToken = default);

    /// <summary>The tenant's newest ten interest runs (interest-run BO20).</summary>
    Task<IReadOnlyList<InterestRunItem>> ListInterestRunsAsync(Guid tenantId, CancellationToken cancellationToken = default);

    /// <summary>Runs interest for the tenant and an as-of date at once (interest-run R32, BO21).</summary>
    Task<Guid> StartInterestRunAsync(Guid tenantId, DateOnly asOfDate, CancellationToken cancellationToken = default);

    /// <summary>The tenant's newest ten valuation runs (valuation-run BO34).</summary>
    Task<IReadOnlyList<ValuationRunItem>> ListValuationRunsAsync(Guid tenantId, CancellationToken cancellationToken = default);

    /// <summary>Runs the valuations of the tenant through a date at once (valuation-run R15, BO35).</summary>
    Task<Guid> StartValuationRunAsync(Guid tenantId, DateOnly throughDate, CancellationToken cancellationToken = default);

    /// <summary>The tenant's newest ten advisory fee runs: the daily and manual runs, or every trigger with
    /// <paramref name="includeClosures"/> (back-office-advisory-fees BO-A1, BO-A2).</summary>
    Task<IReadOnlyList<AdvisoryFeeRunItem>> ListAdvisoryFeeRunsAsync(
        Guid tenantId,
        bool includeClosures,
        CancellationToken cancellationToken = default);

    /// <summary>Runs the advisory fee of the tenant through a date at once (advisory-fee-accrual R23, BO-A4).</summary>
    Task<Guid> StartAdvisoryFeeRunAsync(Guid tenantId, DateOnly throughDate, CancellationToken cancellationToken = default);

    /// <summary>The tenant's advisory fee schedules, for the currencies they are in (BO-A3).</summary>
    Task<IReadOnlyList<AdvisoryFeeScheduleItem>> ListAdvisoryFeeSchedulesAsync(Guid tenantId, CancellationToken cancellationToken = default);

    Task<InstrumentPage> ListInstrumentsAsync(
        int page,
        int pageSize,
        Guid tenantId,
        bool? enabledOnly,
        string? search,
        CancellationToken cancellationToken = default);

    Task<Guid> CreateInstrumentAsync(
        Guid tenantId,
        string symbol,
        string name,
        string quoteCurrency,
        CancellationToken cancellationToken = default);

    Task<InstrumentItem> GetInstrumentAsync(Guid id, CancellationToken cancellationToken = default);

    Task UpdateInstrumentAsync(
        Guid id,
        string symbol,
        string name,
        string rowVersion,
        CancellationToken cancellationToken = default);

    Task DisableInstrumentAsync(Guid id, string rowVersion, CancellationToken cancellationToken = default);

    Task EnableInstrumentAsync(Guid id, string rowVersion, CancellationToken cancellationToken = default);

    /// <summary>Instrument-tax-attributes R6, BO-I9: every country, sorted by name.</summary>
    Task<IReadOnlyList<CountryItem>> ListCountriesAsync(CancellationToken cancellationToken = default);

    /// <summary>Instrument-tax-attributes R16, BO-I11: replaces the issuer country and every FIF treatment row.</summary>
    Task SetInstrumentTaxAttributesAsync(
        Guid id,
        string? issuerCountry,
        IReadOnlyList<FifTreatmentItem> fifTreatments,
        string rowVersion,
        CancellationToken cancellationToken = default);

    /// <summary>Portfolio-purpose R8, BO-I15: replaces every asset category row and the note.</summary>
    Task SetInstrumentAssetCategoriesAsync(
        Guid id,
        IReadOnlyList<AssetCategoryItem> assetCategories,
        string? assetCategoryNote,
        string rowVersion,
        CancellationToken cancellationToken = default);

    /// <summary>Back-office-ledger BO-L3, BO-L8: the ledger check of the tenant, or of one Account.</summary>
    Task<LedgerCheckItem> GetLedgerCheckAsync(Guid tenantId, Guid? accountId, CancellationToken cancellationToken = default);

    /// <summary>Back-office-ledger BO-L12: a ledger repair of the tenant, an Account or one holding.</summary>
    Task<RepairLedgerResult> RepairLedgerAsync(Guid tenantId, Guid? accountId, Guid? instrumentId, CancellationToken cancellationToken = default);

    /// <summary>Back-office-ledger BO-L15, BO-L16: the ledger replay records of the tenant, newest first.</summary>
    Task<LedgerReplayPage> ListLedgerReplaysAsync(
        Guid tenantId,
        int page,
        int pageSize,
        Guid? accountId,
        Guid? instrumentId,
        CancellationToken cancellationToken = default);

    /// <summary>Back-office-ledger BO-L17: one record with its restated legs.</summary>
    Task<LedgerReplayItem> GetLedgerReplayAsync(Guid id, CancellationToken cancellationToken = default);
}
