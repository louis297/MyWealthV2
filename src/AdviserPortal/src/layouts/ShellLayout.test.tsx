import { configureStore } from "@reduxjs/toolkit";
import { fireEvent, render, screen, within } from "@testing-library/react";
import { Provider } from "react-redux";
import { createMemoryRouter, RouterProvider } from "react-router";
import { beforeEach, describe, expect, it, vi } from "vitest";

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
  return {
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

function renderShell(me: CurrentUser, withTenant = true) {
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
        ],
      },
    ],
    { initialEntries: ["/"] },
  );

  render(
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
    expect(screen.getByRole("link", { name: "Profile" })).toHaveAttribute("href", "/profile");
    expect(screen.getByRole("link", { name: "Reports" })).toHaveAttribute("href", "/reports");
    expect(screen.getByRole("link", { name: "Portfolios" })).toHaveAttribute("href", "/portfolios");
    expect(screen.getByRole("link", { name: "Fees" })).toHaveAttribute("href", "/fees");
    expect(screen.queryByRole("link", { name: /session/i })).not.toBeInTheDocument();
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("hides Advisers for an Adviser and still shows Customers and Profile", () => {
    renderShell(user({ role: "adviser", name: "Sam Reed" }));

    expect(screen.getByText("North Advisory")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Dashboard" })).toHaveAttribute("href", "/dashboard");
    expect(screen.getByRole("link", { name: "Accounts" })).toHaveAttribute("href", "/accounts");
    expect(screen.getByRole("link", { name: "Transactions" })).toHaveAttribute("href", "/transactions");
    expect(screen.getByRole("link", { name: "Customers" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Reports" })).toHaveAttribute("href", "/reports");
    expect(screen.getByRole("link", { name: "Portfolios" })).toHaveAttribute("href", "/portfolios");
    expect(screen.getByRole("link", { name: "Profile" })).toBeInTheDocument();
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

  it("starts end-session when Sign out is clicked", () => {
    renderShell(user());

    fireEvent.click(screen.getByRole("button", { name: "Sign out" }));

    expect(startEndSession).toHaveBeenCalledOnce();
  });
});

/** adviser-portal-nav-groups "Groups": the one place a test states the order of the nav. */
const adminNav: [string, ...[string, string][]][] = [
  ["Overview", ["Dashboard", "/dashboard"], ["Reports", "/reports"]],
  ["Customers and accounts", ["Customers", "/customers"], ["Accounts", "/accounts"], ["Portfolios", "/portfolios"]],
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
  ["Ledger", ["Adjustments", "/adjustments"], ["Period close", "/period-close"], ["Ledger check", "/ledger-check"]],
  [
    "Firm setup",
    ["Fees", "/fees"],
    ["Interest rates", "/interest/rates"],
    ["Advisers", "/advisers"],
    ["Migration batches", "/migration-batches"],
  ],
];

const adviserNav: [string, ...[string, string][]][] = [
  ["Overview", ["Dashboard", "/dashboard"], ["Reports", "/reports"]],
  ["Customers and accounts", ["Customers", "/customers"], ["Accounts", "/accounts"], ["Portfolios", "/portfolios"]],
  ["Trading", ["Orders", "/orders"], ["Rebalances", "/rebalances"], ["Transactions", "/transactions"]],
  ["Cash and bank", ["Withdrawals", "/withdrawals"]],
  ["Custody", ["Transfers", "/transfers"], ["Corporate actions", "/corporate-actions"]],
  ["Firm setup", ["Fees", "/fees"], ["Interest rates", "/interest/rates"]],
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

describe("ShellLayout nav groups (adviser-portal-nav-groups)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();
  });

  it("shows a TenantAdmin the seven groups and their 24 items in the order of the spec (NG1; CL1, LC1, F1)", () => {
    renderShell(user());

    expect(shownNav()).toEqual(adminNav);
    expect(adminNav.flatMap(([, ...items]) => items)).toHaveLength(24);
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

  it("shows an Adviser six groups and 13 items, and no Ledger (NG2; F1)", () => {
    renderShell(user({ role: "adviser", name: "Sam Reed" }));

    expect(shownNav()).toEqual(adviserNav);
    expect(adviserNav.flatMap(([, ...items]) => items)).toHaveLength(13);
    expect(screen.queryByText("Ledger")).not.toBeInTheDocument();
  });

  it("shows a leftover session of another role no group and no item (NG2)", () => {
    renderShell(user({ role: "systemAdmin", name: "System Admin", tenantId: null, tenantCode: null }), false);

    expect(shownNav()).toEqual([]);
    expect(screen.queryAllByRole("link")).toEqual([]);
  });
});
