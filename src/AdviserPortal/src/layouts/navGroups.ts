import type { LucideIcon } from "lucide-react";
import {
  ArrowLeftRightIcon,
  NotebookPenIcon,
  HandshakeIcon,
  SirenIcon,
  BanknoteArrowUpIcon,
  BriefcaseIcon,
  CalculatorIcon,
  CalendarCheckIcon,
  CalendarClockIcon,
  CalendarSearchIcon,
  ChartPieIcon,
  ClipboardListIcon,
  CoinsIcon,
  FileChartColumnIcon,
  GaugeIcon,
  HandCoinsIcon,
  ImportIcon,
  LandmarkIcon,
  LayoutDashboardIcon,
  ListChecksIcon,
  MegaphoneIcon,
  NewspaperIcon,
  PackageIcon,
  PackageSearchIcon,
  PencilLineIcon,
  PercentIcon,
  ReceiptIcon,
  RefreshCwIcon,
  ScaleIcon,
  ScrollTextIcon,
  ShieldAlertIcon,
  ShieldCheckIcon,
  SplitIcon,
  UserRoundCogIcon,
  UsersIcon,
  WalletIcon,
} from "lucide-react";
import {
  canAccessAccounts,
  canAccessAdvisers,
  canAccessCorporateActions,
  canAccessCustomers,
  canAccessDashboard,
  canAccessFees,
  canAccessInKindTransfers,
  canAccessInterestRates,
  canAccessOrders,
  canAccessPortfolios,
  canAccessRebalances,
  canAccessReports,
  canAccessTransactions,
  canAccessWithdrawals,
  canCheckBankAccounts,
  canManageAdjustments,
  canManageBankReconciliations,
  canManageCustodianReconciliations,
  canManageCustodyMovements,
  canManageMigrationBatches,
  canManagePeriodClose,
  canManageStatementLines,
  canManageTradeSettlements,
  canReadAdvice,
  canReadDealingInstructions,
  canReadLedgerCheck,
  canReadManagedFunds,
  canReadReviewReasons,
  isComplianceOfficer,
} from "@/features/session/roles";

/**
 * The eleven counts of the nav (Dashboard contract D88, D90, D103; adviser-portal-due-diligence DD24; adviser-portal-managed-funds FU2;
 * adviser-portal-due-diligence-screening and adviser-portal-due-diligence-review "The nav and Waiting for someone"; adviser-portal-advice-records
 * "The review of advice; adviser-portal-fund-tax FT24; adviser-portal-fund-limits FL2").
 */
export type NavCount =
  | "dueDiligence"
  | "screeningHits"
  | "reviewReasons"
  | "monitoringAlerts"
  | "adviceReviews"
  | "transfers"
  | "custodyMovements"
  | "unitPricesHeld"
  | "fundTaxQuarters"
  | "limitBreaches"
  | "adjustments";

export type NavItem = {
  to: string;
  label: string;
  icon: LucideIcon;
  /** Whether the user sees the item, by the role and, for the group Compliance, by `compliancePermissions`. */
  visible: (role: string | null | undefined, compliancePermissions?: boolean) => boolean;
  /** A count shown beside the label when above 0. */
  count?: NavCount;
  /** NG6: routes of pages with no item of their own that are reached from this item, and mark it. */
  also?: string[];
  /**
   * "The current item": routes that mark this item for one role only, which has no item of their own for them
   * (adviser-portal-compliance-officer-accounts CO7).
   */
  alsoFor?: (role: string | null | undefined) => string[];
  /**
   * "The current item": the subject of a fund whose page, `/managed-funds/:id/<subject>` and what is under it, is this item's and
   * not that of Funds (adviser-portal-fund-income FI2; adviser-portal-page-structure PS38).
   */
  fundSubject?: string;
};

export type NavGroup = {
  id: string;
  label: string;
  items: NavItem[];
};

/**
 * adviser-portal-nav-groups "Groups": the groups of the nav and the items of each, in order. This list is the one
 * place that places an item; a spec that adds one names its group and its place in that table.
 */
