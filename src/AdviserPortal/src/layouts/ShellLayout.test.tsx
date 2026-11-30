import { configureStore } from "@reduxjs/toolkit";
import { fireEvent, render, screen } from "@testing-library/react";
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

  it("shows Period close right after Transactions for a TenantAdmin only (period close CL1)", () => {
    renderShell(user());

    const labels = screen.getAllByRole("link").map((link) => link.textContent);
    expect(labels.indexOf("Period close")).toBe(labels.indexOf("Transactions") + 1);
    expect(screen.getByRole("link", { name: "Period close" })).toHaveAttribute("href", "/period-close");
  });

  it("shows Ledger check right after Period close for a TenantAdmin, and no item for the records (ledger check LC1)", () => {
    renderShell(user());

    const labels = screen.getAllByRole("link").map((link) => link.textContent);
    expect(labels.indexOf("Ledger check")).toBe(labels.indexOf("Period close") + 1);
    expect(screen.getByRole("link", { name: "Ledger check" })).toHaveAttribute("href", "/ledger-check");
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

  it.each([
    ["TenantAdmin", "tenantAdmin"],
    ["Adviser", "adviser"],
  ] as const)("shows Fees right after Portfolios for %s (adviser-portal-fees F1)", (_label, role) => {
    renderShell(user({ role }));

    const labels = screen.getAllByRole("link").map((link) => link.textContent);
    expect(labels.indexOf("Fees")).toBe(labels.indexOf("Portfolios") + 1);
    expect(screen.getByRole("link", { name: "Fees" })).toHaveAttribute("href", "/fees");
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
