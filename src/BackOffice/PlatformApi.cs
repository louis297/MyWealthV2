using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace MyWealthV2.BackOffice;

public sealed class PlatformApi(HttpClient api, IAccessTokens access, BackOfficeTokenRefresh tokenRefresh) : IPlatformApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<string> ListTenantsAsync(CancellationToken cancellationToken = default)
    {
        var (_, body) = await SendAsync(HttpMethod.Get, "/tenants?page=1&pageSize=20", json: null, cancellationToken);
        return body;
    }

    public async Task<TenantPage> ListTenantsAsync(
        int page,
        int pageSize,
        bool? isEnabled,
        string? search,
        CancellationToken cancellationToken = default)
    {
        var path = Query("/tenants", new Dictionary<string, string?>
        {
            ["page"] = page.ToString(),
            ["pageSize"] = pageSize.ToString(),
            ["isEnabled"] = Flag(isEnabled),
            ["search"] = search
        });
        return await ReadAsync<TenantPage>(HttpMethod.Get, path, json: null, cancellationToken);
    }

    public Task<TenantItem> GetTenantAsync(Guid id, CancellationToken cancellationToken = default) =>
        ReadAsync<TenantItem>(HttpMethod.Get, $"/tenants/{id}", json: null, cancellationToken);

    public async Task<Guid> CreateTenantAsync(
        string name,
        string code,
        string reportingCurrency,
        IReadOnlyList<string> allowedCustodyModes,
        string? brokerConnection = null,
        FirmDetailsItem? firmDetails = null,
        CancellationToken cancellationToken = default)
    {
        var created = await ReadAsync<Created>(
            HttpMethod.Post,
            "/tenants",
            JsonSerializer.Serialize(new { name, code, reportingCurrency, allowedCustodyModes, brokerConnection, firmDetails }, Json),
            cancellationToken);
        return created.Id;
    }

    public Task UpdateTenantAsync(
        Guid id,
        string name,
        string reportingCurrency,
        IReadOnlyList<string> allowedCustodyModes,
        string rowVersion,
        string? brokerConnection = null,
        FirmDetailsItem? firmDetails = null,
        ComplianceItem? compliance = null,
        CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(
            HttpMethod.Put,
            $"/tenants/{id}",
            JsonSerializer.Serialize(new { name, reportingCurrency, allowedCustodyModes, brokerConnection, firmDetails, compliance, rowVersion }, Json),
            cancellationToken);

    public Task UpdateTenantDueDiligenceAsync(
        Guid id,
        string name,
        string rowVersion,
        TenantDueDiligenceUpdate update,
        CancellationToken cancellationToken = default)
    {
        // S2: only the name, the rowVersion and the one group; every other member of the tenant is left out. The group
        // itself is written whole, its nulls included (S6).
        var body = new Dictionary<string, object?> { ["name"] = name, ["rowVersion"] = rowVersion };
        AddWhenSet(body, "riskRatings", update.RiskRatings);
        AddWhenSet(body, "review", update.Review);
        AddWhenSet(body, "screening", update.Screening);
        AddWhenSet(body, "identityChecks", update.IdentityChecks);
        AddWhenSet(body, "monitoring", update.Monitoring);
        AddWhenSet(body, "recordKeeping", update.RecordKeeping);
        return SendExpectingSuccessAsync(HttpMethod.Put, $"/tenants/{id}", JsonSerializer.Serialize(body, Json), cancellationToken);
    }

    public Task UpdateTenantAdviceAsync(
        Guid id, string name, string rowVersion, AdviceSettingsItem advice, CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(
            HttpMethod.Put, $"/tenants/{id}", JsonSerializer.Serialize(new { name, rowVersion, advice }, Json), cancellationToken);

    public Task UpdateTenantAdviceReviewAsync(
        Guid id, string name, string rowVersion, AdviceReviewSettingsItem adviceReview, CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(
            HttpMethod.Put, $"/tenants/{id}", JsonSerializer.Serialize(new { name, rowVersion, adviceReview }, Json), cancellationToken);

    public Task UpdateTenantDisclosureAsync(
        Guid id, string name, string rowVersion, DisclosureSettingsItem disclosure, CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(
            HttpMethod.Put, $"/tenants/{id}", JsonSerializer.Serialize(new { name, rowVersion, disclosure }, Json), cancellationToken);

    public Task<RiskQuestionnaireItem> GetRiskQuestionnaireAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
        ReadAsync<RiskQuestionnaireItem>(HttpMethod.Get, $"/tenants/{tenantId}/risk-questionnaire", json: null, cancellationToken);

    public Task<RiskQuestionnaireItem> GetRiskQuestionnaireVersionAsync(
        Guid tenantId, int number, CancellationToken cancellationToken = default) =>
        ReadAsync<RiskQuestionnaireItem>(
            HttpMethod.Get, $"/tenants/{tenantId}/risk-questionnaire/versions/{number}", json: null, cancellationToken);

    public Task WriteRiskQuestionnaireAsync(
        Guid tenantId, RiskQuestionnaireInput questionnaire, CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(
            HttpMethod.Put, $"/tenants/{tenantId}/risk-questionnaire", JsonSerializer.Serialize(questionnaire, Json), cancellationToken);

    public Task<ProjectionAssumptionsItem> GetProjectionAssumptionsAsync(
        Guid tenantId, CancellationToken cancellationToken = default) =>
        ReadAsync<ProjectionAssumptionsItem>(HttpMethod.Get, $"/tenants/{tenantId}/projection-assumptions", json: null, cancellationToken);

    public Task<ProjectionAssumptionsItem> GetProjectionAssumptionsVersionAsync(
        Guid tenantId, int number, CancellationToken cancellationToken = default) =>
        ReadAsync<ProjectionAssumptionsItem>(
            HttpMethod.Get, $"/tenants/{tenantId}/projection-assumptions/versions/{number}", json: null, cancellationToken);

    public Task WriteProjectionAssumptionsAsync(
        Guid tenantId, ProjectionAssumptionsInput assumptions, CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(
            HttpMethod.Put, $"/tenants/{tenantId}/projection-assumptions", JsonSerializer.Serialize(assumptions, Json), cancellationToken);

    public Task<DisclosureStatementItem> GetDisclosureStatementAsync(
        Guid tenantId, CancellationToken cancellationToken = default) =>
        ReadAsync<DisclosureStatementItem>(HttpMethod.Get, $"/tenants/{tenantId}/disclosure-statement", json: null, cancellationToken);

    public Task<DisclosureStatementItem> GetDisclosureStatementVersionAsync(
        Guid tenantId, int number, CancellationToken cancellationToken = default) =>
        ReadAsync<DisclosureStatementItem>(
            HttpMethod.Get, $"/tenants/{tenantId}/disclosure-statement/versions/{number}", json: null, cancellationToken);

    public Task WriteDisclosureStatementAsync(
        Guid tenantId, DisclosureStatementInput statement, CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(
            HttpMethod.Put, $"/tenants/{tenantId}/disclosure-statement", JsonSerializer.Serialize(statement, Json), cancellationToken);

    public async Task<IReadOnlyList<PortfolioItem>> ListPortfoliosAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        var portfolios = new List<PortfolioItem>();
        PortfolioPage page;
        var number = 0;
        do
        {
            page = await ReadAsync<PortfolioPage>(
                HttpMethod.Get, $"/portfolios?tenantId={tenantId}&page={++number}&pageSize=100", json: null, cancellationToken);
            portfolios.AddRange(page.Items);
        }
        while (page.Items.Count > 0 && portfolios.Count < page.TotalCount);

        return portfolios;
    }

    public async Task<IReadOnlyList<ScreeningConnectionItem>> ListScreeningConnectionsAsync(CancellationToken cancellationToken = default)
    {
        var page = await ReadAsync<ScreeningConnectionPage>(HttpMethod.Get, "/screening-connections", json: null, cancellationToken);
        return page.Items;
    }

    public async Task<IReadOnlyList<IdentityCheckConnectionItem>> ListIdentityCheckConnectionsAsync(CancellationToken cancellationToken = default)
    {
        var page = await ReadAsync<IdentityCheckConnectionPage>(HttpMethod.Get, "/identity-check-connections", json: null, cancellationToken);
        return page.Items;
    }

    private static void AddWhenSet(Dictionary<string, object?> body, string member, object? value)
    {
        if (value is not null)
        {
            body[member] = value;
        }
    }

    public Task DisableTenantAsync(Guid id, string rowVersion, CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(HttpMethod.Post, $"/tenants/{id}/disable", RowVersion(rowVersion), cancellationToken);

    public Task EnableTenantAsync(Guid id, string rowVersion, CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(HttpMethod.Post, $"/tenants/{id}/enable", RowVersion(rowVersion), cancellationToken);

    public async Task<TenantAdminPage> ListTenantAdminsAsync(
        int page,
        int pageSize,
        Guid? tenantId,
        bool? enabledOnly,
        string? search,
        CancellationToken cancellationToken = default)
    {
        var path = Query("/users/tenant-admins", new Dictionary<string, string?>
        {
            ["page"] = page.ToString(),
            ["pageSize"] = pageSize.ToString(),
            ["tenantId"] = tenantId?.ToString(),
            ["enabledOnly"] = Flag(enabledOnly),
            ["search"] = search
        });
        return await ReadAsync<TenantAdminPage>(HttpMethod.Get, path, json: null, cancellationToken);
    }

    public Task<TenantAdminItem> GetTenantAdminAsync(Guid id, CancellationToken cancellationToken = default) =>
        ReadAsync<TenantAdminItem>(HttpMethod.Get, $"/users/tenant-admins/{id}", json: null, cancellationToken);

    public async Task<Guid> CreateTenantAdminAsync(
        Guid tenantId,
        string name,
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        var created = await ReadAsync<Created>(
            HttpMethod.Post,
            "/users/tenant-admins",
            JsonSerializer.Serialize(new { tenantId, name, email, password }, Json),
            cancellationToken);
        return created.Id;
    }

    public Task UpdateTenantAdminAsync(
        Guid id,
        string name,
        string rowVersion,
        CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(
            HttpMethod.Put,
            $"/users/tenant-admins/{id}",
            JsonSerializer.Serialize(new { name, rowVersion }, Json),
            cancellationToken);

    public Task DisableTenantAdminAsync(Guid id, string rowVersion, CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(
            HttpMethod.Post,
            $"/users/tenant-admins/{id}/disable",
            RowVersion(rowVersion),
            cancellationToken);

    public Task EnableTenantAdminAsync(Guid id, string rowVersion, CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(
            HttpMethod.Post,
            $"/users/tenant-admins/{id}/enable",
            RowVersion(rowVersion),
            cancellationToken);

    public async Task<ComplianceOfficerPage> ListComplianceOfficersAsync(
        int page,
        int pageSize,
        Guid? tenantId,
        bool? enabledOnly,
        string? search,
        CancellationToken cancellationToken = default)
    {
        var path = Query("/users/compliance-officers", new Dictionary<string, string?>
        {
            ["page"] = page.ToString(),
            ["pageSize"] = pageSize.ToString(),
            ["tenantId"] = tenantId?.ToString(),
            ["enabledOnly"] = Flag(enabledOnly),
            ["search"] = search
        });
        return await ReadAsync<ComplianceOfficerPage>(HttpMethod.Get, path, json: null, cancellationToken);
    }

    public Task<ComplianceOfficerItem> GetComplianceOfficerAsync(Guid id, CancellationToken cancellationToken = default) =>
        ReadAsync<ComplianceOfficerItem>(HttpMethod.Get, $"/users/compliance-officers/{id}", json: null, cancellationToken);

    public async Task<Guid> CreateComplianceOfficerAsync(
        Guid tenantId,
        string name,
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        var created = await ReadAsync<Created>(
            HttpMethod.Post,
            "/users/compliance-officers",
            JsonSerializer.Serialize(new { tenantId, name, email, password }, Json),
            cancellationToken);
        return created.Id;
    }

    public Task UpdateComplianceOfficerAsync(
        Guid id,
        string name,
        string rowVersion,
        CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(
            HttpMethod.Put,
            $"/users/compliance-officers/{id}",
            JsonSerializer.Serialize(new { name, rowVersion }, Json),
            cancellationToken);

    public Task DisableComplianceOfficerAsync(Guid id, string rowVersion, CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(
            HttpMethod.Post,
            $"/users/compliance-officers/{id}/disable",
            RowVersion(rowVersion),
            cancellationToken);

    public Task EnableComplianceOfficerAsync(Guid id, string rowVersion, CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(
            HttpMethod.Post,
            $"/users/compliance-officers/{id}/enable",
            RowVersion(rowVersion),
            cancellationToken);

    public Task<IReadOnlyList<ReportGrantItem>> ListReportGrantsAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default) =>
        ReadAsync<IReadOnlyList<ReportGrantItem>>(
            HttpMethod.Get,
            $"/tenants/{tenantId}/reports",
            json: null,
            cancellationToken);

    public Task GrantReportAsync(Guid tenantId, Guid reportId, CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(
            HttpMethod.Post,
            $"/tenants/{tenantId}/reports",
            JsonSerializer.Serialize(new { reportId }, Json),
            cancellationToken);

    public Task RevokeReportAsync(Guid tenantId, Guid reportId, CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(
            HttpMethod.Delete,
            $"/tenants/{tenantId}/reports/{reportId}",
            json: null,
            cancellationToken);

    public Task<IReadOnlyList<PlatformReportItem>> ListReportCatalogAsync(
        CancellationToken cancellationToken = default) =>
        ReadAsync<IReadOnlyList<PlatformReportItem>>(
            HttpMethod.Get,
            "/reports/catalog",
            json: null,
            cancellationToken);

    public Task UpdateReportCatalogAsync(
        Guid reportId,
        bool? isActive,
        IReadOnlyList<string>? allowedTriggers,
        CancellationToken cancellationToken = default)
    {
        object body = (isActive, allowedTriggers) switch
        {
            (not null, not null) => new { isActive, allowedTriggers },
            (not null, null) => new { isActive },
            (null, not null) => new { allowedTriggers },
            _ => throw new ArgumentException("isActive or allowedTriggers is required.")
        };
        return SendExpectingSuccessAsync(
            HttpMethod.Put,
            $"/reports/{reportId}",
            JsonSerializer.Serialize(body, Json),
            cancellationToken);
    }

    public async Task<IReadOnlyList<ClientMoneyAccountItem>> ListClientMoneyAccountsAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default)
    {
        var page = await ReadAsync<ClientMoneyAccountPage>(
            HttpMethod.Get,
            $"{ClientMoneyAccountsPath(tenantId)}?pageSize=100",
            json: null,
            cancellationToken);
        return page.Items;
    }

    public Task<ClientMoneyAccountItem> GetClientMoneyAccountAsync(
        Guid tenantId,
        Guid id,
        CancellationToken cancellationToken = default) =>
        ReadAsync<ClientMoneyAccountItem>(
            HttpMethod.Get,
            $"{ClientMoneyAccountsPath(tenantId)}/{id}",
            json: null,
            cancellationToken);

    public async Task<Guid> CreateClientMoneyAccountAsync(
        Guid tenantId,
        string currency,
        string bankName,
        string accountName,
        string accountNumber,
        string bankConnection,
        CancellationToken cancellationToken = default)
    {
        var created = await ReadAsync<Created>(
            HttpMethod.Post,
            ClientMoneyAccountsPath(tenantId),
            JsonSerializer.Serialize(new { currency, bankName, accountName, accountNumber, bankConnection }, Json),
            cancellationToken);
        return created.Id;
    }

    public async Task<IReadOnlyList<InterestRunItem>> ListInterestRunsAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        var page = await ReadAsync<InterestRunPage>(
            HttpMethod.Get,
            $"/interest/runs?tenantId={tenantId}&pageSize=10",
            json: null,
            cancellationToken);
        return page.Items;
    }

    public async Task<Guid> StartInterestRunAsync(Guid tenantId, DateOnly asOfDate, CancellationToken cancellationToken = default)
    {
        var created = await ReadAsync<Created>(
            HttpMethod.Post,
            "/interest/runs",
            JsonSerializer.Serialize(new { tenantId, asOfDate = asOfDate.ToString("yyyy-MM-dd") }, Json),
            cancellationToken);
        return created.Id;
    }

    public async Task<IReadOnlyList<ValuationRunItem>> ListValuationRunsAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        var page = await ReadAsync<ValuationRunPage>(
            HttpMethod.Get,
            $"/valuation-runs?tenantId={tenantId}&pageSize=10",
            json: null,
            cancellationToken);
        return page.Items;
    }

    public async Task<Guid> StartValuationRunAsync(Guid tenantId, DateOnly throughDate, CancellationToken cancellationToken = default)
    {
        var created = await ReadAsync<Created>(
            HttpMethod.Post,
            "/valuation-runs",
            JsonSerializer.Serialize(new { tenantId, throughDate = throughDate.ToString("yyyy-MM-dd") }, Json),
            cancellationToken);
        return created.Id;
    }

    public async Task<IReadOnlyList<AdvisoryFeeRunItem>> ListAdvisoryFeeRunsAsync(
        Guid tenantId,
        bool includeClosures,
        CancellationToken cancellationToken = default)
    {
        // BO-A1, BO-A2: the daily and manual runs, or the runs of every trigger.
        var trigger = includeClosures ? "" : "&trigger=Scheduled,Manual";
        var page = await ReadAsync<AdvisoryFeeRunPage>(
            HttpMethod.Get,
            $"/fees/advisory-runs?tenantId={tenantId}{trigger}&pageSize=10",
            json: null,
            cancellationToken);
        return page.Items;
    }

    public async Task<Guid> StartAdvisoryFeeRunAsync(Guid tenantId, DateOnly throughDate, CancellationToken cancellationToken = default)
    {
        var created = await ReadAsync<Created>(
            HttpMethod.Post,
            "/fees/advisory-runs",
            JsonSerializer.Serialize(new { tenantId, throughDate = throughDate.ToString("yyyy-MM-dd") }, Json),
            cancellationToken);
        return created.Id;
    }

    public async Task<IReadOnlyList<AdvisoryFeeScheduleItem>> ListAdvisoryFeeSchedulesAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default)
    {
        var page = await ReadAsync<AdvisoryFeeSchedulePage>(
            HttpMethod.Get,
            $"/fees/advisory-schedules?tenantId={tenantId}&pageSize=100",
            json: null,
            cancellationToken);
        return page.Items;
    }

    public Task DisableClientMoneyAccountAsync(Guid tenantId, Guid id, string rowVersion, CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(
            HttpMethod.Post,
            $"{ClientMoneyAccountsPath(tenantId)}/{id}/disable",
            RowVersion(rowVersion),
            cancellationToken);

    public Task EnableClientMoneyAccountAsync(Guid tenantId, Guid id, string rowVersion, CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(
            HttpMethod.Post,
            $"{ClientMoneyAccountsPath(tenantId)}/{id}/enable",
            RowVersion(rowVersion),
            cancellationToken);

    public async Task<IReadOnlyList<BankConnectionItem>> ListBankConnectionsAsync(CancellationToken cancellationToken = default)
    {
        var page = await ReadAsync<BankConnectionPage>(HttpMethod.Get, "/bank-connections", json: null, cancellationToken);
        return page.Items;
    }

    public async Task<IReadOnlyList<MarketDataConnectionItem>> ListMarketDataConnectionsAsync(CancellationToken cancellationToken = default)
    {
        var page = await ReadAsync<MarketDataConnectionPage>(HttpMethod.Get, "/market-data-connections", json: null, cancellationToken);
        return page.Items;
    }

    public async Task<IReadOnlyList<CorporateActionAnnouncementItem>> ListCorporateActionAnnouncementsAsync(
        string? status,
        CancellationToken cancellationToken = default)
    {
        var query = status is null ? "" : $"&status={Uri.EscapeDataString(status)}";
        var page = await ReadAsync<CorporateActionAnnouncementPage>(
            HttpMethod.Get, $"/corporate-action-announcements?page=1&pageSize=20{query}", json: null, cancellationToken);
        return page.Items;
    }

    public async Task<IReadOnlyList<BrokerConnectionItem>> ListBrokerConnectionsAsync(CancellationToken cancellationToken = default)
    {
        var page = await ReadAsync<BrokerConnectionPage>(HttpMethod.Get, "/broker-connections", json: null, cancellationToken);
        return page.Items;
    }

    public async Task<IReadOnlyList<ExecutionReportItem>> ListExecutionReportsAsync(
        string? status,
        CancellationToken cancellationToken = default)
    {
        var query = status is null ? "" : $"&status={Uri.EscapeDataString(status)}";
        var page = await ReadAsync<ExecutionReportPage>(
            HttpMethod.Get, $"/execution-reports?page=1&pageSize=20{query}", json: null, cancellationToken);
        return page.Items;
    }

    public async Task<IReadOnlyList<SafekeepingAccountItem>> ListSafekeepingAccountsAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default)
    {
        var page = await ReadAsync<SafekeepingAccountPage>(
            HttpMethod.Get, $"{SafekeepingAccountsPath(tenantId)}?pageSize=100", json: null, cancellationToken);
        return page.Items;
    }

    public async Task<Guid> CreateSafekeepingAccountAsync(
        Guid tenantId,
        string currency,
        string custodianName,
        string accountName,
        string accountNumber,
        string custodianConnection,
        CancellationToken cancellationToken = default)
    {
        var created = await ReadAsync<Created>(
            HttpMethod.Post,
            SafekeepingAccountsPath(tenantId),
            JsonSerializer.Serialize(new { currency, custodianName, accountName, accountNumber, custodianConnection }, Json),
            cancellationToken);
        return created.Id;
    }

    public Task DisableSafekeepingAccountAsync(Guid tenantId, Guid id, string rowVersion, CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(HttpMethod.Post, $"{SafekeepingAccountsPath(tenantId)}/{id}/disable", RowVersion(rowVersion), cancellationToken);

    public Task EnableSafekeepingAccountAsync(Guid tenantId, Guid id, string rowVersion, CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(HttpMethod.Post, $"{SafekeepingAccountsPath(tenantId)}/{id}/enable", RowVersion(rowVersion), cancellationToken);

    public async Task<IReadOnlyList<FirmBankAccountItem>> ListFirmBankAccountsAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default)
    {
        var page = await ReadAsync<FirmBankAccountPage>(
            HttpMethod.Get, $"{FirmBankAccountsPath(tenantId)}?pageSize=100", json: null, cancellationToken);
        return page.Items;
    }

    public async Task<Guid> CreateFirmBankAccountAsync(
        Guid tenantId,
        string currency,
        string bankName,
        string accountName,
        string accountNumber,
        CancellationToken cancellationToken = default)
    {
        var created = await ReadAsync<Created>(
            HttpMethod.Post,
            FirmBankAccountsPath(tenantId),
            JsonSerializer.Serialize(new { currency, bankName, accountName, accountNumber }, Json),
            cancellationToken);
        return created.Id;
    }

    public Task DisableFirmBankAccountAsync(Guid tenantId, Guid id, string rowVersion, CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(HttpMethod.Post, $"{FirmBankAccountsPath(tenantId)}/{id}/disable", RowVersion(rowVersion), cancellationToken);

    public Task EnableFirmBankAccountAsync(Guid tenantId, Guid id, string rowVersion, CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(HttpMethod.Post, $"{FirmBankAccountsPath(tenantId)}/{id}/enable", RowVersion(rowVersion), cancellationToken);

    public async Task<IReadOnlyList<ManagedFundItem>> ListManagedFundsAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        var page = await ReadAsync<ManagedFundPage>(
            HttpMethod.Get, $"/managed-funds?tenantId={tenantId}&pageSize=100", json: null, cancellationToken);
        return page.Items;
    }

    public Task<ManagedFundItem> GetManagedFundAsync(Guid id, CancellationToken cancellationToken = default) =>
        ReadAsync<ManagedFundItem>(HttpMethod.Get, $"/managed-funds/{id}", json: null, cancellationToken);

    public Task<FundTaxSettingsItem> GetFundTaxSettingsAsync(Guid fundId, CancellationToken cancellationToken = default) =>
        ReadAsync<FundTaxSettingsItem>(HttpMethod.Get, $"/managed-funds/{fundId}/tax-settings", json: null, cancellationToken);

    public async Task<IReadOnlyList<ClientMoneyAccountItem>> ListFundBankAccountsAsync(
        Guid tenantId,
        Guid fundId,
        CancellationToken cancellationToken = default)
    {
        var page = await ReadAsync<ClientMoneyAccountPage>(
            HttpMethod.Get, $"{FundBankAccountsPath(tenantId, fundId)}?pageSize=100", json: null, cancellationToken);
        return page.Items;
    }

    public async Task<Guid> CreateFundBankAccountAsync(
        Guid tenantId,
        Guid fundId,
        string currency,
        string bankName,
        string accountName,
        string accountNumber,
        string bankConnection,
        CancellationToken cancellationToken = default)
    {
        var created = await ReadAsync<Created>(
            HttpMethod.Post,
            FundBankAccountsPath(tenantId, fundId),
            JsonSerializer.Serialize(new { currency, bankName, accountName, accountNumber, bankConnection }, Json),
            cancellationToken);
        return created.Id;
    }

    public Task DisableFundBankAccountAsync(
        Guid tenantId, Guid fundId, Guid id, string rowVersion, CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(
            HttpMethod.Post, $"{FundBankAccountsPath(tenantId, fundId)}/{id}/disable", RowVersion(rowVersion), cancellationToken);

    public Task EnableFundBankAccountAsync(
        Guid tenantId, Guid fundId, Guid id, string rowVersion, CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(
            HttpMethod.Post, $"{FundBankAccountsPath(tenantId, fundId)}/{id}/enable", RowVersion(rowVersion), cancellationToken);

    public async Task<IReadOnlyList<SafekeepingAccountItem>> ListFundSafekeepingAccountsAsync(
        Guid tenantId,
        Guid fundId,
        CancellationToken cancellationToken = default)
    {
        var page = await ReadAsync<SafekeepingAccountPage>(
            HttpMethod.Get, $"{FundSafekeepingAccountsPath(tenantId, fundId)}?pageSize=100", json: null, cancellationToken);
        return page.Items;
    }

    public async Task<Guid> CreateFundSafekeepingAccountAsync(
        Guid tenantId,
        Guid fundId,
        string currency,
        string custodianName,
        string accountName,
        string accountNumber,
        string custodianConnection,
        CancellationToken cancellationToken = default)
    {
        var created = await ReadAsync<Created>(
            HttpMethod.Post,
            FundSafekeepingAccountsPath(tenantId, fundId),
            JsonSerializer.Serialize(new { currency, custodianName, accountName, accountNumber, custodianConnection }, Json),
            cancellationToken);
        return created.Id;
    }

    public Task DisableFundSafekeepingAccountAsync(
        Guid tenantId, Guid fundId, Guid id, string rowVersion, CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(
            HttpMethod.Post, $"{FundSafekeepingAccountsPath(tenantId, fundId)}/{id}/disable", RowVersion(rowVersion), cancellationToken);

    public Task EnableFundSafekeepingAccountAsync(
        Guid tenantId, Guid fundId, Guid id, string rowVersion, CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(
            HttpMethod.Post, $"{FundSafekeepingAccountsPath(tenantId, fundId)}/{id}/enable", RowVersion(rowVersion), cancellationToken);

    public async Task<IReadOnlyList<CustodianConnectionItem>> ListCustodianConnectionsAsync(CancellationToken cancellationToken = default)
    {
        var page = await ReadAsync<CustodianConnectionPage>(HttpMethod.Get, "/custodian-connections", json: null, cancellationToken);
        return page.Items;
    }

    private static string FundBankAccountsPath(Guid tenantId, Guid fundId) => $"/tenants/{tenantId}/managed-funds/{fundId}/bank-accounts";

    private static string FundSafekeepingAccountsPath(Guid tenantId, Guid fundId) =>
        $"/tenants/{tenantId}/managed-funds/{fundId}/safekeeping-accounts";

    private static string FirmBankAccountsPath(Guid tenantId) => $"/tenants/{tenantId}/firm-bank-accounts";

    private static string SafekeepingAccountsPath(Guid tenantId) => $"/tenants/{tenantId}/safekeeping-accounts";

    private static string ClientMoneyAccountsPath(Guid tenantId) => $"/tenants/{tenantId}/client-money-accounts";

    public Task<IReadOnlyList<CurrencyItem>> ListCurrenciesAsync(CancellationToken cancellationToken = default) =>
        ReadAsync<IReadOnlyList<CurrencyItem>>(
            HttpMethod.Get,
            "/currencies?enabledOnly=true",
            json: null,
            cancellationToken);

    public Task<InstrumentPage> ListInstrumentsAsync(
        int page,
        int pageSize,
        Guid tenantId,
        bool? enabledOnly,
        string? search,
        CancellationToken cancellationToken = default)
    {
        var path = Query("/instruments", new Dictionary<string, string?>
        {
            ["tenantId"] = tenantId.ToString(),
            ["page"] = page.ToString(),
            ["pageSize"] = pageSize.ToString(),
            ["enabledOnly"] = Flag(enabledOnly),
            ["search"] = search
        });
        return ReadAsync<InstrumentPage>(HttpMethod.Get, path, json: null, cancellationToken);
    }

    public async Task<Guid> CreateInstrumentAsync(
        Guid tenantId,
        string symbol,
        string name,
        string quoteCurrency,
        CancellationToken cancellationToken = default)
    {
        var created = await ReadAsync<Created>(
            HttpMethod.Post,
            "/instruments",
            JsonSerializer.Serialize(new { tenantId, symbol, name, quoteCurrency }, Json),
            cancellationToken);
        return created.Id;
    }

    public Task<InstrumentItem> GetInstrumentAsync(Guid id, CancellationToken cancellationToken = default) =>
        ReadAsync<InstrumentItem>(HttpMethod.Get, $"/instruments/{id}", json: null, cancellationToken);

    public Task UpdateInstrumentAsync(
        Guid id,
        string symbol,
        string name,
        string rowVersion,
        CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(
            HttpMethod.Put,
            $"/instruments/{id}",
            JsonSerializer.Serialize(new { symbol, name, rowVersion }, Json),
            cancellationToken);

    public Task DisableInstrumentAsync(Guid id, string rowVersion, CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(
            HttpMethod.Post,
            $"/instruments/{id}/disable",
            RowVersion(rowVersion),
            cancellationToken);

    public Task EnableInstrumentAsync(Guid id, string rowVersion, CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(
            HttpMethod.Post,
            $"/instruments/{id}/enable",
            RowVersion(rowVersion),
            cancellationToken);

    public Task<IReadOnlyList<CountryItem>> ListCountriesAsync(CancellationToken cancellationToken = default) =>
        ReadAsync<IReadOnlyList<CountryItem>>(HttpMethod.Get, "/countries", json: null, cancellationToken);

    public Task SetInstrumentTaxAttributesAsync(
        Guid id,
        string? issuerCountry,
        IReadOnlyList<FifTreatmentItem> fifTreatments,
        string rowVersion,
        CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(
            HttpMethod.Put,
            $"/instruments/{id}/tax-attributes",
            JsonSerializer.Serialize(new { issuerCountry, fifTreatments, rowVersion }, Json),
            cancellationToken);

    public Task SetInstrumentAssetCategoriesAsync(
        Guid id,
        IReadOnlyList<AssetCategoryItem> assetCategories,
        string? assetCategoryNote,
        string rowVersion,
        CancellationToken cancellationToken = default) =>
        SendExpectingSuccessAsync(
            HttpMethod.Put,
            $"/instruments/{id}/asset-categories",
            JsonSerializer.Serialize(new { assetCategories, assetCategoryNote, rowVersion }, Json),
            cancellationToken);

    public Task<LedgerCheckItem> GetLedgerCheckAsync(Guid tenantId, Guid? accountId, CancellationToken cancellationToken = default) =>
        ReadAsync<LedgerCheckItem>(
            HttpMethod.Get,
            Query($"/tenants/{tenantId}/ledger-check", new Dictionary<string, string?> { ["accountId"] = accountId?.ToString() }),
            json: null,
            cancellationToken);

    /// <summary>ledger-replay R31: no <c>Idempotency-Key</c>; a member outside the scope is sent as null.</summary>
    public Task<RepairLedgerResult> RepairLedgerAsync(
        Guid tenantId, Guid? accountId, Guid? instrumentId, CancellationToken cancellationToken = default) =>
        ReadAsync<RepairLedgerResult>(
            HttpMethod.Post,
            "/ledger-replays",
            JsonSerializer.Serialize(new { tenantId, accountId, instrumentId }, Json),
            cancellationToken);

    public Task<LedgerReplayPage> ListLedgerReplaysAsync(
        Guid tenantId,
        int page,
        int pageSize,
        Guid? accountId,
        Guid? instrumentId,
        CancellationToken cancellationToken = default) =>
        ReadAsync<LedgerReplayPage>(
            HttpMethod.Get,
            Query("/ledger-replays", new Dictionary<string, string?>
            {
                ["tenantId"] = tenantId.ToString(),
                ["page"] = page.ToString(),
                ["pageSize"] = pageSize.ToString(),
                ["accountId"] = accountId?.ToString(),
                ["instrumentId"] = instrumentId?.ToString()
            }),
            json: null,
            cancellationToken);

    public Task<LedgerReplayItem> GetLedgerReplayAsync(Guid id, CancellationToken cancellationToken = default) =>
        ReadAsync<LedgerReplayItem>(HttpMethod.Get, $"/ledger-replays/{id}", json: null, cancellationToken);

    private static string RowVersion(string rowVersion) =>
        JsonSerializer.Serialize(new { rowVersion }, Json);

    private static string? Flag(bool? value) => value switch
    {
        true => "true",
        false => "false",
        _ => null
    };

    private static string Query(string path, IReadOnlyDictionary<string, string?> values)
    {
        var pairs = values
            .Where(pair => !string.IsNullOrWhiteSpace(pair.Value))
            .Select(pair => Uri.EscapeDataString(pair.Key) + "=" + Uri.EscapeDataString(pair.Value!));
        var query = string.Join("&", pairs);
        return query.Length == 0 ? path : path + "?" + query;
    }

    private async Task<T> ReadAsync<T>(HttpMethod method, string path, string? json, CancellationToken cancellationToken)
    {
        var (status, body) = await SendExpectingBodyAsync(method, path, json, cancellationToken);
        if (status is < 200 or >= 300)
        {
            throw new PlatformApiException(status, body);
        }

        return JsonSerializer.Deserialize<T>(body, Json)
            ?? throw new PlatformApiException(status, body);
    }

    private async Task SendExpectingSuccessAsync(
        HttpMethod method,
        string path,
        string? json,
        CancellationToken cancellationToken)
    {
        var (status, body) = await SendExpectingBodyAsync(method, path, json, cancellationToken);
        if (status is < 200 or >= 300)
        {
            throw new PlatformApiException(status, body);
        }
    }

    private Task<(int Status, string Body)> SendExpectingBodyAsync(
        HttpMethod method,
        string path,
        string? json,
        CancellationToken cancellationToken) =>
        SendAsync(method, path, json, cancellationToken);

    private sealed record Created(Guid Id);

    private async Task<(int Status, string Body)> SendAsync(
        HttpMethod method,
        string path,
        string? json,
        CancellationToken cancellationToken)
    {
        using var response = await SendOnceAsync(method, path, json, access.AccessToken, cancellationToken);
        if (response.StatusCode != HttpStatusCode.Unauthorized)
        {
            return ((int)response.StatusCode, await response.Content.ReadAsStringAsync(cancellationToken));
        }

        var next = await RefreshAsync(cancellationToken);
        if (next is null)
        {
            return ((int)response.StatusCode, await response.Content.ReadAsStringAsync(cancellationToken));
        }

        using var retry = await SendOnceAsync(method, path, json, next, cancellationToken);
        return ((int)retry.StatusCode, await retry.Content.ReadAsStringAsync(cancellationToken));
    }

    private async Task<HttpResponseMessage> SendOnceAsync(
        HttpMethod method,
        string path,
        string? json,
        string? accessToken,
        CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(method, path);
        if (json is not null)
        {
            request.Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        }

        if (!string.IsNullOrEmpty(accessToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        return await api.SendAsync(request, cancellationToken);
    }

    private async Task<string?> RefreshAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(access.RefreshToken))
        {
            return null;
        }

        var next = await tokenRefresh.ExchangeAsync(access.RefreshToken, cancellationToken);
        if (next is null)
        {
            return null;
        }

        access.Store(next.AccessToken, next.RefreshToken, next.ExpiresAt);
        return next.AccessToken;
    }
}