export const navGroups: NavGroup[] = [
  {
    id: "overview",
    label: "Overview",
    items: [
      { to: "/dashboard", label: "Dashboard", icon: LayoutDashboardIcon, visible: canAccessDashboard },
      { to: "/reports", label: "Reports", icon: FileChartColumnIcon, visible: canAccessReports },
    ],
  },
  {
    id: "customers",
    label: "Customers and accounts",
    items: [
      {
        to: "/customers",
        label: "Customers",
        icon: UsersIcon,
        visible: canAccessCustomers,
        count: "dueDiligence",
        // adviser-portal-compliance-officer-accounts CO7: a ComplianceOfficer reaches these pages from a Customer.
        alsoFor: (role) => (isComplianceOfficer(role) ? ["/accounts", "/transactions", "/withdrawals", "/transfers"] : []),
      },
      { to: "/accounts", label: "Accounts", icon: WalletIcon, visible: canAccessAccounts },
      { to: "/portfolios", label: "Portfolios", icon: BriefcaseIcon, visible: canAccessPortfolios },
      // adviser-portal-advice-records AR16: no count, since nothing of an advice record waits for a second person.
      { to: "/advice-records", label: "Advice records", icon: ScrollTextIcon, visible: canReadAdvice },
      // adviser-portal-advice-records AR32: the open advice review reasons in the caller's scope.
      { to: "/advice-reviews", label: "Advice reviews", icon: CalendarSearchIcon, visible: canReadAdvice, count: "adviceReviews" },
    ],
  },
  {
    // adviser-portal-due-diligence-screening point 1: the lists of the people with the compliance permissions.
    id: "compliance",
    label: "Compliance",
    items: [
      {
        to: "/screening-hits",
        label: "Screening hits",
        icon: ShieldAlertIcon,
        visible: (_role, compliancePermissions) => compliancePermissions === true,
        count: "screeningHits",
      },
      // adviser-portal-due-diligence-review point 2: the reasons of the firm, or of an Adviser's own Customers.
      { to: "/review-reasons", label: "Review reasons", icon: CalendarClockIcon, visible: canReadReviewReasons, count: "reviewReasons" },
      // adviser-portal-account-monitoring AM1, AM2: the alerts, with a count, and the suspicion records, with none, ever.
      {
        to: "/monitoring-alerts",
        label: "Alerts",
        icon: SirenIcon,
        visible: (_role, compliancePermissions) => compliancePermissions === true,
        count: "monitoringAlerts",
      },
      {
        to: "/suspicion-records",
        label: "Suspicion records",
        icon: NotebookPenIcon,
        visible: (_role, compliancePermissions) => compliancePermissions === true,
      },
      // adviser-portal-due-diligence-reliance RL1: the arrangements of the firm, for everyone who prepares records, with
      // no count: nothing in the list waits for a person.
      { to: "/reliance-arrangements", label: "Reliance arrangements", icon: HandshakeIcon, visible: canReadReviewReasons },
    ],
  },
  {
    id: "trading",
    label: "Trading",
    items: [
      { to: "/orders", label: "Orders", icon: ClipboardListIcon, visible: canAccessOrders },
      { to: "/rebalances", label: "Rebalances", icon: RefreshCwIcon, visible: canAccessRebalances },
      { to: "/trade-settlements", label: "Trade settlements", icon: HandCoinsIcon, visible: canManageTradeSettlements },
      { to: "/transactions", label: "Transactions", icon: ArrowLeftRightIcon, visible: canAccessTransactions },
    ],
  },
  {
    id: "cash-and-bank",
    label: "Cash and bank",
    items: [
      { to: "/statement-lines", label: "Bank receipts", icon: LandmarkIcon, visible: canManageStatementLines },
      { to: "/bank-reconciliations", label: "Bank reconciliation", icon: ScaleIcon, visible: canManageBankReconciliations },
      { to: "/withdrawals", label: "Withdrawals", icon: BanknoteArrowUpIcon, visible: canAccessWithdrawals },
      { to: "/nominated-bank-accounts", label: "Bank account checks", icon: ShieldCheckIcon, visible: canCheckBankAccounts },
    ],
  },
  {
    id: "custody",
    label: "Custody",
    items: [
      {
        to: "/custody-movements",
        label: "Custody movements",
        icon: PackageSearchIcon,
        visible: canManageCustodyMovements,
        count: "custodyMovements",
      },
      {
        to: "/custodian-reconciliations",
        label: "Custodian reconciliation",
        icon: ScaleIcon,
        visible: canManageCustodianReconciliations,
      },
      { to: "/transfers", label: "Transfers", icon: PackageIcon, visible: canAccessInKindTransfers, count: "transfers" },
      { to: "/corporate-actions", label: "Corporate actions", icon: SplitIcon, visible: canAccessCorporateActions },
    ],
  },
  {
    // adviser-portal-managed-funds FU1, FU2: the count is of the Open funds with a held unit price, for a TenantAdmin.
    id: "managed-funds",
    label: "Managed funds",
    // adviser-portal-fund-dealing UD12: Unit dealing has no count. It is, with Fund updates, what an Adviser has here.
    // adviser-portal-fund-tax FT24: the count of Fund tax is of the open fund tax quarters, for a TenantAdmin.
    items: [
      { to: "/managed-funds", label: "Funds", icon: ChartPieIcon, visible: canReadManagedFunds, count: "unitPricesHeld" },
      { to: "/dealing-instructions", label: "Unit dealing", icon: CoinsIcon, visible: canReadDealingInstructions },
      { to: "/fund-tax", label: "Fund tax", icon: CalculatorIcon, visible: canReadManagedFunds, count: "fundTaxQuarters", fundSubject: "tax" },
      // adviser-portal-fund-update UP1, UP2: no count, since nothing of a fund update waits for a person. An Adviser reads the released ones.
      { to: "/fund-updates", label: "Fund updates", icon: NewspaperIcon, visible: canReadDealingInstructions, fundSubject: "fund-updates" },
      // adviser-portal-fund-limits FL1, FL2: the count is of the limit breaches that nobody assessed, for a TenantAdmin.
      { to: "/fund-limits", label: "Fund limits", icon: GaugeIcon, visible: canReadManagedFunds, count: "limitBreaches", fundSubject: "limits" },
    ],
  },
  {
    id: "ledger",
    label: "Ledger",
    items: [
      { to: "/adjustments", label: "Adjustments", icon: PencilLineIcon, visible: canManageAdjustments, count: "adjustments" },
      { to: "/period-close", label: "Period close", icon: CalendarCheckIcon, visible: canManagePeriodClose },
      {
        to: "/ledger-check",
        label: "Ledger check",
        icon: ListChecksIcon,
        visible: canReadLedgerCheck,
        also: ["/ledger-replays"],
      },
    ],
  },
  {
    id: "firm-setup",
    label: "Firm setup",
    items: [
      { to: "/fees", label: "Fees", icon: ReceiptIcon, visible: canAccessFees },
      {
        to: "/interest/rates",
        label: "Interest",
        icon: PercentIcon,
        visible: canAccessInterestRates,
        also: ["/interest/runs"],
      },
      { to: "/advisers", label: "Advisers", icon: UserRoundCogIcon, visible: canAccessAdvisers },
      // adviser-portal-disclosure DS1: the firm's own statement, read only, with no count: nothing in it waits for a person.
      { to: "/disclosure-statement", label: "Disclosure statement", icon: MegaphoneIcon, visible: canReadAdvice },
      { to: "/migration-batches", label: "Migration batches", icon: ImportIcon, visible: canManageMigrationBatches },
    ],
  },
];

