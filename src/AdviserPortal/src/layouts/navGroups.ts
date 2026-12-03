import type { LucideIcon } from "lucide-react";
import {
  ArrowLeftRightIcon,
  BanknoteArrowUpIcon,
  BriefcaseIcon,
  CalendarCheckIcon,
  ClipboardListIcon,
  FileChartColumnIcon,
  HandCoinsIcon,
  ImportIcon,
  LandmarkIcon,
  LayoutDashboardIcon,
  ListChecksIcon,
  PackageIcon,
  PackageSearchIcon,
  PencilLineIcon,
  PercentIcon,
  ReceiptIcon,
  RefreshCwIcon,
  ScaleIcon,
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
  canReadLedgerCheck,
} from "@/features/session/roles";

/** The three counts of the nav (Dashboard contract D88, D90, D103). */
export type NavCount = "transfers" | "custodyMovements" | "adjustments";

export type NavItem = {
  to: string;
  label: string;
  icon: LucideIcon;
  visible: (role: string | null | undefined) => boolean;
  /** A count shown beside the label when above 0. */
  count?: NavCount;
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
      { to: "/customers", label: "Customers", icon: UsersIcon, visible: canAccessCustomers },
      { to: "/accounts", label: "Accounts", icon: WalletIcon, visible: canAccessAccounts },
      { to: "/portfolios", label: "Portfolios", icon: BriefcaseIcon, visible: canAccessPortfolios },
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
    id: "ledger",
    label: "Ledger",
    items: [
      { to: "/adjustments", label: "Adjustments", icon: PencilLineIcon, visible: canManageAdjustments, count: "adjustments" },
      { to: "/period-close", label: "Period close", icon: CalendarCheckIcon, visible: canManagePeriodClose },
      { to: "/ledger-check", label: "Ledger check", icon: ListChecksIcon, visible: canReadLedgerCheck },
    ],
  },
  {
    id: "firm-setup",
    label: "Firm setup",
    items: [
      { to: "/fees", label: "Fees", icon: ReceiptIcon, visible: canAccessFees },
      { to: "/interest/rates", label: "Interest rates", icon: PercentIcon, visible: canAccessInterestRates },
      { to: "/advisers", label: "Advisers", icon: UserRoundCogIcon, visible: canAccessAdvisers },
      { to: "/migration-batches", label: "Migration batches", icon: ImportIcon, visible: canManageMigrationBatches },
    ],
  },
];

/** NG2: the groups a role sees, each with the items it sees. A group with no such item is left out. */
export function visibleNavGroups(role: string | null | undefined): NavGroup[] {
  return navGroups
    .map((group) => ({ ...group, items: group.items.filter((item) => item.visible(role)) }))
    .filter((group) => group.items.length > 0);
}
