/**
 * adviser-portal-compliance-officer-accounts CR4: the pages of an account and of what moved on it that a
 * ComplianceOfficer opens, read only, and what each leaves out for the role. The gates of these pages ask the role
 * (point 5), beside the route gates of `app/router.tsx`. `actions` are the names of the buttons and links that are not
 * drawn (CR2); `blocks` are the blocks that are not drawn, whose calls are not sent (CR1).
 */
export type ComplianceOfficerPage = {
  name: string;
  /** The route, with `:id` for the id of its subject. */
  route: string;
  actions: readonly string[];
  blocks: readonly string[];
};

export const complianceOfficerPages: readonly ComplianceOfficerPage[] = [
  {
    name: "The tab Accounts of the customer page",
    route: "/customers/:id/accounts",
    actions: ["New account"],
    blocks: [],
  },
  {
    name: "The tab Bank accounts of the customer page",
    route: "/customers/:id/bank-accounts",
    actions: ["Add bank account", "Remove"],
    blocks: [],
  },
  {
    name: "The tab Overview of the account page",
    route: "/accounts/:id",
    actions: ["Close", "Reopen", "Transfer", "Convert", "Withdraw", "Cash in or out", "Adjust"],
    blocks: ["The notice of a closure", "Open orders", "Adjustments waiting for approval"],
  },
  {
    name: "The tab Holdings of the account page",
    route: "/accounts/:id/holdings",
    actions: ["Close", "Reopen", "Place order", "Transfer securities", "New transaction", "Portfolio settings"],
    blocks: ["The Target column", "The line about a portfolio"],
  },
  {
    // adviser-portal-fund-tax FT32.
    name: "The tax lines of an account, under the tab Holdings",
    route: "/accounts/:id/fund-tax",
    actions: ["Close", "Reopen", "Notices of the customer"],
    blocks: [],
  },
  {
    name: "The tab Activity of the account page",
    route: "/accounts/:id/activity",
    actions: ["Close", "Reopen", "New transaction", "Reverse"],
    blocks: [],
  },
  {
    name: "The tab Valuation of the account page",
    route: "/accounts/:id/valuation",
    actions: ["Close", "Reopen"],
    blocks: [],
  },
  {
    name: "One Transaction",
    route: "/transactions/:id",
    actions: ["Reverse"],
    blocks: ["The trade documents"],
  },
  {
    name: "One withdrawal",
    route: "/withdrawals/:id",
    actions: ["Approve", "Reject", "Cancel withdrawal"],
    blocks: [],
  },
  {
    name: "One transfer of securities",
    route: "/transfers/:id",
    actions: ["Approve", "Reject", "Cancel transfer", "Set aside"],
    blocks: [],
  },
];

/** The tabs of the customer page for the role, in this order (CO1), by their path under `/customers/:id`. */
export const complianceOfficerCustomerTabs = ["due-diligence", "accounts", "bank-accounts"] as const;

/** The tabs of the account page for the role, whatever the custody mode (CO3), by their path under `/accounts/:id`. */
export const complianceOfficerAccountTabs = ["", "holdings", "activity", "valuation"] as const;