/** NG2: the groups a role sees, each with the items it sees. A group with no such item is left out. */
export function visibleNavGroups(role: string | null | undefined, compliancePermissions?: boolean): NavGroup[] {
  return navGroups
    .map((group) => ({ ...group, items: group.items.filter((item) => item.visible(role, compliancePermissions)) }))
    .filter((group) => group.items.length > 0);
}

/** The item whose subject of a fund the path is of, if it is of one. */
function itemOfFundSubject(pathname: string): NavItem | undefined {
  const [, collection, , subject] = pathname.split("/");
  return collection === "managed-funds" && subject
    ? navGroups.flatMap((group) => group.items).find((item) => item.fundSubject === subject)
    : undefined;
}

/**
 * NG6: an item is current when the path is its route, or one of the routes that mark it, or a path under one. A path of a subject
 * of a fund marks the item of that subject and no other (adviser-portal-fund-income FI2).
 */
export function isCurrentNavItem(item: NavItem, pathname: string, role?: string | null): boolean {
  const owner = itemOfFundSubject(pathname);
  if (owner) {
    return item.to === owner.to;
  }
  return [item.to, ...(item.also ?? []), ...(item.alsoFor?.(role) ?? [])].some(
    (route) => pathname === route || pathname.startsWith(`${route}/`),
  );
}

/** NG4: where the browser keeps the ids of the folded groups, as a JSON list. Not a token, so `localStorage` is allowed. */
export const navFoldedKey = "adviser-portal-nav-folded";

/** NG4: the kept ids of the folded groups. A value that cannot be read, and an id that is no group, are ignored. */
export function readFoldedNavGroups(): string[] {
  try {
    const kept: unknown = JSON.parse(localStorage.getItem(navFoldedKey) ?? "[]");
    return Array.isArray(kept) ? navGroups.map((group) => group.id).filter((id) => kept.includes(id)) : [];
  } catch {
    return [];
  }
}

export function writeFoldedNavGroups(ids: string[]) {
  try {
    localStorage.setItem(navFoldedKey, JSON.stringify(ids));
  } catch {
    // A browser that refuses storage keeps the state for this visit only.
  }
}
