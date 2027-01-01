import { configureStore } from "@reduxjs/toolkit";
import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { Provider } from "react-redux";
import { createMemoryRouter, RouterProvider } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const startEndSession = vi.fn();

vi.mock("@/features/session/session", () => ({
  startEndSession: () => startEndSession(),
}));
import {
  sessionSlice,
  setCurrentUser,
  setTenant,
  type CurrentUser,
} from "@/features/session/sessionSlice";
import { ShellLayout } from "@/layouts/ShellLayout";
import { api } from "@/shared/api/api";
import type { Tenant } from "@/shared/types/tenant";
import { type Handler, adviser, feeUser, json, renderFees, requestsTo, stubBrowser } from "@/test/fees";
import { fundsToAssess, fundsWithHeldPrices, fundsWithOpenErrors, fundsWithOpenQuarters } from "@/test/managedFunds";

const tenant: Tenant = {
  id: "22222222-2222-2222-2222-222222222222",
  name: "North Advisory",
  code: "north-advisory",
  reportingCurrency: "GBP",
  allowedCustodyModes: ["External", "Custodial"],
  clientMoneyCurrencies: [],
  isActive: true,
  rowVersion: "AAAA",
  created: "2026-09-14T00:00:00+00:00",
};

function user(overrides: Partial<CurrentUser> = {}): CurrentUser {
  // compliance-role R22: a TenantAdmin of a Tenant that does not reserve compliance holds the set, as an officer does.
  const role = overrides.role ?? "tenantAdmin";
  return {
    compliancePermissions: role === "tenantAdmin" || role === "complianceOfficer",
    id: "11111111-1111-1111-1111-111111111111",
    name: "Pat Admin",
    email: "pat@north.example",
    role: "tenantAdmin",
    status: "active",
    tenantId: tenant.id,
    tenantCode: tenant.code,
    adviserId: null,
    rowVersion: "AAAA",
    ...overrides,
  };
}

function renderShell(me: CurrentUser, withTenant = true, path = "/") {
  const store = configureStore({
    reducer: {
      session: sessionSlice.reducer,
      [api.reducerPath]: api.reducer,
    },
    middleware: (getDefault) => getDefault().concat(api.middleware),
  });
  store.dispatch(setCurrentUser(me));
  if (withTenant && me.tenantCode) {
    store.dispatch(setTenant(tenant));
  }

  const router = createMemoryRouter(
    [
      {
        element: <ShellLayout />,
        children: [
          { path: "/", element: <p>home</p> },
          { path: "/customers", element: <p>customers</p> },
          { path: "/advisers", element: <p>advisers</p> },
          { path: "/profile", element: <p>profile</p> },
          { path: "/session", element: <p>session probe</p> },
          { path: "*", element: <p>page</p> },
        ],
      },
    ],
    { initialEntries: [path] },
  );

  return render(
    <Provider store={store}>
      <RouterProvider router={router} />
    </Provider>,
  );
}

