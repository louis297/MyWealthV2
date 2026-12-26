namespace MyWealthV2.Application.Common.Security;

public static class Policies
{
    public const string TenantsManage = "tenants.manage";
    public const string TenantsRead = "tenants.read";
    public const string TenantAdminsManage = "tenant-admins.manage";
    public const string AdvisersManage = "advisers.manage";
    public const string CustomersManage = "customers.manage";
    public const string CustomersManageOwn = "customers.manage-own";
    public const string UsersMe = "users.me";
    public const string InstrumentsRead = "instruments.read";
    public const string InstrumentsCreate = "instruments.create";
    public const string InstrumentsManage = "instruments.manage";
    public const string AccountsRead = "accounts.read";
    public const string AccountsCreate = "accounts.create";
    public const string AccountsManage = "accounts.manage";
    public const string TransactionsRead = "transactions.read";
    public const string TransactionsCreate = "transactions.create";
    public const string TransactionsAdjust = "transactions.adjust";
    public const string StatementLinesManage = "statement-lines.manage";
    public const string BankReconciliationsManage = "bank-reconciliations.manage";
    public const string NominatedBankAccountsRead = "nominated-bank-accounts.read";
    public const string NominatedBankAccountsManage = "nominated-bank-accounts.manage";
    public const string NominatedBankAccountsVerify = "nominated-bank-accounts.verify";
    public const string WithdrawalsRead = "withdrawals.read";
    public const string WithdrawalsRequest = "withdrawals.request";
    public const string WithdrawalsApprove = "withdrawals.approve";
    public const string AccountClosuresRead = "account-closures.read";
    public const string AccountClosuresRequest = "account-closures.request";
    public const string PortfoliosRead = "portfolios.read";
    public const string PortfoliosManage = "portfolios.manage";
    public const string FeesRead = "fees.read";
    public const string FeesManage = "fees.manage";
    public const string InterestRatesRead = "interest-rates.read";
    public const string InterestRatesManage = "interest-rates.manage";
    public const string InterestRunsRead = "interest-runs.read";
    public const string InterestRunsStart = "interest-runs.start";
    public const string ValuationRunsRead = "valuation-runs.read";
    public const string ValuationRunsStart = "valuation-runs.start";
    public const string AdvisoryFeeRunsRead = "advisory-fee-runs.read";
    public const string AdvisoryFeeRunsStart = "advisory-fee-runs.start";
    public const string AdvisoryFeeChargesWaive = "advisory-fee-charges.waive";
    public const string LedgerCheckRead = "ledger-check.read";
    public const string LedgerReplaysRead = "ledger-replays.read";
    public const string CorporateActionsRead = "corporate-actions.read";
    public const string CorporateActionsManage = "corporate-actions.manage";
    public const string OrdersRead = "orders.read";
    public const string OrdersPlace = "orders.place";
    public const string TradeSettlementsManage = "trade-settlements.manage";
    public const string RebalancesRead = "rebalances.read";
    public const string RebalancesConfirm = "rebalances.confirm";
    public const string MigrationBatchesManage = "migration-batches.manage";
    public const string PeriodCloseManage = "period-close.manage";

    public const string InKindTransfersRead = "in-kind-transfers.read";

    public const string InKindTransfersRequest = "in-kind-transfers.request";

    public const string InKindTransfersApprove = "in-kind-transfers.approve";

    public const string CustodyMovementsManage = "custody-movements.manage";

    public const string CustodianReconciliationsManage = "custodian-reconciliations.manage";
    public const string ReportsCustomerRead = "reports.customer.read";
    public const string ReportsCustomerCreate = "reports.customer.create";
    public const string ReportsBookRead = "reports.book.read";
    public const string ReportsBookCreate = "reports.book.create";
    public const string ReportsTenantRead = "reports.tenant.read";
    public const string ReportsTenantCreate = "reports.tenant.create";

    /// <summary>Due-diligence-decision R1: approve or decline a due diligence record, and read its risk rating.</summary>
    public const string DueDiligenceApprove = "due-diligence.approve";

