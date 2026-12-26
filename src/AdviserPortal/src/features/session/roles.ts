export const roles = {
  systemAdmin: "systemAdmin",
  tenantAdmin: "tenantAdmin",
  adviser: "adviser",
  customer: "customer",
  complianceOfficer: "complianceOfficer",
} as const;

export type Role = (typeof roles)[keyof typeof roles];

export function isRole(value: string | null | undefined): value is Role {
  return value === roles.systemAdmin
    || value === roles.tenantAdmin
    || value === roles.adviser
    || value === roles.customer
    || value === roles.complianceOfficer;
}

/** The roles of the client adviser-portal (compliance-role R4). */
export function canUseAdviserPortal(role: string | null | undefined) {
  return role === roles.tenantAdmin || role === roles.adviser || role === roles.complianceOfficer;
}

export function shouldLoadTenant(role: string | null | undefined, tenantCode: string | null | undefined) {
  return Boolean(tenantCode) && canUseAdviserPortal(role);
}

/** `/customers` and the tab Due diligence; a ComplianceOfficer has them too (compliance-role R23). */
export function canAccessCustomers(role: string | null | undefined) {
  return role === roles.tenantAdmin || role === roles.adviser || role === roles.complianceOfficer;
}

/** adviser-portal-advice-records "Routes": advice.read, the advice records in the caller's scope. */
export function canReadAdvice(role: string | null | undefined) {
  return role === roles.tenantAdmin || role === roles.adviser || role === roles.complianceOfficer;
}

/** adviser-portal-advice "Routes": advice.manage, the forms of the tab Advice. A ComplianceOfficer reads the tab. */
export function canWriteAdvice(role: string | null | undefined) {
  return role === roles.tenantAdmin || role === roles.adviser;
}

/**
 * adviser-portal-due-diligence-review "Routes": the review reasons in the caller's scope, and their count (due-diligence-review
 * R39): an Adviser reads those of their own Customers. The route asks no role for a kind of reason; the server does.
 */
export function canReadReviewReasons(role: string | null | undefined) {
  return role === roles.tenantAdmin || role === roles.adviser || role === roles.complianceOfficer;
}

/** compliance-role R23: a ComplianceOfficer reads every Customer and writes none. */
export function isComplianceOfficer(role: string | null | undefined) {
  return role === roles.complianceOfficer;
}

/** Who reads the Customers of the whole firm (compliance-role R11, R24): a TenantAdmin and a ComplianceOfficer. */
export function readsWholeFirm(role: string | null | undefined) {
  return role === roles.tenantAdmin || role === roles.complianceOfficer;
}

export function canAccessDashboard(role: string | null | undefined) {
  return role === roles.tenantAdmin || role === roles.adviser;
}

export function canAccessReports(role: string | null | undefined) {
  return role === roles.tenantAdmin || role === roles.adviser || role === roles.complianceOfficer;
}

export function canAccessPortfolios(role: string | null | undefined) {
  return role === roles.tenantAdmin || role === roles.adviser;
}

export function canAccessAccounts(role: string | null | undefined) {
  return role === roles.tenantAdmin || role === roles.adviser;
}

export function canAccessTransactions(role: string | null | undefined) {
  return role === roles.tenantAdmin || role === roles.adviser;
}

/**
 * adviser-portal-compliance-officer-accounts "Routes": who opens the page of an account, of a Transaction, of a
 * withdrawal and of a transfer. A ComplianceOfficer reads them with no action and has none of their lists.
 */
export function canOpenAccountPages(role: string | null | undefined) {
  return role === roles.tenantAdmin || role === roles.adviser || role === roles.complianceOfficer;
}

export function canAccessAdvisers(role: string | null | undefined) {
  return role === roles.tenantAdmin;
}

export function canAccessProfile(role: string | null | undefined) {
  return role === roles.tenantAdmin || role === roles.adviser || role === roles.complianceOfficer;
}

export function canAccessFees(role: string | null | undefined) {
  return role === roles.tenantAdmin || role === roles.adviser;
}

/** fees.manage: create, edit and delete trade fee schedules (adviser-portal-fees F4). */
export function canManageFees(role: string | null | undefined) {
  return role === roles.tenantAdmin;
}

/** advisory-fee-runs.read: the Advisory fee runs pages (adviser-portal-advisory-fees FA15, FA17). */
export function canReadAdvisoryFeeRuns(role: string | null | undefined) {
  return role === roles.tenantAdmin;
}

/** advisory-fee-charges.waive: the Waive action on a charge and at a closure (FA24, FA31). */
export function canWaiveAdvisoryFee(role: string | null | undefined) {
  return role === roles.tenantAdmin;
}

/** statement-lines.manage: the Bank receipts pages (deposit-matching D34). */
export function canManageStatementLines(role: string | null | undefined) {
  return role === roles.tenantAdmin;
}

