import { configureStore } from "@reduxjs/toolkit";
import { render, screen, waitFor, within } from "@testing-library/react";
import { Provider } from "react-redux";
import { createMemoryRouter, RouterProvider } from "react-router";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { appRoutes } from "@/app/router";
import { sessionSlice, type CurrentUser } from "@/features/session/sessionSlice";
import { api } from "@/shared/api/api";

const startLogin = vi.fn();

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return {
    ...actual,
    startLogin: () => startLogin(),
  };
});

const tenant = {
  id: "22222222-2222-2222-2222-222222222222",
  name: "North Advisory",
  code: "north-advisory",
  reportingCurrency: "GBP",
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

const routedAccount = {
  id: "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee",
  tenantId: "22222222-2222-2222-2222-222222222222",
  customerId: "cccccccc-cccc-cccc-cccc-cccccccccccc",
  name: "Everyday spending",
  type: "Brokerage",
  custodyMode: "External",
  currency: "NZD",
  status: "Open",
  isActive: true,
  cashBalance: 0,
  rowVersion: "AAAA",
};

const routedCustomer = {
  id: "cccccccc-cccc-cccc-cccc-cccccccccccc",
  tenantId: tenant.id,
  adviserId: null,
  name: "Jordan Lee",
  email: "jordan@north.example",
  status: "active",
  rowVersion: "AAAA",
  created: "2026-09-14T00:00:00+00:00",
};

function renderApp(me: CurrentUser, path: string) {
  const store = configureStore({
    reducer: {
      session: sessionSlice.reducer,
      [api.reducerPath]: api.reducer,
    },
    middleware: (getDefault) => getDefault().concat(api.middleware),
  });

  vi.mocked(fetch).mockImplementation(async (input) => {
    const url = typeof input === "string" ? input : input instanceof Request ? input.url : String(input);
    if (url.endsWith("/users/me")) {
      return new Response(JSON.stringify(me), {
        status: 200,
        headers: { "Content-Type": "application/json" },
      });
    }
    if (url.includes("/tenants/by-code/")) {
      return new Response(JSON.stringify(tenant), {
        status: 200,
        headers: { "Content-Type": "application/json" },
      });
    }
    // The account the form routes open: a 404 would replace the page heading with "Not found" and race the assertion.
    if (url.endsWith(`/users/customers/${routedCustomer.id}`)) {
      return new Response(JSON.stringify(routedCustomer), {
        status: 200,
        headers: { "Content-Type": "application/json" },
      });
    }
    if (url.endsWith("/accounts/eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee")) {
      return new Response(JSON.stringify(routedAccount), {
        status: 200,
        headers: { "Content-Type": "application/json" },
      });
    }
    return new Response("", { status: 404 });
  });

  const router = createMemoryRouter(appRoutes, { initialEntries: [path] });
  render(
    <Provider store={store}>
      <RouterProvider router={router} />
    </Provider>,
  );
  return router;
}

describe("app routes", () => {
  beforeEach(() => {
    startLogin.mockReset();
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  it("sends an Adviser on /advisers to /forbidden", async () => {
    renderApp(user({ role: "adviser", name: "Sam Reed" }), "/advisers");

    // The first test of the file pays the first render of the whole app (about 0.6 s alone), which passes 1 s in a full run.
    expect(await screen.findByRole("heading", { name: "Forbidden" }, { timeout: 3000 })).toBeInTheDocument();
    expect(screen.queryByText("advisers")).not.toBeInTheDocument();
  });

  it.each(["statement/new", "statement/versions/1"])("sends an Adviser on /advisers/:id/%s to /forbidden (adviser-portal-disclosure DS10)", async (rest) => {
    renderApp(user({ role: "adviser", name: "Sam Reed" }), `/advisers/aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa/${rest}`);

    expect(await screen.findByRole("heading", { name: "Forbidden" }, { timeout: 3000 })).toBeInTheDocument();
  });

  it("sends SystemAdmin on /customers to /forbidden", async () => {
    renderApp(
      user({
        role: "systemAdmin",
        name: "System Admin",
        tenantId: null,
        tenantCode: null,
      }),
      "/customers",
    );

    expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
    expect(screen.queryByText("customers")).not.toBeInTheDocument();
  });

  it.each([
    ["a TenantAdmin", user()],
    ["an Adviser", user({ role: "adviser", name: "Sam Reed", adviserId: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa" })],
  ])("opens /customers/:id/performance on the tab Performance for %s (adviser-portal-performance RT14, RT20)", async (_who, me) => {
    renderApp(me, `/customers/${routedCustomer.id}/performance`);

    expect(await screen.findByRole("heading", { name: "Value and return" })).toBeInTheDocument();
    const tabs = screen.getByRole("navigation", { name: "Customer pages" });
    expect(within(tabs).getByRole("link", { name: "Performance" })).toHaveAttribute("aria-current", "page");
  });

  it("sends SystemAdmin on /customers/:id/performance to /forbidden (adviser-portal-performance RT20)", async () => {
    renderApp(
      user({ role: "systemAdmin", name: "System Admin", tenantId: null, tenantCode: null }),
      `/customers/${routedCustomer.id}/performance`,
    );

    expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Value and return" })).not.toBeInTheDocument();
  });

  it("allows TenantAdmin on /advisers", async () => {
    renderApp(user(), "/advisers");

    expect(await screen.findByRole("heading", { name: "Advisers" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it("lets a TenantAdmin who holds the compliance permissions open /screening-hits (adviser-portal-due-diligence-screening SC1)", async () => {
    renderApp(user({ compliancePermissions: true }), "/screening-hits");

    expect(await screen.findByRole("heading", { level: 1, name: "Screening hits" }, { timeout: 3000 })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it.each([
    ["an Adviser", user({ role: "adviser", name: "Sam Reed", compliancePermissions: false })],
    ["a TenantAdmin of a Tenant that reserves compliance", user({ compliancePermissions: false })],
  ])("sends %s on /screening-hits to /forbidden (adviser-portal-due-diligence-screening SC1)", async (_who, me) => {
    renderApp(me, "/screening-hits");

    expect(await screen.findByRole("heading", { name: "Forbidden" }, { timeout: 3000 })).toBeInTheDocument();
  });

  it.each([
    ["a TenantAdmin", user({ compliancePermissions: true })],
    ["a TenantAdmin of a Tenant that reserves compliance", user({ compliancePermissions: false })],
    ["an Adviser", user({ role: "adviser", name: "Sam Reed", compliancePermissions: false })],
  ])("lets %s open /advice-reviews (adviser-portal-advice-records AR32)", async (_who, me) => {
    renderApp(me, "/advice-reviews");

    expect(await screen.findByRole("heading", { level: 1, name: "Advice reviews" }, { timeout: 3000 })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it.each([
    ["a TenantAdmin", user({ compliancePermissions: true })],
    ["a TenantAdmin of a Tenant that reserves compliance", user({ compliancePermissions: false })],
    ["an Adviser", user({ role: "adviser", name: "Sam Reed", compliancePermissions: false })],
  ])("lets %s open /review-reasons (adviser-portal-due-diligence-review RV1)", async (_who, me) => {
    renderApp(me, "/review-reasons");

    expect(await screen.findByRole("heading", { level: 1, name: "Review reasons" }, { timeout: 3000 })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it.each([
    ["/monitoring-alerts", "Alerts"],
    ["/suspicion-records", "Suspicion records"],
    ["/suspicion-records/new", "New suspicion record"],
  ])("lets a holder of the compliance permissions open %s (adviser-portal-account-monitoring AM1)", async (path, heading) => {
    renderApp(user({ compliancePermissions: true }), path);

    expect(await screen.findByRole("heading", { level: 1, name: heading }, { timeout: 3000 })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it.each([
    ["an Adviser", user({ role: "adviser", name: "Sam Reed", compliancePermissions: false }), "/monitoring-alerts"],
    ["an Adviser", user({ role: "adviser", name: "Sam Reed", compliancePermissions: false }), "/suspicion-records/5e5e0000-0000-0000-0000-000000000001"],
    ["a TenantAdmin of a Tenant that reserves compliance", user({ compliancePermissions: false }), "/monitoring-alerts/a1e70000-0000-0000-0000-000000000001"],
    ["a TenantAdmin of a Tenant that reserves compliance", user({ compliancePermissions: false }), "/suspicion-records"],
    ["a TenantAdmin of a Tenant that reserves compliance", user({ compliancePermissions: false }), "/suspicion-records/new"],
  ])("sends %s on %s to /forbidden, with none of its calls (adviser-portal-account-monitoring AM1)", async (_who, me, path) => {
    renderApp(me, path);

    expect(await screen.findByRole("heading", { name: "Forbidden" }, { timeout: 3000 })).toBeInTheDocument();
    const sent = vi.mocked(fetch).mock.calls.map(([input]) => (typeof input === "string" ? input : input instanceof Request ? input.url : String(input)));
    expect(sent.filter((url) => url.includes("/monitoring-alerts") || url.includes("/suspicion-records"))).toEqual([]);
  });

  it.each([
    ["a TenantAdmin", user({ compliancePermissions: true })],
    ["a TenantAdmin of a Tenant that reserves compliance", user({ compliancePermissions: false })],
    ["an Adviser", user({ role: "adviser", name: "Sam Reed", compliancePermissions: false })],
  ])("lets %s open /reliance-arrangements (adviser-portal-due-diligence-reliance RL1, RL2)", async (_who, me) => {
    renderApp(me, "/reliance-arrangements");

    expect(await screen.findByRole("heading", { level: 1, name: "Reliance arrangements" }, { timeout: 3000 })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it.each(["", "/new", "/f0f0", "/f0f0/edit", "/f0f0/valuations", "/f0f0/valuations/2026-12-23", "/f0f0/unit-prices", "/f0f0/unit-prices/2026-12-23", "/f0f0/unit/new", "/f0f0/register", "/f0f0/settings", "/f0f0/settings/pricing/new", "/f0f0/settings/pricing/5e5e/edit",
    "/f0f0/charges", "/f0f0/charges/rates/new", "/f0f0/charges/rates/5e5e/edit", "/f0f0/charges/expenses/new", "/f0f0/charges/expenses/5e5e", "/f0f0/charges/expenses/5e5e/edit", "/f0f0/charges/accruals", "/f0f0/charges/payments/5e5e",
    // adviser-portal-fund-pricing-errors PE1.
    "/f0f0/price-checks", "/f0f0/price-checks/2026-12-23", "/f0f0/pricing-errors",
    "/f0f0/pricing-errors/new", "/f0f0/pricing-errors/7c1e", "/f0f0/pricing-errors/7c1e/edit",
    // adviser-portal-fund-income FI3.
    "/f0f0/tax", "/f0f0/tax/settings/new", "/f0f0/tax/settings/edit", "/f0f0/tax/income", "/f0f0/tax/income/2027-10-01",
    "/f0f0/tax/attributions", "/f0f0/tax/attributions/2027-12-31", "/f0f0/tax/quarters", "/f0f0/tax/quarters/q-1", "/f0f0/tax/quarters/q-1/record-payment",
    "/f0f0/tax/unit-holders", "/f0f0/tax/years", "/f0f0/tax/years/2028",
    // adviser-portal-fund-update UP3.
    "/f0f0/fund-updates", "/f0f0/fund-updates/2028-03-31", "/f0f0/fund-updates/returns", "/f0f0/fund-updates/texts", "/f0f0/fund-updates/texts/edit",
    "/f0f0/fund-updates/target-mix", "/f0f0/fund-updates/target-mix/new", "/f0f0/fund-updates/target-mix/m-1/edit",
    // adviser-portal-fund-limits FL1.
    "/f0f0/limits", "/f0f0/limits/breaches/new", "/f0f0/limits/breaches/b-1", "/f0f0/limits/breaches/b-1/assess", "/f0f0/limits/checks",
    "/f0f0/limits/checks/2028-05-08", "/f0f0/limits/pie-requirements"])(
    "sends an Adviser on /managed-funds%s to /forbidden, with none of its calls (adviser-portal-managed-funds FU1)",
    async (path) => {
      renderApp(user({ role: "adviser", name: "Sam Reed", compliancePermissions: false }), `/managed-funds${path}`);

      expect(await screen.findByRole("heading", { name: "Forbidden" }, { timeout: 3000 })).toBeInTheDocument();
      const sent = vi.mocked(fetch).mock.calls.map(([input]) => (typeof input === "string" ? input : input instanceof Request ? input.url : String(input)));
      expect(sent.filter((url) => url.includes("/managed-funds"))).toEqual([]);
    },
  );

  it("sends an Adviser on /fund-tax to /forbidden, with no call of the funds (adviser-portal-fund-income FI3)", async () => {
    renderApp(user({ role: "adviser", name: "Sam Reed", compliancePermissions: false }), "/fund-tax");

    expect(await screen.findByRole("heading", { name: "Forbidden" }, { timeout: 3000 })).toBeInTheDocument();
    const sent = vi.mocked(fetch).mock.calls.map(([input]) => (typeof input === "string" ? input : input instanceof Request ? input.url : String(input)));
    expect(sent.filter((url) => url.includes("/managed-funds"))).toEqual([]);
  });

  it("sends an Adviser on /fund-limits to /forbidden, with no call of the funds (adviser-portal-fund-limits FL1)", async () => {
    renderApp(user({ role: "adviser", name: "Sam Reed", compliancePermissions: false }), "/fund-limits");

    expect(await screen.findByRole("heading", { name: "Forbidden" }, { timeout: 3000 })).toBeInTheDocument();
    const sent = vi.mocked(fetch).mock.calls.map(([input]) => (input instanceof Request ? input.url : String(input)));
    expect(sent.filter((url) => url.includes("/managed-funds"))).toEqual([]);
  });

  it("lets a TenantAdmin open /fund-limits (adviser-portal-fund-limits FL1)", async () => {
    renderApp(user(), "/fund-limits");

    expect(await screen.findByRole("heading", { level: 1, name: "Fund limits" }, { timeout: 3000 })).toBeInTheDocument();
  });

  it("lets an Adviser open /fund-updates, with no call of the funds and none of the reports (adviser-portal-fund-update UP3)", async () => {
    renderApp(user({ role: "adviser", name: "Sam Reed", compliancePermissions: false }), "/fund-updates");

    expect(await screen.findByRole("heading", { level: 1, name: "Fund updates" }, { timeout: 3000 })).toBeInTheDocument();
    const sent = () => vi.mocked(fetch).mock.calls.map(([input]) => (input instanceof Request ? input.url : String(input)));
    await waitFor(() => expect(sent().filter((url) => url.includes("/dealing-funds"))).toHaveLength(1));
    expect(sent().filter((url) => url.includes("/managed-funds") || url.includes("/reports"))).toEqual([]);
  });

  it("lets a TenantAdmin open /fund-tax (adviser-portal-fund-income FI3)", async () => {
    renderApp(user(), "/fund-tax");

    expect(await screen.findByRole("heading", { level: 1, name: "Fund tax" }, { timeout: 3000 })).toBeInTheDocument();
  });

  it("lets a TenantAdmin open /managed-funds (adviser-portal-managed-funds FU1)", async () => {
    renderApp(user(), "/managed-funds");

    expect(await screen.findByRole("heading", { level: 1, name: "Funds" }, { timeout: 3000 })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it("lets TenantAdmin open /period-close (period close CL1)", async () => {
    renderApp(user(), "/period-close");

    expect(await screen.findByRole("heading", { name: "Period close" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it.each(["/fees/advisory/new", "/fees/advisory/a0000000-0000-0000-0000-000000000001/edit"])(
    "sends an Adviser on %s to /forbidden (adviser-portal-advisory-fees FA4)",
    async (path) => {
      renderApp(user({ role: "adviser", name: "Sam Reed" }), path);

      expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
    },
  );

  it("lets a TenantAdmin open the new advisory fee schedule form (FA4)", async () => {
    renderApp(user(), "/fees/advisory/new");

    expect(await screen.findByRole("heading", { name: "New advisory fee schedule" })).toBeInTheDocument();
  });

  it("sends an Adviser on /period-close to /forbidden (period close CL1)", async () => {
    renderApp(user({ role: "adviser", name: "Sam Reed" }), "/period-close");

    expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Period close" })).not.toBeInTheDocument();
  });

  it.each([
    ["/ledger-check", "Ledger check"],
    ["/ledger-replays", "Ledger check"],
    ["/ledger-replays/99999999-9999-9999-9999-999999999999", "Ledger replay record"],
  ])("lets a TenantAdmin open %s (ledger check LC1)", async (path, heading) => {
    renderApp(user(), path);

    expect(await screen.findByRole("heading", { name: heading })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it.each(["/ledger-check", "/ledger-replays", "/ledger-replays/99999999-9999-9999-9999-999999999999"])(
    "sends an Adviser on %s to /forbidden (ledger check LC1)",
    async (path) => {
      renderApp(user({ role: "adviser", name: "Sam Reed" }), path);

      expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
    },
  );

  it("lets TenantAdmin open the value of a day of an account (valuation of a day VD1)", async () => {
    renderApp(user(), "/accounts/eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee/valuation");

    expect(await screen.findByRole("heading", { name: "Value on a day" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it("lets an Adviser open the value of a day of an account (valuation of a day VD1)", async () => {
    renderApp(user({ role: "adviser", name: "Sam Reed" }), "/accounts/eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee/valuation");

    expect(await screen.findByRole("heading", { name: "Value on a day" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it("sends SystemAdmin on the value of a day to /forbidden (valuation of a day VD1)", async () => {
    renderApp(
      user({ role: "systemAdmin", name: "System Admin", tenantId: null, tenantCode: null }),
      "/accounts/eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee/valuation",
    );

    expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Value on a day" })).not.toBeInTheDocument();
  });

  it("lets TenantAdmin open /dashboard", async () => {
    renderApp(user(), "/dashboard");

    expect(await screen.findByRole("heading", { name: "Dashboard" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it("lets an Adviser open /dashboard", async () => {
    renderApp(user({ role: "adviser", name: "Sam Reed" }), "/dashboard");

    expect(await screen.findByRole("heading", { name: "Dashboard" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it("sends SystemAdmin on /dashboard to /forbidden", async () => {
    renderApp(
      user({
        role: "systemAdmin",
        name: "System Admin",
        tenantId: null,
        tenantCode: null,
      }),
      "/dashboard",
    );

    expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Dashboard" })).not.toBeInTheDocument();
  });

  it("lets TenantAdmin open /accounts", async () => {
    renderApp(user(), "/accounts");

    expect(await screen.findByRole("heading", { name: "Accounts" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("lets an Adviser open /accounts", async () => {
    renderApp(user({ role: "adviser", name: "Sam Reed" }), "/accounts");

    expect(await screen.findByRole("heading", { name: "Accounts" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it("sends SystemAdmin on /accounts to /forbidden", async () => {
    renderApp(
      user({
        role: "systemAdmin",
        name: "System Admin",
        tenantId: null,
        tenantCode: null,
      }),
      "/accounts",
    );

    expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Accounts" })).not.toBeInTheDocument();
  });

  it("lets TenantAdmin open an account without treating a missing id as Forbidden", async () => {
    renderApp(user(), "/accounts/bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    expect(await screen.findByText("Not found")).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it("sends SystemAdmin on an account to /forbidden", async () => {
    renderApp(
      user({
        role: "systemAdmin",
        name: "System Admin",
        tenantId: null,
        tenantCode: null,
      }),
      "/accounts/bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb",
    );

    expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
    expect(screen.queryByText("Not found")).not.toBeInTheDocument();
  });

  it("sends a Customer on /accounts to /forbidden", async () => {
    renderApp(user({ role: "customer", name: "Jordan Lee" }), "/accounts");

    expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Accounts" })).not.toBeInTheDocument();
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("lets TenantAdmin open /transactions", async () => {
    renderApp(user(), "/transactions");

    expect(await screen.findByRole("heading", { name: "Transactions" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("lets an Adviser open /transactions", async () => {
    renderApp(user({ role: "adviser", name: "Sam Reed" }), "/transactions");

    expect(await screen.findByRole("heading", { name: "Transactions" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it("sends SystemAdmin on /transactions to /forbidden", async () => {
    renderApp(
      user({
        role: "systemAdmin",
        name: "System Admin",
        tenantId: null,
        tenantCode: null,
      }),
      "/transactions",
    );

    expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Transactions" })).not.toBeInTheDocument();
  });

  it("sends a Customer on /transactions to /forbidden", async () => {
    renderApp(user({ role: "customer", name: "Jordan Lee" }), "/transactions");

    expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Transactions" })).not.toBeInTheDocument();
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("lets TenantAdmin open a new transaction form", async () => {
    renderApp(user(), "/accounts/eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee/transactions/new");

    expect(await screen.findByRole("heading", { name: "Buy" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("lets an Adviser open a new transaction form", async () => {
    renderApp(
      user({ role: "adviser", name: "Sam Reed" }),
      "/accounts/eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee/transactions/new",
    );

    expect(await screen.findByRole("heading", { name: "Buy" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it("lets TenantAdmin open the adjust form (D28)", async () => {
    renderApp(user(), "/accounts/bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb/adjust");

    expect(await screen.findByRole("heading", { name: "Adjust" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it("sends an Adviser on the adjust form to /forbidden (D28)", async () => {
    const router = renderApp(
      user({ role: "adviser", name: "Sam Reed" }),
      "/accounts/bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb/adjust",
    );

    expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
    expect(router.state.location.pathname).toBe("/forbidden");
    expect(screen.queryByRole("heading", { name: "Adjust" })).not.toBeInTheDocument();
  });

  it("sends SystemAdmin on a new transaction form to /forbidden", async () => {
    renderApp(
      user({
        role: "systemAdmin",
        name: "System Admin",
        tenantId: null,
        tenantCode: null,
      }),
      "/accounts/eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee/transactions/new",
    );

    expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "New transaction" })).not.toBeInTheDocument();
  });

  it("lets TenantAdmin open a transaction", async () => {
    renderApp(user(), "/transactions/dddddddd-dddd-dddd-dddd-dddddddddddd");

    expect(await screen.findByRole("heading", { name: /^Transaction$/ })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("lets an Adviser open a transaction", async () => {
    renderApp(
      user({ role: "adviser", name: "Sam Reed" }),
      "/transactions/dddddddd-dddd-dddd-dddd-dddddddddddd",
    );

    expect(await screen.findByRole("heading", { name: /^Transaction$/ })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it("sends SystemAdmin on a transaction to /forbidden", async () => {
    renderApp(
      user({
        role: "systemAdmin",
        name: "System Admin",
        tenantId: null,
        tenantCode: null,
      }),
      "/transactions/dddddddd-dddd-dddd-dddd-dddddddddddd",
    );

    expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: /^Transaction$/ })).not.toBeInTheDocument();
  });

  it("sends a Customer on a transaction to /forbidden", async () => {
    renderApp(
      user({ role: "customer", name: "Jordan Lee" }),
      "/transactions/dddddddd-dddd-dddd-dddd-dddddddddddd",
    );

    expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: /^Transaction$/ })).not.toBeInTheDocument();
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("sends a Customer on a new transaction form to /forbidden", async () => {
    renderApp(
      user({ role: "customer", name: "Jordan Lee" }),
      "/accounts/eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee/transactions/new",
    );

    expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "New transaction" })).not.toBeInTheDocument();
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("lets TenantAdmin open /reports", async () => {
    renderApp(user(), "/reports");

    expect(await screen.findByRole("heading", { name: "Reports" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("lets an Adviser open /reports", async () => {
    renderApp(user({ role: "adviser", name: "Sam Reed" }), "/reports");

    expect(await screen.findByRole("heading", { name: "Reports" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  // D123, D124: the batches are a TenantAdmin's.
  it("lets TenantAdmin open /reports/batches", async () => {
    renderApp(user(), "/reports/batches");

    expect(await screen.findByRole("heading", { name: "Reports" })).toBeInTheDocument();
    expect(within(screen.getByRole("navigation", { name: "Reports pages" })).getByRole("link", { name: "Batches" })).toHaveAttribute(
      "aria-current",
      "page",
    );
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it.each([["/reports/batches"], ["/reports/batches/b0b0b0b0-0000-4000-8000-000000000001"]])(
    "sends an Adviser on %s to /forbidden",
    async (path) => {
      renderApp(user({ role: "adviser", name: "Sam Reed" }), path);

      expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
    },
  );

  it("sends SystemAdmin on /reports to /forbidden", async () => {
    renderApp(
      user({
        role: "systemAdmin",
        name: "System Admin",
        tenantId: null,
        tenantCode: null,
      }),
      "/reports",
    );

    expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Reports" })).not.toBeInTheDocument();
  });

  it("sends a Customer on /reports to /forbidden", async () => {
    renderApp(user({ role: "customer", name: "Jordan Lee" }), "/reports");

    expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Reports" })).not.toBeInTheDocument();
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("lets TenantAdmin open /portfolios", async () => {
    renderApp(user(), "/portfolios");

    expect(await screen.findByRole("heading", { name: "Portfolios" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("lets an Adviser open /portfolios/new", async () => {
    renderApp(user({ role: "adviser", name: "Sam Reed" }), "/portfolios/new");

    expect(await screen.findByRole("heading", { name: "New portfolio" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it("lets TenantAdmin open a portfolio detail", async () => {
    renderApp(user(), "/portfolios/bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    expect(await screen.findByRole("link", { name: "Portfolios" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it("sends SystemAdmin on /portfolios to /forbidden", async () => {
    renderApp(
      user({
        role: "systemAdmin",
        name: "System Admin",
        tenantId: null,
        tenantCode: null,
      }),
      "/portfolios",
    );

    expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Portfolios" })).not.toBeInTheDocument();
  });

  it("sends a Customer on /portfolios to /forbidden", async () => {
    renderApp(user({ role: "customer", name: "Jordan Lee" }), "/portfolios");

    expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Portfolios" })).not.toBeInTheDocument();
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("sends a Customer opening TransferIn to /forbidden", async () => {
    renderApp(
      user({ role: "customer", name: "Jordan Lee" }),
      "/accounts/eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee/transactions/new?type=TransferIn",
    );

    expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "New transaction" })).not.toBeInTheDocument();
    expect(screen.queryByLabelText("Amount")).not.toBeInTheDocument();
    const post = vi.mocked(fetch).mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.method === "POST");
    expect(post).toBeUndefined();
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("sends a Customer opening Transfer to /forbidden", async () => {
    renderApp(
      user({ role: "customer", name: "Jordan Lee" }),
      "/accounts/bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb/transfer",
    );

    expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Transfer" })).not.toBeInTheDocument();
    expect(screen.queryByLabelText("Amount")).not.toBeInTheDocument();
  });

  it.each(["/", "/profile", "/session"])("sends SystemAdmin on %s to /forbidden", async (path) => {
    renderApp(
      user({
        role: "systemAdmin",
        name: "System Admin",
        tenantId: null,
        tenantCode: null,
      }),
      path,
    );

    expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Profile" })).not.toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Customers" })).not.toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Dashboard" })).not.toBeInTheDocument();
  });

  describe("fees (adviser-portal-fees F1, F4)", () => {
    const scheduleId = "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee";
    const systemAdmin = () =>
      user({ role: "systemAdmin", name: "System Admin", tenantId: null, tenantCode: null });

    it.each([
      ["TenantAdmin", user()],
      ["Adviser", user({ role: "adviser", name: "Sam Reed" })],
    ])("redirects %s from /fees to /fees/trade", async (_label, me) => {
      const router = renderApp(me, "/fees");

      expect(await screen.findByRole("heading", { name: "Fees" })).toBeInTheDocument();
      expect(router.state.location.pathname).toBe("/fees/trade");
    });

    it("lets TenantAdmin open the create form", async () => {
      renderApp(user(), "/fees/trade/new");
      expect(await screen.findByRole("heading", { name: "New trade fee schedule" })).toBeInTheDocument();
    });

    it("lets an Adviser open a schedule detail without treating a missing id as Forbidden", async () => {
      renderApp(user({ role: "adviser", name: "Sam Reed" }), `/fees/trade/${scheduleId}`);

      expect(await screen.findByText("Not found")).toBeInTheDocument();
      expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
    });

    it.each(["/fees/trade/new", `/fees/trade/${scheduleId}/edit`])(
      "sends an Adviser on %s to /forbidden",
      async (path) => {
        renderApp(user({ role: "adviser", name: "Sam Reed" }), path);

        expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
        expect(screen.queryByRole("heading", { name: /trade fee schedule/i })).not.toBeInTheDocument();
      },
    );

    it.each(["/fees", "/fees/trade", `/fees/trade/${scheduleId}`])(
      "sends SystemAdmin on %s to /forbidden",
      async (path) => {
        renderApp(systemAdmin(), path);

        expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
        expect(screen.queryByRole("heading", { name: "Fees" })).not.toBeInTheDocument();
      },
    );

    it("sends a Customer on /fees/trade to /forbidden", async () => {
      renderApp(user({ role: "customer", name: "Jordan Lee" }), "/fees/trade");

      expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
    });
  });
});