describe("ShellLayout", () => {
  beforeEach(() => {
    sessionStorage.clear();
    startEndSession.mockReset();
  });

  it("shows the firm Name from by-code and tenantCode as secondary for TenantAdmin", () => {
    renderShell(user());

    expect(screen.getByText("North Advisory")).toBeInTheDocument();
    expect(screen.getByText("north-advisory")).toBeInTheDocument();
    expect(screen.getByText("Pat Admin")).toBeInTheDocument();
    expect(screen.getByText("tenantAdmin")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Dashboard" })).toHaveAttribute("href", "/dashboard");
    expect(screen.getByRole("link", { name: "Accounts" })).toHaveAttribute("href", "/accounts");
    expect(screen.getByRole("link", { name: "Transactions" })).toHaveAttribute("href", "/transactions");
    expect(screen.getByRole("link", { name: "Customers" })).toHaveAttribute("href", "/customers");
    expect(screen.getByRole("link", { name: "Advisers" })).toHaveAttribute("href", "/advisers");
    expect(screen.getByRole("link", { name: "Reports" })).toHaveAttribute("href", "/reports");
    expect(screen.getByRole("link", { name: "Portfolios" })).toHaveAttribute("href", "/portfolios");
    expect(screen.getByRole("link", { name: "Fees" })).toHaveAttribute("href", "/fees");
    expect(screen.queryByRole("link", { name: /session/i })).not.toBeInTheDocument();
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("hides Advisers for an Adviser and still shows Customers", () => {
    renderShell(user({ role: "adviser", name: "Sam Reed" }));

    expect(screen.getByText("North Advisory")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Dashboard" })).toHaveAttribute("href", "/dashboard");
    expect(screen.getByRole("link", { name: "Accounts" })).toHaveAttribute("href", "/accounts");
    expect(screen.getByRole("link", { name: "Transactions" })).toHaveAttribute("href", "/transactions");
    expect(screen.getByRole("link", { name: "Customers" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Reports" })).toHaveAttribute("href", "/reports");
    expect(screen.getByRole("link", { name: "Portfolios" })).toHaveAttribute("href", "/portfolios");
    expect(screen.queryByRole("link", { name: "Advisers" })).not.toBeInTheDocument();
  });

  it("shows no item for the ledger replay records (ledger check LC1)", () => {
    renderShell(user());

    expect(screen.queryByRole("link", { name: /ledger replay/i })).not.toBeInTheDocument();
  });

  it("hides Ledger check for an Adviser (ledger check LC1)", () => {
    renderShell(user({ role: "adviser", name: "Sam Reed" }));

    expect(screen.queryByRole("link", { name: "Ledger check" })).not.toBeInTheDocument();
  });

  it("hides Period close for an Adviser (period close CL1)", () => {
    renderShell(user({ role: "adviser", name: "Sam Reed" }));

    expect(screen.getByRole("link", { name: "Transactions" })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Period close" })).not.toBeInTheDocument();
  });

  it("shows no Platform label and no product links for SystemAdmin", () => {
    renderShell(
      user({
        role: "systemAdmin",
        name: "System Admin",
        tenantId: null,
        tenantCode: null,
      }),
      false,
    );

    expect(screen.queryByText("Platform")).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Profile" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Dashboard" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Customers" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Advisers" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Fees" })).not.toBeInTheDocument();
  });
});

/**
 * adviser-portal-nav-groups "Groups": the one place a test states the order of the nav, for a TenantAdmin who holds the
 * compliance permissions (adviser-portal-due-diligence-screening: the group Compliance).
 */
const adminNav: [string, ...[string, string][]][] = [
  ["Overview", ["Dashboard", "/dashboard"], ["Reports", "/reports"]],
  [
    "Customers and accounts",
    ["Customers", "/customers"],
    ["Accounts", "/accounts"],
    ["Portfolios", "/portfolios"],
    ["Advice records", "/advice-records"],
    ["Advice reviews", "/advice-reviews"],
  ],
  [
    "Compliance",
    ["Screening hits", "/screening-hits"],
    ["Review reasons", "/review-reasons"],
    ["Alerts", "/monitoring-alerts"],
    ["Suspicion records", "/suspicion-records"],
    ["Reliance arrangements", "/reliance-arrangements"],
  ],
  [
    "Trading",
    ["Orders", "/orders"],
    ["Rebalances", "/rebalances"],
    ["Trade settlements", "/trade-settlements"],
    ["Transactions", "/transactions"],
  ],
  [
    "Cash and bank",
    ["Bank receipts", "/statement-lines"],
    ["Bank reconciliation", "/bank-reconciliations"],
    ["Withdrawals", "/withdrawals"],
    ["Bank account checks", "/nominated-bank-accounts"],
  ],
  [
    "Custody",
    ["Custody movements", "/custody-movements"],
    ["Custodian reconciliation", "/custodian-reconciliations"],
    ["Transfers", "/transfers"],
    ["Corporate actions", "/corporate-actions"],
  ],
  // adviser-portal-managed-funds FU1; adviser-portal-fund-dealing UD12; adviser-portal-fund-income FI1; adviser-portal-fund-update UP1; adviser-portal-fund-limits FL1.
  ["Managed funds", ["Funds", "/managed-funds"], ["Unit dealing", "/dealing-instructions"], ["Fund tax", "/fund-tax"], ["Fund updates", "/fund-updates"], ["Fund limits", "/fund-limits"]],
  ["Ledger", ["Adjustments", "/adjustments"], ["Period close", "/period-close"], ["Ledger check", "/ledger-check"]],
  [
    "Firm setup",
    ["Fees", "/fees"],
    ["Interest", "/interest/rates"],
    ["Advisers", "/advisers"],
    ["Disclosure statement", "/disclosure-statement"],
    ["Migration batches", "/migration-batches"],
  ],
];

/**
 * A TenantAdmin of a Tenant that reserves compliance sees no Screening hits, Alerts or Suspicion records, and Review reasons
 * and Reliance arrangements, which are for the role (adviser-portal-due-diligence-review RV1; reliance RL1).
 */
const reservedAdminNav = adminNav.map((group) =>
  group[0] === "Compliance"
    ? (["Compliance", ["Review reasons", "/review-reasons"], ["Reliance arrangements", "/reliance-arrangements"]] as (typeof adminNav)[number])
    : group,
);

const adviserNav: [string, ...[string, string][]][] = [
  ["Overview", ["Dashboard", "/dashboard"], ["Reports", "/reports"]],
  [
    "Customers and accounts",
    ["Customers", "/customers"],
    ["Accounts", "/accounts"],
    ["Portfolios", "/portfolios"],
    ["Advice records", "/advice-records"],
    ["Advice reviews", "/advice-reviews"],
  ],
  ["Compliance", ["Review reasons", "/review-reasons"], ["Reliance arrangements", "/reliance-arrangements"]],
  ["Trading", ["Orders", "/orders"], ["Rebalances", "/rebalances"], ["Transactions", "/transactions"]],
  ["Cash and bank", ["Withdrawals", "/withdrawals"]],
  ["Custody", ["Transfers", "/transfers"], ["Corporate actions", "/corporate-actions"]],
  // adviser-portal-fund-dealing UD12: an Adviser has no Funds. adviser-portal-fund-update UP1: and reads the released fund updates.
  ["Managed funds", ["Unit dealing", "/dealing-instructions"], ["Fund updates", "/fund-updates"]],
  ["Firm setup", ["Fees", "/fees"], ["Interest", "/interest/rates"], ["Disclosure statement", "/disclosure-statement"]],
];

/** Each nav group in document order: its label, then the label and the route of each of its links. */
function shownNav() {
  return screen
    .queryAllByRole("group")
    .map((group) => [
      group.getAttribute("aria-label"),
      ...within(group)
        .queryAllByRole("link")
        .map((link) => [link.textContent, link.getAttribute("href")]),
    ]);
}

const foldedKey = "adviser-portal-nav-folded";
const adminNavIds = ["overview", "customers", "compliance", "trading", "cash-and-bank", "custody", "managed-funds", "ledger", "firm-setup"];

/** The label of a nav group, which folds and opens it. */
function groupLabel(name: string | RegExp) {
  return screen.queryByRole("button", { name });
}

function linksOf(group: string) {
  return shownNav()
    .find(([label]) => label === group)
    ?.slice(1)
    .map((link) => link?.[0]);
}

function keptFolded() {
  return JSON.parse(localStorage.getItem(foldedKey) ?? "[]");
}

describe("ShellLayout nav groups (adviser-portal-nav-groups)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();
  });

  it("shows a TenantAdmin the nine groups and their 37 items in the order of the spec (NG1; managed funds FU1, UD12; fund income FI1; fund update UP1; fund limits FL1; CL1, LC1, F1; advice review AR32; disclosure DS1; screening SC1; review RV1; account monitoring AM1; reliance RL1)", () => {
    renderShell(user({ compliancePermissions: true }));

    expect(shownNav()).toEqual(adminNav);
    expect(adminNav).toHaveLength(9);
    expect(adminNav.flatMap(([, ...items]) => items)).toHaveLength(37);
    expect(screen.queryByText("Navigate")).not.toBeInTheDocument();
    for (const label of adminNav.map(([group]) => group)) {
      expect(screen.getByText(label)).toBeInTheDocument();
    }
    for (const group of screen.getAllByRole("group")) {
      for (const link of within(group).getAllByRole("link")) {
        expect(link.querySelector("svg")).not.toBeNull();
      }
    }
  });

  it("shows a TenantAdmin of a Tenant that reserves compliance nine groups and 34 items, and Compliance with Review reasons and Reliance arrangements only (NG2; screening SC1; review RV1; reliance RL1)", () => {
    renderShell(user({ compliancePermissions: false }));

    expect(shownNav()).toEqual(reservedAdminNav);
    expect(reservedAdminNav.flatMap(([, ...items]) => items)).toHaveLength(34);
    expect(screen.queryByRole("link", { name: /^Screening hits/ })).not.toBeInTheDocument();
  });

  it("shows an Adviser eight groups and 20 items, Compliance with Review reasons and Reliance arrangements only, no Funds under Managed funds and no Ledger (NG2; F1; managed funds FU1; review RV1; reliance RL1; disclosure DS1)", () => {
    renderShell(user({ role: "adviser", name: "Sam Reed" }));

    expect(shownNav()).toEqual(adviserNav);
    expect(adviserNav).toHaveLength(8);
    expect(adviserNav.flatMap(([, ...items]) => items)).toHaveLength(20);
    expect(screen.queryByText("Ledger")).not.toBeInTheDocument();
  });

  it("shows a ComplianceOfficer five groups with Reports, Customers, Advice records, Advice reviews, Screening hits, Review reasons, Alerts, Suspicion records, Reliance arrangements, Funds, Unit dealing, Fund tax, Fund updates, Fund limits and Disclosure statement (NG2; managed funds FU1; fund income FI1; fund update UP1; fund limits FL1; compliance-role R23; screening SC1; review RV1; account monitoring AM1; reliance RL1; disclosure DS1)", () => {
    renderShell(user({ role: "complianceOfficer", name: "Morgan Reid", compliancePermissions: true }));

    expect(shownNav()).toEqual([
      ["Overview", ["Reports", "/reports"]],
      ["Customers and accounts", ["Customers", "/customers"], ["Advice records", "/advice-records"], ["Advice reviews", "/advice-reviews"]],
      [
        "Compliance",
        ["Screening hits", "/screening-hits"],
        ["Review reasons", "/review-reasons"],
        ["Alerts", "/monitoring-alerts"],
        ["Suspicion records", "/suspicion-records"],
        ["Reliance arrangements", "/reliance-arrangements"],
      ],
      ["Managed funds", ["Funds", "/managed-funds"], ["Unit dealing", "/dealing-instructions"], ["Fund tax", "/fund-tax"], ["Fund updates", "/fund-updates"], ["Fund limits", "/fund-limits"]],
      ["Firm setup", ["Disclosure statement", "/disclosure-statement"]],
    ]);
  });

  it("shows a leftover session of another role no group and no item (NG2)", () => {
    renderShell(user({ role: "systemAdmin", name: "System Admin", tenantId: null, tenantCode: null }), false);

    expect(shownNav()).toEqual([]);
    expect(screen.queryAllByRole("link")).toEqual([]);
  });

  it("folds and opens a group from its label (NG3)", () => {
    renderShell(user());

    expect(groupLabel("Trading")).toHaveAttribute("aria-expanded", "true");
    expect(linksOf("Trading")).toEqual(["Orders", "Rebalances", "Trade settlements", "Transactions"]);

    fireEvent.click(groupLabel("Trading")!);

    expect(groupLabel("Trading")).toHaveAttribute("aria-expanded", "false");
    expect(linksOf("Trading")).toEqual([]);
    expect(screen.queryByRole("link", { name: "Orders" })).not.toBeInTheDocument();
    expect(linksOf("Custody")).toHaveLength(4);

    fireEvent.click(groupLabel("Trading")!);

    expect(groupLabel("Trading")).toHaveAttribute("aria-expanded", "true");
    expect(linksOf("Trading")).toEqual(["Orders", "Rebalances", "Trade settlements", "Transactions"]);
  });

  it("names the list a label controls (NG3)", () => {
    renderShell(user());

    const label = groupLabel("Trading");
    const list = document.getElementById(label?.getAttribute("aria-controls") ?? "");
    expect(list).not.toBeNull();
    expect(within(list!).getByRole("link", { name: "Orders" })).toBeInTheDocument();
  });

  it("opens every group when nothing is kept (NG4)", () => {
    renderShell(user());

    expect(adminNav.map(([group]) => groupLabel(group)?.getAttribute("aria-expanded"))).toEqual(
      adminNav.map(() => "true"),
    );
    expect(localStorage.getItem(foldedKey)).toBeNull();
  });

  it("keeps the folded groups in the browser (NG4)", () => {
    const first = renderShell(user());

    expect(groupLabel("Trading")).toHaveAttribute("aria-expanded", "true");
    fireEvent.click(groupLabel("Trading")!);
    fireEvent.click(groupLabel("Custody")!);
    expect(keptFolded()).toEqual(["trading", "custody"]);

    fireEvent.click(groupLabel("Trading")!);
    expect(keptFolded()).toEqual(["custody"]);

    first.unmount();
    renderShell(user());

    expect(groupLabel("Custody")).toHaveAttribute("aria-expanded", "false");
    expect(linksOf("Custody")).toEqual([]);
    expect(groupLabel("Trading")).toHaveAttribute("aria-expanded", "true");
    expect(linksOf("Trading")).toHaveLength(4);
  });

  it.each([
    ["text that is not JSON", "trading"],
    ["JSON that is not a list", '{"trading":true}'],
    ["a list of things that are not ids", "[1, null, {}]"],
  ])("ignores a kept value that cannot be read: %s (NG4)", (_case, value) => {
    localStorage.setItem(foldedKey, value);
    renderShell(user());

    expect(shownNav()).toEqual(adminNav);
    expect(groupLabel("Trading")).toHaveAttribute("aria-expanded", "true");
  });

  it("ignores a kept id that is no group, and folds the ones that are (NG4)", () => {
    localStorage.setItem(foldedKey, JSON.stringify(["period-end", "ledger"]));
    renderShell(user());

    expect(linksOf("Ledger")).toEqual([]);
    expect(shownNav().filter(([, ...links]) => links.length === 0).map(([label]) => label)).toEqual(["Ledger"]);
  });

  it("keeps the group of the current page open whatever is kept, and does not fold it from its label (NG5)", () => {
    localStorage.setItem(foldedKey, JSON.stringify(["trading", "custody"]));
    renderShell(user(), true, "/orders");

    expect(groupLabel("Trading")).toHaveAttribute("aria-expanded", "true");
    expect(groupLabel("Trading")).toHaveAttribute("aria-disabled", "true");
    expect(linksOf("Trading")).toHaveLength(4);
    expect(groupLabel("Custody")).toHaveAttribute("aria-expanded", "false");
    expect(groupLabel("Custody")).not.toHaveAttribute("aria-disabled");
    expect(groupLabel("Overview")).not.toHaveAttribute("aria-disabled");

    fireEvent.click(groupLabel("Trading")!);

    expect(groupLabel("Trading")).toHaveAttribute("aria-expanded", "true");
    expect(linksOf("Trading")).toHaveLength(4);
    expect(keptFolded()).toEqual(["trading", "custody"]);
  });

  it("does not fold the group of the current page that is not kept as folded (NG5)", () => {
    renderShell(user(), true, "/customers");

    expect(groupLabel("Customers and accounts")).toHaveAttribute("aria-disabled", "true");
    fireEvent.click(groupLabel("Customers and accounts")!);

    expect(linksOf("Customers and accounts")).toHaveLength(5);
    expect(keptFolded()).toEqual([]);
  });

  it("folds a group that is kept as folded again when the user goes to a page of another group (NG5)", () => {
    localStorage.setItem(foldedKey, JSON.stringify(["trading"]));
    renderShell(user(), true, "/orders");
    expect(linksOf("Trading")).toHaveLength(4);

    fireEvent.click(screen.getByRole("link", { name: "Customers" }));

    expect(screen.getByText("customers")).toBeInTheDocument();
    expect(groupLabel("Trading")).toHaveAttribute("aria-expanded", "false");
    expect(groupLabel("Trading")).not.toHaveAttribute("aria-disabled");
    expect(linksOf("Trading")).toEqual([]);
    expect(groupLabel("Customers and accounts")).toHaveAttribute("aria-disabled", "true");
    expect(keptFolded()).toEqual(["trading"]);
  });

  it.each([
    ["/dashboard", "Dashboard"],
    ["/accounts/aaaa/orders/new", "Accounts"],
    ["/interest/rates", "Interest"],
    ["/interest/rates/new", "Interest"],
    ["/interest/runs", "Interest"],
    ["/interest/runs/aaaa", "Interest"],
    ["/ledger-check", "Ledger check"],
    ["/ledger-replays", "Ledger check"],
    ["/ledger-replays/aaaa", "Ledger check"],
    // adviser-portal-fund-income FI2: the tax of a fund is the page of Fund tax, and every other path of a fund that of Funds.
    ["/fund-tax", "Fund tax"],
    ["/managed-funds/f0f0/tax", "Fund tax"],
    ["/managed-funds/f0f0/tax/settings/new", "Fund tax"],
    ["/managed-funds/f0f0/tax/income/2027-10-01", "Fund tax"],
    // adviser-portal-fund-tax FT1.
    ["/managed-funds/f0f0/tax/attributions/2027-12-31", "Fund tax"],
    ["/managed-funds/f0f0/tax/quarters/q1q1/record-payment", "Fund tax"],
    ["/managed-funds/f0f0/tax/unit-holders", "Fund tax"],
    // adviser-portal-fund-tax-statements TS1.
    ["/managed-funds/f0f0/tax/years", "Fund tax"],
    ["/managed-funds/f0f0/tax/years/2028", "Fund tax"],
    // adviser-portal-fund-update UP2.
    ["/fund-updates", "Fund updates"],
    ["/fund-updates/f0f0", "Fund updates"],
    ["/managed-funds/f0f0/fund-updates", "Fund updates"],
    ["/managed-funds/f0f0/fund-updates/2028-03-31", "Fund updates"],
    ["/managed-funds/f0f0/fund-updates/returns", "Fund updates"],
    ["/managed-funds/f0f0/fund-updates/target-mix/m1m1/edit", "Fund updates"],
    // adviser-portal-fund-limits FL1.
    ["/fund-limits", "Fund limits"],
    ["/managed-funds/f0f0/limits", "Fund limits"],
    ["/managed-funds/f0f0/limits/breaches/b1b1/assess", "Fund limits"],
    ["/managed-funds/f0f0/limits/checks/2028-05-08", "Fund limits"],
    ["/managed-funds/f0f0/limits/pie-requirements", "Fund limits"],
    ["/managed-funds", "Funds"],
    ["/managed-funds/new", "Funds"],
    ["/managed-funds/f0f0", "Funds"],
    ["/managed-funds/f0f0/taxes", "Funds"],
    ["/managed-funds/f0f0/valuations/2026-12-23", "Funds"],
  ])("marks one current item on %s: %s (NG6)", (path, label) => {
    renderShell(user(), true, path);

    const current = screen.getAllByRole("link").filter((link) => link.getAttribute("aria-current") === "page");
    expect(current.map((link) => link.textContent)).toEqual([label]);
  });

  it("opens the group of a page that is reached from another item (NG6)", () => {
    localStorage.setItem(foldedKey, JSON.stringify(["ledger", "firm-setup"]));
    renderShell(user(), true, "/ledger-replays/aaaa");

    expect(linksOf("Ledger")).toEqual(["Adjustments", "Period close", "Ledger check"]);
    expect(groupLabel("Ledger")).toHaveAttribute("aria-disabled", "true");
    expect(linksOf("Firm setup")).toEqual([]);
  });

  it.each(["/profile", "/forbidden", "/session"])("marks no current item and opens no group on %s (NG6)", (path) => {
    localStorage.setItem(foldedKey, JSON.stringify(adminNavIds));
    renderShell(user(), true, path);

    expect(adminNav.map(([group]) => groupLabel(group)?.getAttribute("aria-expanded"))).toEqual(
      adminNav.map(() => "false"),
    );
    expect(adminNav.map(([group]) => groupLabel(group)?.getAttribute("aria-disabled"))).toEqual(adminNav.map(() => null));
    const inGroups = screen.getAllByRole("group").flatMap((group) => within(group).queryAllByRole("link"));
    expect(inGroups).toEqual([]);
  });
});

describe("ShellLayout nav counts (adviser-portal-nav-groups NG7)", () => {
  beforeEach(() => {
    stubBrowser("/reports");
    localStorage.clear();
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  const shell = [{ path: "*", element: <ShellLayout /> }];

  /** Answers the nine list calls of the shell, eight with a total count each and the funds with those of a held price (managed funds FU2; DD24; the screening, review, monitoring and advice review pages). */
  function serve(counts: {
    transfers: number;
    movements: number;
    adjustments: number;
    customers?: number;
    hits?: number;
    reasons?: number;
    alerts?: number;
    adviceReasons?: number;
    heldPrices?: number;
  }) {
    const totals: Record<string, number> = {
      "/api/in-kind-transfers": counts.transfers,
      "/api/custody-movements": counts.movements,
      "/api/adjustment-requests": counts.adjustments,
      "/api/users/customers": counts.customers ?? 0,
      "/api/screening-hits": counts.hits ?? 0,
      "/api/review-reasons": counts.reasons ?? 0,
      "/api/monitoring-alerts": counts.alerts ?? 0,
      "/api/advice-review-reasons": counts.adviceReasons ?? 0,
    };
    return (request: Request) => {
      if (new URL(request.url).pathname === "/api/managed-funds") {
        return json(fundsWithHeldPrices(counts.heldPrices ?? 0));
      }
      const total = totals[new URL(request.url).pathname];
      return total === undefined ? undefined : json({ items: [], page: 1, pageSize: 1, totalCount: total });
    };
  }

  function countIn(element: HTMLElement | null) {
    return element?.querySelector('[data-slot="badge"]')?.textContent ?? null;
  }

  it("shows the count of each item, and on a folded group the sum of its counts (NG7)", async () => {
    const { requests } = renderFees(feeUser(), shell, "/reports", serve({ transfers: 2, movements: 3, adjustments: 4 }));

    await waitFor(() => expect(countIn(screen.getByRole("link", { name: /^Transfers/ }))).toBe("2"));
    await waitFor(() => expect(countIn(screen.getByRole("link", { name: /^Custody movements/ }))).toBe("3"));
    await waitFor(() => expect(countIn(screen.getByRole("link", { name: /^Adjustments/ }))).toBe("4"));
    // An open group shows no count on its label.
    expect(adminNav.map(([group]) => countIn(groupLabel(group)))).toEqual(adminNav.map(() => null));

    fireEvent.click(groupLabel("Custody")!);
    fireEvent.click(groupLabel("Ledger")!);

    expect(countIn(groupLabel(/^Custody/))).toBe("5");
    expect(groupLabel(/^Custody/)!.querySelector('[data-slot="badge"]')).toHaveClass("bg-count", "text-count-foreground");
    expect(countIn(groupLabel(/^Ledger/))).toBe("4");
    expect(countIn(groupLabel("Trading"))).toBeNull();

    fireEvent.click(groupLabel(/^Custody/)!);
    expect(countIn(groupLabel("Custody"))).toBeNull();

    // The same nine calls and no other.
    expect(requestsTo(requests, "GET", "/in-kind-transfers")).toHaveLength(1);
    expect(requestsTo(requests, "GET", "/custody-movements")).toHaveLength(1);
    expect(requestsTo(requests, "GET", "/adjustment-requests")).toHaveLength(1);
    expect(requestsTo(requests, "GET", "/users/customers")).toHaveLength(1);
    expect(requestsTo(requests, "GET", "/screening-hits")).toHaveLength(1);
    expect(requestsTo(requests, "GET", "/review-reasons")).toHaveLength(1);
    expect(requestsTo(requests, "GET", "/monitoring-alerts")).toHaveLength(1);
    expect(requestsTo(requests, "GET", "/advice-review-reasons")).toHaveLength(1);
    expect(requestsTo(requests, "GET", "/managed-funds")).toHaveLength(1);
    expect(requests).toHaveLength(9);
  });

  // adviser-portal-fund-tax FT24.
  const withOpenQuarters: Handler = (request) =>
    new URL(request.url).pathname === "/api/managed-funds"
      ? json(fundsWithOpenQuarters(2, 0, 3))
      : serve({ transfers: 0, movements: 0, adjustments: 0 })(request);

  it("shows a TenantAdmin the open fund tax quarters of the funds on Fund tax, and in the sum of its folded group, from the one call of the funds (fund tax FT24)", async () => {
    const { requests } = renderFees(feeUser(), shell, "/reports", withOpenQuarters);

    await waitFor(() => expect(countIn(screen.getByRole("link", { name: /^Fund tax/ }))).toBe("5"));
    expect(countIn(screen.getByRole("link", { name: /^Funds/ }))).toBe("1");
    expect(requestsTo(requests, "GET", "/managed-funds")).toHaveLength(1);
    expect(requests).toHaveLength(9);
    fireEvent.click(groupLabel("Managed funds")!);
    expect(countIn(groupLabel(/^Managed funds/))).toBe("6");
  });

  it("shows a ComplianceOfficer no count on Fund tax (fund tax FT24)", async () => {
    const { requests } = renderFees(feeUser({ role: "complianceOfficer", compliancePermissions: true }), shell, "/reports", withOpenQuarters);

    await waitFor(() => expect(requestsTo(requests, "GET", "/screening-hits")).toHaveLength(1));
    expect(countIn(screen.getByRole("link", { name: /^Fund tax/ }))).toBeNull();
    expect(requestsTo(requests, "GET", "/managed-funds")).toHaveLength(0);
  });

  // adviser-portal-fund-limits FL2.
  const withBreachesToAssess: Handler = (request) =>
    new URL(request.url).pathname === "/api/managed-funds"
      ? json(fundsToAssess(2, 0, 5))
      : serve({ transfers: 0, movements: 0, adjustments: 0 })(request);

  it("shows a TenantAdmin the limit breaches that nobody assessed on Fund limits, and in the sum of its folded group, from the one call of the funds (fund limits FL2)", async () => {
    const { requests } = renderFees(feeUser(), shell, "/reports", withBreachesToAssess);

    await waitFor(() => expect(countIn(screen.getByRole("link", { name: /^Fund limits/ }))).toBe("7"));
    expect(requestsTo(requests, "GET", "/managed-funds")).toHaveLength(1);
    expect(requests).toHaveLength(9);
    fireEvent.click(groupLabel("Managed funds")!);
    expect(countIn(groupLabel(/^Managed funds/))).toBe("7");
  });

  it("shows no count on Fund limits with every breach assessed, and a ComplianceOfficer none at all (fund limits FL2)", async () => {
    const { requests, unmount } = renderFees(feeUser(), shell, "/reports", (request) =>
      new URL(request.url).pathname === "/api/managed-funds" ? json(fundsToAssess(0)) : serve({ transfers: 3, movements: 0, adjustments: 0 })(request));
    await waitFor(() => expect(countIn(screen.getByRole("link", { name: /^Transfers/ }))).toBe("3"));
    await waitFor(() => expect(requestsTo(requests, "GET", "/managed-funds")).toHaveLength(1));
    expect(countIn(screen.getByRole("link", { name: /^Fund limits/ }))).toBeNull();
    unmount();

    const officer = renderFees(feeUser({ role: "complianceOfficer", compliancePermissions: true }), shell, "/reports", withBreachesToAssess);
    await waitFor(() => expect(requestsTo(officer.requests, "GET", "/screening-hits")).toHaveLength(1));
    expect(countIn(screen.getByRole("link", { name: /^Fund limits/ }))).toBeNull();
    expect(requestsTo(officer.requests, "GET", "/managed-funds")).toHaveLength(0);
  });

  it("shows a TenantAdmin the Open funds with a held price on Funds, and on its folded group (managed funds FU2)", async () => {
    const { requests } = renderFees(feeUser(), shell, "/reports", serve({ transfers: 0, movements: 0, adjustments: 0, heldPrices: 2 }));

    await waitFor(() => expect(countIn(screen.getByRole("link", { name: /^Funds/ }))).toBe("2"));
    const params = new URL(requestsTo(requests, "GET", "/managed-funds")[0].url).searchParams;
    expect(Object.fromEntries(params)).toEqual({ enabledOnly: "true", pageSize: "100" });
    fireEvent.click(groupLabel("Managed funds")!);
    expect(countIn(groupLabel(/^Managed funds/))).toBe("2");
  });

  it("shows the open pricing errors on no item and in no folded group (pricing errors PE27)", async () => {
    const { requests } = renderFees(feeUser(), shell, "/reports", (request) =>
      new URL(request.url).pathname === "/api/managed-funds"
        ? json(fundsWithOpenErrors(2, 3))
        : serve({ transfers: 2, movements: 0, adjustments: 0 })(request));

    await waitFor(() => expect(countIn(screen.getByRole("link", { name: /^Transfers/ }))).toBe("2"));
    await waitFor(() => expect(requestsTo(requests, "GET", "/managed-funds")).toHaveLength(1));
    expect(countIn(screen.getByRole("link", { name: /^Funds/ }))).toBeNull();
    fireEvent.click(groupLabel("Managed funds")!);
    expect(countIn(groupLabel(/^Managed funds/))).toBeNull();
  });

  it.each([
    ["a ComplianceOfficer", feeUser({ role: "complianceOfficer", name: "Morgan Reid" }), 1],
    ["an Adviser", adviser(), 0],
  ])("sends no call under /managed-funds for %s, who has no count (managed funds FU1, FU2)", async (_who, me, items) => {
    const { requests } = renderFees(me, shell, "/reports", serve({ transfers: 0, movements: 0, adjustments: 0, heldPrices: 2, reasons: 4 }));

    await waitFor(() => expect(countIn(screen.getByRole("link", { name: /^Review reasons/ }))).toBe("4"));
    expect(screen.queryAllByRole("link", { name: /^Funds/ }).map(countIn)).toEqual(Array.from({ length: items }, () => null));
    expect(requestsTo(requests, "GET", "/managed-funds")).toHaveLength(0);
  });

  it("shows a holder of the compliance permissions the hits to decide on Screening hits, and on its folded group (screening SC2)", async () => {
    const { requests } = renderFees(feeUser(), shell, "/reports", serve({ transfers: 0, movements: 0, adjustments: 0, hits: 6 }));

    await waitFor(() => expect(countIn(screen.getByRole("link", { name: /^Screening hits/ }))).toBe("6"));
    const params = new URL(requestsTo(requests, "GET", "/screening-hits")[0].url).searchParams;
    expect(params.get("status")).toBe("Open,NotAMatchProposed");
    expect(params.get("pageSize")).toBe("1");
    fireEvent.click(groupLabel("Compliance")!);
    expect(countIn(groupLabel(/^Compliance/))).toBe("6");
  });

  it("shows a ComplianceOfficer the hits to decide (screening SC2)", async () => {
    renderFees(
      feeUser({ role: "complianceOfficer", name: "Morgan Reid" }),
      shell,
      "/reports",
      serve({ transfers: 0, movements: 0, adjustments: 0, hits: 2 }),
    );

    await waitFor(() => expect(countIn(screen.getByRole("link", { name: /^Screening hits/ }))).toBe("2"));
  });

  it("shows a TenantAdmin the records waiting for a decision on Customers, and on its folded group (DD24)", async () => {
    const { requests } = renderFees(feeUser(), shell, "/reports", serve({ transfers: 0, movements: 0, adjustments: 0, customers: 5 }));

    await waitFor(() => expect(countIn(screen.getByRole("link", { name: /^Customers/ }))).toBe("5"));
    const params = new URL(requestsTo(requests, "GET", "/users/customers")[0].url).searchParams;
    expect(params.get("dueDiligenceSubmissionStatus")).toBe("Submitted");
    expect(params.get("pageSize")).toBe("1");
    fireEvent.click(groupLabel("Customers and accounts")!);
    expect(countIn(groupLabel(/^Customers and accounts/))).toBe("5");
  });

  it("shows a ComplianceOfficer the records waiting for a decision on Customers (DD24; compliance-role R24)", async () => {
    const { requests } = renderFees(
      feeUser({ role: "complianceOfficer", name: "Morgan Reid" }),
      shell,
      "/reports",
      serve({ transfers: 0, movements: 0, adjustments: 0, customers: 3 }),
    );

    await waitFor(() => expect(countIn(screen.getByRole("link", { name: /^Customers/ }))).toBe("3"));
    expect(requestsTo(requests, "GET", "/in-kind-transfers")).toHaveLength(0);
  });

  it("shows a TenantAdmin without the compliance permissions no count on Customers and sends no such call (DD24)", async () => {
    const { requests } = renderFees(
      feeUser({ compliancePermissions: false }),
      shell,
      "/reports",
      serve({ transfers: 0, movements: 0, adjustments: 0, customers: 5 }),
    );

    await waitFor(() => expect(requests).toHaveLength(6));
    expect(requestsTo(requests, "GET", "/users/customers")).toHaveLength(0);
    expect(requestsTo(requests, "GET", "/screening-hits")).toHaveLength(0);
    expect(requestsTo(requests, "GET", "/monitoring-alerts")).toHaveLength(0);
  });

  it("shows the sum on a group that is kept as folded (NG7)", async () => {
    localStorage.setItem(foldedKey, JSON.stringify(["custody"]));
    renderFees(feeUser(), shell, "/reports", serve({ transfers: 0, movements: 7, adjustments: 0 }));

    await waitFor(() => expect(countIn(groupLabel(/^Custody/))).toBe("7"));
  });

  it("shows no count on a folded group whose sum is 0 (NG7)", async () => {
    localStorage.setItem(foldedKey, JSON.stringify(["custody"]));
    const { requests } = renderFees(feeUser(), shell, "/reports", serve({ transfers: 0, movements: 0, adjustments: 6 }));

    await waitFor(() => expect(countIn(screen.getByRole("link", { name: /^Adjustments/ }))).toBe("6"));
    await waitFor(() => expect(requests).toHaveLength(9));
    expect(groupLabel("Custody")).toHaveAttribute("aria-expanded", "false");
    expect(countIn(groupLabel("Custody"))).toBeNull();
  });

  it("shows an Adviser no count on any item or group but Review reasons and Advice reviews, and sends those two calls (NG7; review RV2; advice review AR32)", async () => {
    localStorage.setItem(foldedKey, JSON.stringify(["custody"]));
    const { requests } = renderFees(adviser(), shell, "/reports", serve({ transfers: 2, movements: 3, adjustments: 4 }));

    expect(await screen.findByRole("link", { name: "Reports" })).toBeInTheDocument();
    await waitFor(() => expect(requests).toHaveLength(2));
    expect(requestsTo(requests, "GET", "/review-reasons")).toHaveLength(1);
    expect(requestsTo(requests, "GET", "/advice-review-reasons")).toHaveLength(1);
    expect(groupLabel("Custody")).toHaveAttribute("aria-expanded", "false");
    expect(document.querySelectorAll('[data-slot="sidebar-group"] [data-slot="badge"]')).toHaveLength(0);
  });

  it.each([
    ["a TenantAdmin", feeUser()],
    ["a TenantAdmin of a Tenant that reserves compliance", feeUser({ compliancePermissions: false })],
    ["an Adviser", feeUser({ role: "adviser", name: "Sam Reed" })],
    ["a ComplianceOfficer", feeUser({ role: "complianceOfficer", name: "Morgan Reid" })],
  ])("shows %s the open review reasons on Review reasons, and on its folded group (review RV2)", async (_who, me) => {
    const { requests } = renderFees(me, shell, "/reports", serve({ transfers: 0, movements: 0, adjustments: 0, reasons: 4 }));

    await waitFor(() => expect(countIn(screen.getByRole("link", { name: /^Review reasons/ }))).toBe("4"));
    const params = new URL(requestsTo(requests, "GET", "/review-reasons")[0].url).searchParams;
    expect(params.get("status")).toBe("Open");
    expect(params.get("pageSize")).toBe("1");
    fireEvent.click(groupLabel("Compliance")!);
    expect(countIn(groupLabel(/^Compliance/))).toBe("4");
  });

  it.each([
    ["a TenantAdmin", feeUser()],
    ["a TenantAdmin of a Tenant that reserves compliance", feeUser({ compliancePermissions: false })],
    ["an Adviser", feeUser({ role: "adviser", name: "Sam Reed" })],
    ["a ComplianceOfficer", feeUser({ role: "complianceOfficer", name: "Morgan Reid" })],
  ])("shows %s the open advice review reasons on Advice reviews, and on its folded group (advice records AR32)", async (_who, me) => {
    const { requests } = renderFees(me, shell, "/reports", serve({ transfers: 0, movements: 0, adjustments: 0, adviceReasons: 3 }));

    await waitFor(() => expect(countIn(screen.getByRole("link", { name: /^Advice reviews/ }))).toBe("3"));
    const params = new URL(requestsTo(requests, "GET", "/advice-review-reasons")[0].url).searchParams;
    expect([params.get("status"), params.get("pageSize")]).toEqual(["Open", "1"]);
    fireEvent.click(groupLabel("Customers and accounts")!);
    expect(countIn(groupLabel(/^Customers and accounts/))).toBe("3");
  });
});

describe("ShellLayout the count of alerts (adviser-portal-account-monitoring AM2)", () => {
  beforeEach(() => {
    stubBrowser("/reports");
    localStorage.clear();
  });

  const shell = [{ path: "*", element: <ShellLayout /> }];

  function countIn(element: HTMLElement | null) {
    return element?.querySelector('[data-slot="badge"]')?.textContent ?? null;
  }

  function serve(alerts: number) {
    return (request: Request) => {
      const path = new URL(request.url).pathname;
      return path.startsWith("/api/") && path !== "/api/users/me"
        ? json({ items: [], page: 1, pageSize: 1, totalCount: path === "/api/monitoring-alerts" ? alerts : 0 })
        : undefined;
    };
  }

  it.each([
    ["a TenantAdmin", feeUser()],
    ["a ComplianceOfficer", feeUser({ role: "complianceOfficer", name: "Morgan Reid" })],
  ])("shows %s the open alerts on Alerts and on its folded group, and no count on Suspicion records", async (_who, me) => {
    const { requests } = renderFees(me, shell, "/reports", serve(3));

    await waitFor(() => expect(countIn(screen.getByRole("link", { name: /^Alerts/ }))).toBe("3"));
    const params = new URL(requestsTo(requests, "GET", "/monitoring-alerts")[0].url).searchParams;
    expect(params.get("status")).toBe("Open");
    expect(params.get("pageSize")).toBe("1");
    expect(countIn(screen.getByRole("link", { name: "Suspicion records" }))).toBeNull();
    expect(requestsTo(requests, "GET", "/suspicion-records")).toHaveLength(0);
    fireEvent.click(groupLabel("Compliance")!);
    expect(countIn(groupLabel(/^Compliance/))).toBe("3");
  });

  it.each([
    ["a TenantAdmin", feeUser()],
    ["an Adviser", feeUser({ role: "adviser", name: "Sam Reed" })],
    ["a ComplianceOfficer", feeUser({ role: "complianceOfficer", name: "Morgan Reid" })],
  ])("shows %s Reliance arrangements with no count, and reads no arrangement for the nav (adviser-portal-due-diligence-reliance RL1)", async (_who, me) => {
    const { requests } = renderFees(me, shell, "/reports", serve(0));

    const link = await screen.findByRole("link", { name: "Reliance arrangements" });
    expect(link).toHaveAttribute("href", "/reliance-arrangements");
    expect(countIn(link)).toBeNull();
    expect(requestsTo(requests, "GET", "/reliance-arrangements")).toHaveLength(0);
  });

  it.each([
    ["an Adviser", feeUser({ role: "adviser", name: "Sam Reed" })],
    ["a TenantAdmin of a Tenant that reserves compliance", feeUser({ compliancePermissions: false })],
  ])("shows %s neither item, and sends no call of them", async (_who, me) => {
    const { requests } = renderFees(me, shell, "/reports", serve(3));

    expect(await screen.findByRole("link", { name: /^Review reasons/ })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /^Alerts/ })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Suspicion records" })).not.toBeInTheDocument();
    expect(requestsTo(requests, "GET", "/monitoring-alerts")).toHaveLength(0);
  });
});

describe("ShellLayout icon rail (adviser-portal-nav-groups NG8)", () => {
  beforeEach(() => {
    stubBrowser("/reports");
    localStorage.clear();
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  const shell = [{ path: "*", element: <ShellLayout /> }];

  function serve(request: Request) {
    const lists = ["/api/in-kind-transfers", "/api/custody-movements", "/api/adjustment-requests"];
    return lists.includes(new URL(request.url).pathname)
      ? json({ items: [], page: 1, pageSize: 1, totalCount: 2 })
      : undefined;
  }

  function toggleRail() {
    fireEvent.click(screen.getAllByRole("button", { name: "Toggle Sidebar" })[0]);
  }

  it("shows every item on the rail, also of a group kept as folded, with no group label and no count (NG8)", async () => {
    localStorage.setItem(foldedKey, JSON.stringify(["trading", "custody"]));
    renderFees(feeUser(), shell, "/reports", serve);
    await waitFor(() => expect(groupLabel(/^Custody/)).toHaveTextContent("4"));
    expect(linksOf("Trading")).toEqual([]);

    toggleRail();

    expect(shownNav()).toEqual(adminNav);
    for (const link of screen.getAllByRole("group").flatMap((group) => within(group).getAllByRole("link"))) {
      expect(link.querySelector("svg")).not.toBeNull();
    }
    for (const [label] of adminNav) {
      expect(screen.queryByRole("button", { name: new RegExp(`^${label}`) })).not.toBeInTheDocument();
      expect(screen.queryByText(label)).not.toBeInTheDocument();
    }
    expect(document.querySelectorAll('[data-slot="sidebar-group"] [data-slot="badge"]')).toHaveLength(0);
    // A thin line separates one group from the next.
    expect(document.querySelectorAll('[data-slot="sidebar-group"] [data-slot="sidebar-separator"]')).toHaveLength(8);
    expect(keptFolded()).toEqual(["trading", "custody"]);
  });

  it("shows the groups as kept again when the rail opens to the full nav (NG8)", async () => {
    localStorage.setItem(foldedKey, JSON.stringify(["trading"]));
    renderFees(feeUser(), shell, "/reports", serve);
    expect(await screen.findByRole("link", { name: "Reports" })).toBeInTheDocument();

    toggleRail();
    expect(linksOf("Trading")).toHaveLength(4);
    toggleRail();

    expect(groupLabel("Trading")).toHaveAttribute("aria-expanded", "false");
    expect(linksOf("Trading")).toEqual([]);
    expect(document.querySelectorAll('[data-slot="sidebar-group"] [data-slot="sidebar-separator"]')).toHaveLength(0);
  });

  it("shows an Adviser on the rail the 20 items of an Adviser (NG8; reliance RL1)", async () => {
    localStorage.setItem(foldedKey, JSON.stringify(["firm-setup"]));
    renderFees(adviser(), shell, "/reports", serve);
    expect(await screen.findByRole("link", { name: "Reports" })).toBeInTheDocument();

    toggleRail();

    expect(shownNav()).toEqual(adviserNav);
  });
});

describe("ShellLayout user menu (adviser-portal-nav-groups NG9, NG10)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();
    startEndSession.mockReset();
  });

  function userButton(name: string) {
    return screen.queryByRole("button", { name });
  }

  it("opens a menu with Profile and Sign out from the user's name (NG9)", async () => {
    renderShell(user());

    expect(userButton("Pat Admin")).toBeInTheDocument();
    expect(screen.queryByText("Sign out")).not.toBeInTheDocument();
    expect(screen.queryByText("Profile")).not.toBeInTheDocument();

    fireEvent.click(userButton("Pat Admin")!);

    const menu = await screen.findByRole("menu");
    expect(within(menu).getAllByRole("menuitem").map((item) => item.textContent)).toEqual(["Profile", "Sign out"]);
    expect(within(menu).getByRole("menuitem", { name: "Profile" })).toHaveAttribute("href", "/profile");
  });

  it("opens the Profile page from the menu (NG9, NG11)", async () => {
    renderShell(user());
    expect(userButton("Pat Admin")).toBeInTheDocument();

    fireEvent.click(userButton("Pat Admin")!);
    fireEvent.click(await screen.findByRole("menuitem", { name: "Profile" }));

    expect(await screen.findByText("profile")).toBeInTheDocument();
  });

  it("starts the end of the session once from Sign out in the menu (NG9, C13)", async () => {
    renderShell(user());
    expect(userButton("Pat Admin")).toBeInTheDocument();

    fireEvent.click(userButton("Pat Admin")!);
    fireEvent.click(await screen.findByRole("menuitem", { name: "Sign out" }));

    expect(startEndSession).toHaveBeenCalledOnce();
  });

  it.each([
    ["TenantAdmin", user(), 36],
    ["Adviser", user({ role: "adviser", name: "Sam Reed" }), 20],
  ] as const)("has no Profile item in the nav and no Sign out button in the header for %s (NG9)", (_label, me, items) => {
    renderShell(me);

    expect(userButton(me.name)).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Profile" })).not.toBeInTheDocument();
    expect(screen.getAllByRole("link")).toHaveLength(items);
    expect(screen.queryByRole("button", { name: "Sign out" })).not.toBeInTheDocument();
  });

  it("offers a leftover session of another role Sign out only (NG9)", async () => {
    renderShell(user({ role: "systemAdmin", name: "System Admin", tenantId: null, tenantCode: null }), false);
    expect(userButton("System Admin")).toBeInTheDocument();

    fireEvent.click(userButton("System Admin")!);

    const menu = await screen.findByRole("menu");
    expect(within(menu).getAllByRole("menuitem").map((item) => item.textContent)).toEqual(["Sign out"]);
  });

  it("keeps the firm's name, the tenant code, the role and the theme toggle in the header (NG10)", () => {
    renderShell(user());

    const header = screen.getByRole("banner");
    expect(within(header).getByText("North Advisory")).toBeInTheDocument();
    expect(within(header).getByText("north-advisory")).toBeInTheDocument();
    expect(within(header).getByText("tenantAdmin")).toBeInTheDocument();
    expect(within(header).getByRole("button", { name: "Toggle theme" })).toBeInTheDocument();
    expect(within(header).queryByRole("button", { name: "Pat Admin" })).toBeInTheDocument();
  });
});