    /// <summary>Due-diligence-enhanced R1, R3: approve a due diligence record at the level Enhanced, besides
    /// <see cref="DueDiligenceApprove"/>.</summary>
    public const string DueDiligenceApproveEnhanced = "due-diligence.approve-enhanced";

    /// <summary>Due-diligence-screening R1: read screenings and hits, ask for a screening, record an own search and
    /// decide a hit. Held by the TenantAdmin only.</summary>
    public const string DueDiligenceScreen = "due-diligence.screen";

    /// <summary>Due-diligence-decision R1, R38: set and lift a restriction of a Customer, and read its reasons.</summary>
    public const string CustomersRestrict = "customers.restrict";

    /// <summary>Account-monitoring R1: read the alerts of the firm and close them. Held by the TenantAdmin only.</summary>
    public const string MonitoringAlertsManage = "monitoring-alerts.manage";

    /// <summary>Account-monitoring R1, R28: open, read and decide suspicion records. Held by the TenantAdmin only.</summary>
    public const string SuspicionRecordsManage = "suspicion-records.manage";

    /// <summary>Due-diligence-file-and-register R1, R18: make the due diligence file of a Customer and read who made one.
    /// It reads through <see cref="DueDiligenceApprove"/>, <see cref="DueDiligenceScreen"/>, <see cref="CustomersRestrict"/>
    /// and <see cref="MonitoringAlertsManage"/>, so it is given only to a role that holds them. Held by the TenantAdmin only.</summary>
    public const string DueDiligenceFile = "due-diligence.file";

    /// <summary>Compliance-role R1: the six routes of <c>/users/compliance-officers</c>. Held by the SystemAdmin only.</summary>
    public const string ComplianceOfficersManage = "compliance-officers.manage";

    /// <summary>Compliance-role R10: read the Customers of the whole Tenant and read and prepare the due diligence record
    /// of any of them, with no write of a Customer. Held by the ComplianceOfficer only.</summary>
    public const string DueDiligenceManage = "due-diligence.manage";

    /// <summary>Compliance-role R13: the Due Diligence Register, in the place of <c>reports.tenant.*</c>. One of the
    /// compliance permissions.</summary>
    public const string DueDiligenceRegister = "due-diligence.register";

    /// <summary>Due-diligence-reliance R1, R2: create, change and end the reliance arrangements of the Tenant. The ninth
    /// compliance permission.</summary>
    public const string RelianceArrangementsManage = "reliance-arrangements.manage";

    /// <summary>Advice-records R2: read the fact find, the risk profile and the advice records of a Customer, and the firm's
    /// risk questionnaire. Held by the TenantAdmin, the Adviser and the ComplianceOfficer.</summary>
    public const string AdviceRead = "advice.read";

    /// <summary>Advice-records R2: write a fact find, record and withdraw a risk profile assessment, preview a set of
    /// answers, and write, give, decide on and withdraw an advice record. Held by the TenantAdmin and the Adviser.</summary>
    public const string AdviceManage = "advice.manage";

    /// <summary>Managed-funds R1, R13: read the funds of the Tenant and their accounts. Held by the SystemAdmin, the
    /// TenantAdmin and the ComplianceOfficer. It is no compliance permission.</summary>
    public const string ManagedFundsRead = "managed-funds.read";

    /// <summary>Managed-funds R1, R2, R13: open and change a fund, and write on its accounts beside the permission of the
    /// route. Held by the TenantAdmin only.</summary>
    public const string ManagedFundsManage = "managed-funds.manage";

    /// <summary>Fund-dealing R1: read the applications and redemptions of the Accounts in scope, and the funds that can be dealt
    /// in. Held by the TenantAdmin, the Adviser, the ComplianceOfficer and the Customer.</summary>
    public const string DealingInstructionsRead = "dealing-instructions.read";

    /// <summary>Fund-dealing R1: enter and cancel an application or a redemption. Held by the TenantAdmin and the Adviser.</summary>
    public const string DealingInstructionsPlace = "dealing-instructions.place";
}