/** bank-reconciliation D51, D52: the Bank reconciliation pages and the firm reports are for a TenantAdmin. */
export function canManageBankReconciliations(role: string | null | undefined) {
  return role === roles.tenantAdmin;
}

/** nominated-bank-accounts.verify: the Bank account checks page (withdrawals D42). */
export function canCheckBankAccounts(role: string | null | undefined) {
  return role === roles.tenantAdmin;
}

/** interest-rates.read: the Interest rates page (interest-run D59). */
export function canAccessInterestRates(role: string | null | undefined) {
  return role === roles.tenantAdmin || role === roles.adviser;
}

/** interest-rates.manage: create, edit and delete a pending interest rate (D59). */
export function canManageInterestRates(role: string | null | undefined) {
  return role === roles.tenantAdmin;
}

/** interest-runs.read: the Interest runs pages (D60). */
export function canReadInterestRuns(role: string | null | undefined) {
  return role === roles.tenantAdmin;
}

/** withdrawals.read for staff: the Withdrawals pages (withdrawals D46). */
export function canAccessWithdrawals(role: string | null | undefined) {
  return role === roles.tenantAdmin || role === roles.adviser;
}

/** orders.read and orders.place: the Orders pages (D71). */
export function canAccessOrders(role: string | null | undefined) {
  return role === roles.tenantAdmin || role === roles.adviser;
}

/** rebalances P19: the Rebalances pages are the TenantAdmin's and the Adviser's (R1). */
export function canAccessRebalances(role: string | null | undefined) {
  return role === roles.tenantAdmin || role === roles.adviser;
}

/** trade-settlement D76: the Trade settlements pages are the TenantAdmin's (R1). */
export function canManageTradeSettlements(role: string | null | undefined) {
  return role === roles.tenantAdmin;
}

/** migration-batches D80: the Migration batches pages are the TenantAdmin's (R1). */
export function canManageMigrationBatches(role: string | null | undefined) {
  return role === roles.tenantAdmin;
}

/** corporate-actions.read: the Corporate actions pages (D64, D65). */
export function canAccessCorporateActions(role: string | null | undefined) {
  return role === roles.tenantAdmin || role === roles.adviser;
}

/** corporate-actions.manage: enter, change, cancel and apply a corporate action (D66, D67). */
export function canManageCorporateActions(role: string | null | undefined) {
  return role === roles.tenantAdmin;
}

/** in-kind-transfers.read and .request: the Transfers pages (in-kind-transfers D88). */
export function canAccessInKindTransfers(role: string | null | undefined) {
  return role === roles.tenantAdmin || role === roles.adviser;
}

/**
 * compliance-role R22, R24: whether the current user holds the compliance permissions, as the server says on
 * `GET /users/me`. A TenantAdmin of a Tenant that reserves compliance does not; the gates of the tab Due diligence ask
 * this and not the role.
 */
export function holdsCompliancePermissions(me: { compliancePermissions?: boolean } | null | undefined) {
  return me?.compliancePermissions === true;
}

/** in-kind-transfers.approve: approve, reject and set aside, and the count waiting for approval (D88, D89). */
export function canApproveInKindTransfers(role: string | null | undefined) {
  return role === roles.tenantAdmin;
}

/** transactions.adjust: the Adjustments pages, their count, and the open requests on an account (adjustment-review
 * D103–D105). */
export function canManageAdjustments(role: string | null | undefined) {
  return role === roles.tenantAdmin;
}

/** custody-movements.manage: the Custody movements page (in-kind-transfers D90). */
export function canManageCustodyMovements(role: string | null | undefined) {
  return role === roles.tenantAdmin;
}

/** custodian-reconciliations.manage: the Custodian reconciliation pages (in-kind-transfers D91, D92). */
export function canManageCustodianReconciliations(role: string | null | undefined) {
  return role === roles.tenantAdmin;
}

/** period-close.manage: the Period close page (adviser-portal-period-close CL1). */
export function canManagePeriodClose(role: string | null | undefined) {
  return role === roles.tenantAdmin;
}

/** ledger-check.read and ledger-replays.read: the Ledger check pages (adviser-portal-ledger-check LC1). */
export function canReadLedgerCheck(role: string | null | undefined) {
  return role === roles.tenantAdmin;
}

/** managed-funds.read: the managed funds of the firm (adviser-portal-managed-funds "Routes"). No Adviser. */
export function canReadManagedFunds(role: string | null | undefined) {
  return role === roles.tenantAdmin || role === roles.complianceOfficer;
}

/** dealing-instructions.read: the applications and redemptions in the caller's scope (adviser-portal-fund-dealing UD12). */
export function canReadDealingInstructions(role: string | null | undefined) {
  return role === roles.tenantAdmin || role === roles.adviser || role === roles.complianceOfficer;
}

/** managed-funds.manage: every form and every action of the page of a fund (adviser-portal-managed-funds FU20, FU30). */
export function canManageManagedFunds(role: string | null | undefined) {
  return role === roles.tenantAdmin;
}
