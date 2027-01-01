import { configureStore } from "@reduxjs/toolkit";
import { act, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { Provider } from "react-redux";
import { createMemoryRouter, RouterProvider } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import {
  CustomerAccountsTab,
  CustomerBankAccountsTab,
  CustomerDetailPage,
  CustomerReportsTab,
  CustomerTaxTab,
} from "@/features/customers/CustomerDetailPage";
import { CustomerPerformanceTab } from "@/features/customers/CustomerPerformanceTab";
import { dayTexts } from "@/test/chart";
import { exampleCustomerPerformance, exampleN1, exampleU1 } from "@/test/performance";
import { sessionSlice, setCurrentUser, type CurrentUser } from "@/features/session/sessionSlice";
import { api } from "@/shared/api/api";
import { chooseOption, openSelect } from "@/test/chooseOption";
import { formActions, notStandard } from "@/test/fieldWidths";
import { numericColumns, numericOnly } from "@/test/numeric";
import { newSchedule, reportRows, runReport } from "@/test/reports";
import { appRoutes } from "@/app/router";
import * as officerWorld from "@/test/complianceOfficer";
import { renderPortal } from "@/test/dueDiligence";
import { feeUser } from "@/test/fees";
import { investorProfile } from "@/test/fundTax";

const startLogin = vi.fn();

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return {
    ...actual,
    startLogin: () => startLogin(),
  };
});

const customerId = "cccccccccccccccc-cccc-cccc-cccc-cccccccccccc";
const adviserId = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa";

const customer = {
  id: customerId,
  tenantId: "22222222-2222-2222-2222-222222222222",
  adviserId,
  name: "Jordan Lee",
  email: "jordan@north.example",
  status: "active",
  rowVersion: "AAAA",
  created: "2026-09-14T00:00:00+00:00",
};

const emptyNetWorth = {
  asOf: "2026-10-12T16:00:00.000Z",
  currencies: [],
  breakdowns: { byCustomer: [], byAccountType: [], byCustodyMode: [], topHoldings: [] },
};

const accountId = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";

const account = {
  id: accountId,
  tenantId: "22222222-2222-2222-2222-222222222222",
  customerId,
  name: "Everyday spending",
  type: "Bank",
  custodyMode: "External",
  currency: "NZD",
  status: "Open",
  isActive: true,
  cashBalance: 1250.5,
  rowVersion: "AAAA",
};

const customerNetWorth = {
  asOf: "2026-10-12T16:00:00.000Z",
  currencies: [
    {
      currency: "NZD",
      assets: { cash: 1000, holdings: 5000, total: 6000 },
      liabilities: { total: 0 },
      net: 6000,
    },
  ],
  breakdowns: { byCustomer: [], byAccountType: [], byCustodyMode: [], topHoldings: [] },
};

function json(body: unknown, status = 200) {
  return new Response(status === 204 ? null : JSON.stringify(body), {
    status,
    headers: status === 204 ? undefined : { "Content-Type": "application/json" },
  });
}

function user(overrides: Partial<CurrentUser> = {}): CurrentUser {
  return {
    id: "11111111-1111-1111-1111-111111111111",
    name: "Pat Admin",
    email: "pat@north.example",
    role: "tenantAdmin",
    status: "active",
    tenantId: customer.tenantId,
    tenantCode: "north-advisory",
    adviserId: null,
    rowVersion: "AAAA",
    ...overrides,
  };
}

const customerTransactions = {
  id: "8c4e1a20-7b3d-4f6a-9e15-2d0c6b8a4f11",
  code: "customer-transactions",
  name: "Customer Transactions",
  function: "Lists cash and security activity for one customer.",
  scope: "Customer",
  allowedTriggers: ["manual", "scheduled"],
};

const adviserBalances = {
  id: "5a9d3c70-2e84-4b1f-8c36-7f1e0a9d5b22",
  code: "adviser-balances",
  name: "Adviser Balances",
  function: "Cash and holdings for an adviser's book.",
  scope: "Book",
  allowedTriggers: ["manual", "scheduled"],
};

function renderDetail(
  me: CurrentUser,
  fetchImpl: (
    url: string,
    method: string,
    body: string | undefined,
  ) => Response | Promise<Response>,
  path = `/customers/${customerId}`,
) {
  const store = configureStore({
    reducer: {
      session: sessionSlice.reducer,
      [api.reducerPath]: api.reducer,
    },
    middleware: (getDefault) => getDefault().concat(api.middleware),
  });
  store.dispatch(setCurrentUser(me));

  const fetchMock = vi.mocked(fetch);
  fetchMock.mockImplementation(async (input, init) => {
    const url = typeof input === "string" ? input : input instanceof Request ? input.url : String(input);
    const method = init?.method ?? (input instanceof Request ? input.method : "GET");
    const body =
      typeof init?.body === "string"
        ? init.body
        : input instanceof Request
          ? await input.clone().text()
          : undefined;
    return fetchImpl(url, method, body);
  });

  const router = createMemoryRouter(
    [
      { path: "/customers", element: <p>customers list</p> },
      {
        path: "/customers/:id",
        element: <CustomerDetailPage />,
        children: [
          { index: true, element: <CustomerAccountsTab /> },
          { path: "performance", element: <CustomerPerformanceTab /> },
          { path: "tax", element: <CustomerTaxTab /> },
          { path: "bank-accounts", element: <CustomerBankAccountsTab /> },
          { path: "reports", element: <CustomerReportsTab /> },
        ],
      },
      { path: "/customers/:id/edit", element: <p>edit customer</p> },
    ],
    { initialEntries: [path] },
  );

  const view = render(
    <Provider store={store}>
      <RouterProvider router={router} />
    </Provider>,
  );

  return { fetchMock, router, unmount: view.unmount };
}

/** adviser-portal-page-structure PS16: the reports of a Customer are its tab Reports. */
function renderReports(...[me, fetchImpl]: Parameters<typeof renderDetail>) {
  return renderDetail(me, fetchImpl, `/customers/${customerId}/reports`);
}

describe("CustomerDetailPage", () => {
  afterEach(() => {
    vi.useRealTimers();
  });

  beforeEach(() => {
    startLogin.mockReset();
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.spyOn(window, "confirm").mockReturnValue(true);
  });

  describe("the header and the tabs (adviser-portal-page-structure PS16, PS17)", () => {
    const tabs = [
      ["Accounts", `/customers/${customerId}`],
      ["Due diligence", `/customers/${customerId}/due-diligence`],
      ["Advice", `/customers/${customerId}/advice`],
      ["Performance", `/customers/${customerId}/performance`],
      ["Tax details", `/customers/${customerId}/tax`],
      ["Bank accounts", `/customers/${customerId}/bank-accounts`],
      ["Reports", `/customers/${customerId}/reports`],
    ];

    function serve(url: string, method: string) {
      if (method !== "GET") {
        return new Response("", { status: 404 });
      }
      if (url.endsWith(`/users/customers/${customerId}`)) {
        return json(customer);
      }
      if (url.includes("/api/accounts")) {
        return json({ items: [account], page: 1, pageSize: 20, totalCount: 1 });
      }
      if (url.includes(`/users/customers/${customerId}/tax-profile`)) {
        return json(url.includes("investor-rate-notices") ? { items: [], page: 1, pageSize: 20, totalCount: 0 } : investorProfile());
      }
      if (url.includes(`/users/customers/${customerId}/performance`)) {
        return json(exampleCustomerPerformance(customerId));
      }
      if (url.includes("/nominated-bank-accounts")) {
        return json({ items: [], page: 1, pageSize: 100, totalCount: 0 });
      }
      if (url.includes("/reports/executions")) {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.includes("/reports/schedules")) {
        return json([]);
      }
      if (url.includes("/api/reports")) {
        return json([customerTransactions]);
      }
      if (url.includes("/currencies")) {
        return json([{ code: "NZD", name: "New Zealand dollar", decimalPlaces: 2, isActive: true }]);
      }
      return new Response("", { status: 404 });
    }

    function paths(fetchMock: ReturnType<typeof vi.mocked<typeof fetch>>) {
      return fetchMock.mock.calls.map(([input]) => {
        const raw = input instanceof Request ? input.url : String(input);
        return new URL(raw, "http://localhost:3000").pathname;
      });
    }

    it("shows the name, the email and the status, Edit and Disable, Created and Id under them, and the seven tabs (adviser-portal-due-diligence DD1; adviser-portal-advice AV1)", async () => {
      renderDetail(user(), serve);

      expect(await screen.findByRole("heading", { level: 1, name: "Jordan Lee" })).toBeInTheDocument();
      expect(screen.getByText("jordan@north.example")).toBeInTheDocument();
      expect(screen.getByRole("link", { name: "Edit" })).toHaveAttribute("href", `/customers/${customerId}/edit`);
      expect(screen.getByRole("button", { name: "Disable" })).toBeInTheDocument();
      expect(screen.getByText(`Created 2026-09-14 · Id ${customerId}`)).toBeInTheDocument();
      const nav = screen.getByRole("navigation", { name: "Customer pages" });
      expect(within(nav).getAllByRole("link").map((link) => [link.textContent, link.getAttribute("href")])).toEqual(tabs);
      expect(within(nav).getByRole("link", { name: "Accounts" })).toHaveAttribute("aria-current", "page");
    });

    it("follows the Customer's id with the button Copy id", async () => {
      renderDetail(user(), serve);

      await screen.findByRole("heading", { level: 1, name: "Jordan Lee" });
      expect(screen.getByRole("button", { name: "Copy id" }).closest("p")).toBe(
        screen.getByText(`Created 2026-09-14 · Id ${customerId}`),
      );
    });

    it("gives an Adviser the seven tabs, Advice third (adviser-portal-advice AV1)", async () => {
      renderDetail(user({ role: "adviser", name: "Sam Reed", adviserId }), serve);

      const nav = await screen.findByRole("navigation", { name: "Customer pages" });
      expect(within(nav).getAllByRole("link").map((link) => link.textContent)).toEqual(tabs.map(([label]) => label));
    });

    it.each([
      [`/customers/${customerId}`, "Accounts", "Accounts"],
      [`/customers/${customerId}/performance`, "Performance", "Value and return"],
      [`/customers/${customerId}/tax`, "Tax details", "Tax details"],
      [`/customers/${customerId}/bank-accounts`, "Bank accounts", "Bank accounts"],
      [`/customers/${customerId}/reports`, "Reports", "Schedules"],
    ])("opens %s on the tab %s, with the header and the block of the tab only", async (path, tab, heading) => {
      renderDetail(user(), serve, path);

      expect(await screen.findByRole("heading", { name: heading })).toBeInTheDocument();
      expect(screen.getByRole("heading", { level: 1, name: "Jordan Lee" })).toBeInTheDocument();
      const nav = screen.getByRole("navigation", { name: "Customer pages" });
      const current = within(nav)
        .getAllByRole("link")
        .filter((link) => link.getAttribute("aria-current") === "page");
      expect(current.map((link) => link.textContent)).toEqual([tab]);
      // adviser-portal-fund-tax FT26: the tab Tax details has a second block.
      const blocks = ["Accounts", "Value and return", "Tax details", "Bank accounts", "Schedules"];
      if (heading === "Tax details") {
        expect(await screen.findByRole("heading", { level: 2, name: "Investor rate for managed funds" })).toBeInTheDocument();
      }
      for (const other of blocks.filter((block) => block !== heading)) {
        expect(screen.queryByRole("heading", { name: other })).not.toBeInTheDocument();
      }
    });

    it.each([
      [`/customers/${customerId}`, "/api/accounts", ["/performance", "/tax-profile", "/nominated-bank-accounts", "/api/reports"]],
      [`/customers/${customerId}/performance`, "/performance", ["/tax-profile", "/nominated-bank-accounts", "/api/reports"]],
      [`/customers/${customerId}/tax`, "/tax-profile", ["/api/accounts", "/performance", "/nominated-bank-accounts", "/api/reports"]],
      [`/customers/${customerId}/bank-accounts`, "/nominated-bank-accounts", ["/api/accounts", "/performance", "/tax-profile", "/api/reports"]],
      [`/customers/${customerId}/reports`, "/api/reports", ["/api/accounts", "/performance", "/tax-profile", "/nominated-bank-accounts"]],
    ])("sends on %s the read of its tab, %s, and no read of another tab (PS5)", async (path, own, others) => {
      const { fetchMock } = renderDetail(user(), serve, path);

      await waitFor(() => expect(paths(fetchMock).some((sent) => sent.includes(own))).toBe(true));
      await screen.findByRole("heading", { level: 1, name: "Jordan Lee" });
      for (const other of others) {
        expect(paths(fetchMock).filter((sent) => sent.includes(other))).toEqual([]);
      }
    });
  });

  describe("the tab Performance (adviser-portal-performance RT14–RT17)", () => {
    const path = `/customers/${customerId}/performance`;
    const base = `http://localhost:3000/api/users/customers/${customerId}/performance`;
    const n1 = { ...account, id: exampleN1, name: "N1", custodyMode: "Custodial", currency: "NZD" };
    const u1 = { ...account, id: exampleU1, name: "U1", custodyMode: "Custodial", currency: "USD" };
    const oldBroker = { ...account, id: "e0e0e0e0-0000-4000-8000-000000000001", name: "Old broker", custodyMode: "External" };

    type Answer = Response | Promise<Response>;

    function serve({
      performance = () => json(exampleCustomerPerformance(customerId)),
      accounts = () => json({ items: [n1, u1, oldBroker], page: 1, pageSize: 100, totalCount: 3 }),
    }: { performance?: (query: string) => Answer; accounts?: (url: string) => Answer } = {}) {
      return (url: string, method: string): Answer => {
        if (method !== "GET") {
          return new Response("", { status: 404 });
        }
        if (url.includes(`/users/customers/${customerId}/performance`)) {
          return performance(url.split("/performance")[1]);
        }
        if (url.endsWith(`/users/customers/${customerId}`)) {
          return json(customer);
        }
        if (url.includes("/api/accounts")) {
          return accounts(url);
        }
        if (url.includes("/currencies")) {
          return json([
            { code: "NZD", name: "New Zealand dollar", decimalPlaces: 2, isActive: true },
            { code: "USD", name: "US dollar", decimalPlaces: 2, isActive: true },
          ]);
        }
        return new Response("", { status: 404 });
      };
    }

    function sentUrls(fetchMock: ReturnType<typeof vi.mocked<typeof fetch>>, part: string) {
      return fetchMock.mock.calls
        .map(([input]) => (input instanceof Request ? input.url : String(input)))
        .filter((url) => url.includes(part));
    }

    async function section() {
      return (await screen.findByRole("heading", { name: "Value and return" })).closest("section")!;
    }

    async function loaded() {
      const found = await section();
      await within(found).findByRole("slider");
      return found;
    }

    function rowsOf(table: HTMLElement) {
      return within(table)
        .getAllByRole("row")
        .map((row) => [...row.children].map((cell) => cell.textContent));
    }

    it("opens on Since the first day from a read with no parameter, then sends the from of each period from its valuedThrough (RT14)", async () => {
      const { fetchMock } = renderDetail(user(), serve(), path);

      const found = await loaded();
      expect(within(found).getByRole("button", { name: "Since the first day" })).toHaveAttribute("aria-pressed", "true");
      expect(sentUrls(fetchMock, "/performance")).toEqual([base]);
      for (const name of ["90 days", "This year", "1 year"]) {
        fireEvent.click(within(found).getByRole("button", { name }));
        await waitFor(() => expect(within(found).getByRole("button", { name })).toHaveAttribute("aria-pressed", "true"));
      }

      await waitFor(() =>
        expect(sentUrls(fetchMock, "/performance")).toEqual([
          base,
          `${base}?from=2026-04-07`,
          `${base}?from=2026-01-01`,
          `${base}?from=2025-07-06`,
        ]),
      );
    });

    it("disables the three other periods until the first answer has come (RT14)", async () => {
      renderDetail(user(), serve({ performance: () => new Promise<Response>(() => {}) }), path);

      const found = await section();
      for (const name of ["90 days", "This year", "1 year"]) {
        expect(within(found).getByRole("button", { name })).toBeDisabled();
      }
      expect(within(found).getByRole("button", { name: "Since the first day" })).toBeEnabled();
    });

    it("names the currency under the title, and the External accounts that are not counted (RT14)", async () => {
      renderDetail(user(), serve(), path);

      const found = await loaded();
      expect(within(found).getByText("In NZD, at each day's exchange rate. Custodial accounts only.")).toBeInTheDocument();
      expect(await within(found).findByText("Not counted: Old broker (External).")).toBeInTheDocument();
    });

    it("says nothing about External accounts for a Customer that has none (RT14)", async () => {
      renderDetail(
        user(),
        serve({ accounts: () => json({ items: [n1, u1], page: 1, pageSize: 100, totalCount: 2 }) }),
        path,
      );

      const found = await loaded();
      await screen.findByRole("link", { name: "N1" });
      expect(within(found).queryByText(/^Not counted/)).not.toBeInTheDocument();
    });

    it.each([
      ["NoCustodialAccount", "This customer has no Custodial account. A return is worked out for Custodial accounts only."],
      ["NotValued", "Not valued yet. The first value appears two days after an account was opened."],
    ])("shows the sentence of %s and no button (RT14)", async (status, sentence) => {
      const answer = { customerId, currency: "NZD", status, from: null, to: null, months: [], accounts: [], flows: [], days: [] };
      renderDetail(user(), serve({ performance: () => json(answer) }), path);

      const found = await section();
      expect(await within(found).findByText(sentence)).toBeInTheDocument();
      expect(within(found).queryByRole("button")).not.toBeInTheDocument();
      expect(within(found).queryByText(/^In NZD/)).not.toBeInTheDocument();
    });

    it("draws the Customer's value with the flow marks of its external flows only, and its Return card with no line of an account's currency (RT14)", async () => {
      renderDetail(user(), serve(), path);

      const found = await loaded();
      const chart = within(found).getByRole("slider").closest<HTMLElement>("[data-slot=card]")!;
      expect(within(chart).getByText("Value on 2026-07-05")).toBeInTheDocument();
      expect(within(chart).getByText("59,961.58 NZD")).toBeInTheDocument();
      const marks = [...found.querySelectorAll("[data-slot=flow-mark]")].map((mark) => [
        mark.getAttribute("data-date"),
        mark.getAttribute("data-direction"),
      ]);
      expect(marks).toEqual([
        ["2026-06-15", "in"],
        ["2026-06-22", "in"],
        ["2026-06-29", "out"],
      ]);
      const card = within(found).getByRole("heading", { name: "Return" }).closest<HTMLElement>("[data-slot=card]")!;
      expect(within(card).getByText("2026-06-15 to 2026-07-05, 21 days")).toBeInTheDocument();
      expect(rowsOf(within(card).getByRole("table")).slice(1)).toEqual([
        ["Time-weighted return", "+2.47%", "+2.51%"],
        ["Money-weighted return", "+2.47%", "+2.51%"],
      ]);
      expect(within(card).queryByText(/the currency of the account/)).not.toBeInTheDocument();
    });

    it("gives an incomplete day of the Customer the parts of D107, and figures whose dates are text (RT15)", async () => {
      renderDetail(user(), serve(), path);

      const found = await loaded();
      const texts = dayTexts(within(found).getByRole("slider"));
      expect(texts[14]).toBe(
        "2026-06-29: 38,470.00 NZD. Money out 5,000.00 NZD. Incomplete: USD not converted (exchange rate too old)",
      );
      expect(texts[3]).toBe("2026-06-18: 60,029.20 NZD");
      fireEvent.click(within(found).getByRole("button", { name: "Show figures" }));
      const table = within(found).getByRole("table", { name: "Value and return" });
      expect(within(table).queryAllByRole("link")).toEqual([]);
    });

    it("lists the return of each month with its notes, and the sentence under it (RT16)", async () => {
      renderDetail(user(), serve(), path);

      await loaded();
      const months = (await screen.findByRole("heading", { name: "Each month" })).closest("section")!;
      expect(rowsOf(within(months).getByRole("table"))).toEqual([
        [
          "Month",
          "Value at the end",
          "Money in",
          "Money out",
          "Advisory fees",
          "After advisory fees",
          "Before advisory fees",
          "To date, after advisory fees",
          "Note",
        ],
        ["June 2026", "Not available", "63,460.00", "5,000.00", "0.00", "+1.05%", "+1.05%", "+1.05%", "Up to 2026-06-28. Approximate."],
        ["July 2026", "59,961.58", "0.00", "0.00", "25.11", "+1.41%", "+1.45%", "+2.47%", "Approximate."],
      ]);
      expect(
        within(months).getByText(
          "A return of a month is time-weighted. The returns of the months, linked, give the return of the period.",
        ),
      ).toBeInTheDocument();
    });

    it("says of a month with no day that could be used that none could (RT16)", async () => {
      const body = exampleCustomerPerformance(customerId);
      body.months[1] = {
        ...body.months[1],
        through: null,
        approximate: false,
        endValue: null,
        net: { returnPercent: null, toDatePercent: null },
        gross: { returnPercent: null, toDatePercent: null },
      };
      renderDetail(user(), serve({ performance: () => json(body) }), path);

      await loaded();
      const months = (await screen.findByRole("heading", { name: "Each month" })).closest("section")!;
      expect(rowsOf(within(months).getByRole("table"))[2]).toEqual([
        "July 2026",
        "Not available",
        "0.00",
        "0.00",
        "25.11",
        "Not available",
        "Not available",
        "Not available",
        "No day of this month could be used.",
      ]);
    });

    it("lists the return of each account by its name, in its currency and over its own days, and the sentence under it (RT17)", async () => {
      renderDetail(user(), serve(), path);

      await loaded();
      const accounts = (await screen.findByRole("heading", { name: "Each account" })).closest("section")!;
      await within(accounts).findByRole("link", { name: "N1" });
      expect(rowsOf(within(accounts).getByRole("table"))).toEqual([
        [
          "Account",
          "Currency",
          "Period",
          "Value at the end",
          "Time-weighted, after advisory fees",
          "Time-weighted, before advisory fees",
          "Money-weighted, after advisory fees",
          "Money-weighted, before advisory fees",
        ],
        ["N1", "NZD", "2026-06-15 to 2026-07-05", "38,852.25", "+2.05%", "+2.10%", "+1.90%", "+1.94%"],
        ["U1", "USD", "2026-06-18 to 2026-07-05", "12,145.76", "+2.39%", "+2.43%", "+2.50%", "+2.54%"],
      ]);
      expect(within(accounts).getByRole("link", { name: "U1" })).toHaveAttribute("href", `/accounts/${exampleU1}`);
      expect(
        within(accounts).getByText(
          "Each account is in its own currency and over its own days. Money moved between the Customer's accounts is money out of one and money in to the other. The figures of the accounts do not add up to the total.",
        ),
      ).toBeInTheDocument();
    });

    it("writes a return of an account with no figure with the label of its status (RT17)", async () => {
      const body = exampleCustomerPerformance(customerId);
      const none = { returnPercent: null, annualisedPercent: null };
      body.accounts[1] = {
        ...body.accounts[1],
        timeWeighted: { ...body.accounts[1].timeWeighted, status: "OpeningIncomplete", net: none, gross: none },
        moneyWeighted: { net: { status: "NoSolution", ...none }, gross: { status: "NoSolution", ...none } },
      };
      renderDetail(user(), serve({ performance: () => json(body) }), path);

      await loaded();
      const accounts = (await screen.findByRole("heading", { name: "Each account" })).closest("section")!;
      await within(accounts).findByRole("link", { name: "U1" });
      expect(rowsOf(within(accounts).getByRole("table"))[2].slice(4)).toEqual([
        "Not available (No value at the start)",
        "Not available (No value at the start)",
        "Not available (No rate fits)",
        "Not available (No rate fits)",
      ]);
    });

    it("shows the currency in place of the name while the accounts read has not answered, and no Not counted (RT17)", async () => {
      renderDetail(user(), serve({ accounts: () => new Promise<Response>(() => {}) }), path);

      const found = await loaded();
      const accounts = (await screen.findByRole("heading", { name: "Each account" })).closest("section")!;
      expect(rowsOf(within(accounts).getByRole("table")).slice(1).map((row) => row[0])).toEqual(["NZD", "USD"]);
      expect(within(found).queryByText(/^Not counted/)).not.toBeInTheDocument();
    });

    it("reads the names of the accounts page by page, 100 to a page, with no status (RT17)", async () => {
      const first = Array.from({ length: 100 }, (_, index) => ({
        ...account,
        id: `f0f0f0f0-0000-4000-8000-${String(index).padStart(12, "0")}`,
        name: `Account ${index}`,
        custodyMode: "Custodial",
      }));
      const { fetchMock } = renderDetail(
        user(),
        serve({
          accounts: (url) =>
            new URL(url).searchParams.get("page") === "2"
              ? json({ items: [n1, u1, oldBroker], page: 2, pageSize: 100, totalCount: 103 })
              : json({ items: first, page: 1, pageSize: 100, totalCount: 103 }),
        }),
        path,
      );

      const found = await loaded();
      expect(await within(found).findByText("Not counted: Old broker (External).")).toBeInTheDocument();
      const sent = sentUrls(fetchMock, "/api/accounts").map((url) => new URL(url).searchParams);
      expect(sent.map((params) => [params.get("customerId"), params.get("page"), params.get("pageSize"), params.get("status")])).toEqual([
        [customerId, "1", "100", null],
        [customerId, "2", "100", null],
      ]);
    });
  });

  it("lists the customer's accounts and links to a new account", async () => {
    const { fetchMock } = renderDetail(user(), (url, method) => {
      if (url.includes("/api/accounts") && method === "GET") {
        return json({ items: [account], page: 1, pageSize: 20, totalCount: 1 });
      }
      if (url.includes("/currencies") && method === "GET") {
        return json([{ code: "NZD", name: "New Zealand dollar", decimalPlaces: 2, isActive: true }]);
      }
      if (url.endsWith(`/users/customers/${customerId}/net-worth`) && method === "GET") {
        return json(emptyNetWorth);
      }
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return json(customer);
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByRole("heading", { name: "Accounts" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Everyday spending" })).toHaveAttribute(
      "href",
      `/accounts/${accountId}`,
    );
    // adviser-portal-page-pass PP6: the table has a Currency column, so the cash balance has no code.
    expect(await screen.findByText("1,250.50")).toBeInTheDocument();
    expect(screen.getByText("Bank")).toBeInTheDocument();
    expect(screen.getByRole("columnheader", { name: "Custody" })).toBeInTheDocument();
    expect(screen.getByRole("cell", { name: "External" })).toBeInTheDocument();
    expect(screen.getByText("NZD")).toBeInTheDocument();
    expect(screen.getByText("Open")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "New account" })).toHaveAttribute(
      "href",
      `/customers/${customerId}/accounts/new`,
    );
    expect(screen.getByText("Jordan Lee")).toBeInTheDocument();

    const request = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.url.includes("/api/accounts"));
    expect(request).toBeDefined();
    const url = new URL(request!.url);
    expect(url.origin + url.pathname).toBe("http://localhost:3000/api/accounts");
    expect(url.searchParams.get("customerId")).toBe(customerId);
    expect(url.searchParams.get("page")).toBe("1");
    expect(url.searchParams.get("pageSize")).toBe("20");
    expect(url.searchParams.has("tenantId")).toBe(false);
    expect(request!.method).toBe("GET");
    expect(request!.headers.get("Authorization")).toBeNull();
    expect(request!.credentials).toBe("include");
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("shows the status of the customer and of each account as a status badge with its tone (adviser-portal-page-pass PP2)", async () => {
    renderDetail(user(), (url, method) => {
      if (url.includes("/api/accounts") && method === "GET") {
        const closed = { ...account, id: "dddddddd-dddd-dddd-dddd-dddddddddddd", name: "Old savings", status: "Closed" };
        return json({ items: [account, closed], page: 1, pageSize: 20, totalCount: 2 });
      }
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return json({ ...customer, status: "pendingActivation" });
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByText("Old savings")).toBeInTheDocument();
    expect(screen.getByText("pendingActivation")).toHaveAttribute("data-tone", "progress");
    expect(screen.getByText("Open")).toHaveAttribute("data-tone", "done");
    expect(screen.getByText("Closed")).toHaveAttribute("data-tone", "neutral");
  });

  it("has a numeric cell in the cash balance of the accounts table (adviser-portal-page-pass PP4)", async () => {
    renderDetail(user(), (url, method) => {
      if (url.includes("/api/accounts") && method === "GET") {
        return json({ items: [account], page: 1, pageSize: 20, totalCount: 1 });
      }
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return json(customer);
      }
      return new Response("", { status: 404 });
    });

    const table = (await screen.findByRole("link", { name: "Everyday spending" })).closest("table") as HTMLElement;
    expect(numericColumns(table)).toEqual(numericOnly(["Cash balance"]));
  });

  it("shows a Custodial account with the custody tag and an External one as text (adviser-portal-page-pass PP7)", async () => {
    renderDetail(user(), (url, method) => {
      if (url.includes("/api/accounts") && method === "GET") {
        const custodial = { ...account, id: "dddddddd-dddd-dddd-dddd-dddddddddddd", name: "US shares", custodyMode: "Custodial" };
        return json({ items: [custodial, account], page: 1, pageSize: 20, totalCount: 2 });
      }
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return json(customer);
      }
      return new Response("", { status: 404 });
    });

    const custodial = (await screen.findByRole("link", { name: "US shares" })).closest("tr") as HTMLElement;
    const external = screen.getByRole("link", { name: "Everyday spending" }).closest("tr") as HTMLElement;
    expect(within(custodial.children[2] as HTMLElement).getByText("Custodial")).toHaveAttribute("data-slot", "custody-tag");
    expect(external.children[2].textContent).toBe("External");
    expect(external.children[2].querySelector('[data-slot="custody-tag"]')).toBeNull();
  });

  it("stays on the URL and shows Not found for a missing customer", async () => {
    const { router } = renderDetail(user(), () => new Response("", { status: 404 }));

    expect(await screen.findByText("Not found")).toBeInTheDocument();
    expect(screen.queryByText("customers list")).not.toBeInTheDocument();
    expect(screen.queryByText("Forbidden")).not.toBeInTheDocument();
    expect(router.state.location.pathname).toBe(`/customers/${customerId}`);
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("shows the customer and accounts without dashboard breakdowns", async () => {
    const { fetchMock } = renderDetail(user(), (url, method) => {
      if (url.includes("/api/accounts") && method === "GET") {
        return json({ items: [account], page: 1, pageSize: 20, totalCount: 1 });
      }
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return json(customer);
      }
      if (url.includes("net-worth")) {
        return json({
          ...customerNetWorth,
          breakdowns: {
            byCustomer: [
              {
                customerId,
                name: "Amy Able",
                currencies: customerNetWorth.currencies,
              },
            ],
            byAccountType: [
              {
                type: "Brokerage",
                currencies: customerNetWorth.currencies,
              },
            ],
            byCustodyMode: [
              {
                custodyMode: "Custodial",
                currencies: customerNetWorth.currencies,
              },
            ],
            topHoldings: [
              {
                instrumentId: "dddddddd-dddd-dddd-dddd-dddddddddddd",
                symbol: "DEMO",
                quantity: 100,
                marketValue: 5000,
                currency: "NZD",
              },
            ],
          },
        });
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByRole("heading", { name: "Jordan Lee" })).toBeInTheDocument();
    expect(screen.getByText("jordan@north.example")).toBeInTheDocument();
    expect(await screen.findByRole("heading", { name: "Accounts" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "New account" })).toHaveAttribute(
      "href",
      `/customers/${customerId}/accounts/new`,
    );
    await expect(
      screen.findByRole("heading", { name: "By customer" }, { timeout: 300 }),
    ).rejects.toThrow();
    expect(screen.queryByRole("heading", { name: "Net worth" })).not.toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "By account type" })).not.toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Top holdings" })).not.toBeInTheDocument();
    expect(screen.queryByText("Amy Able")).not.toBeInTheDocument();
    expect(screen.queryByText("Brokerage")).not.toBeInTheDocument();
    expect(screen.queryByText("DEMO")).not.toBeInTheDocument();
    expect(screen.queryByText("Not found")).not.toBeInTheDocument();
    expect(document.querySelector('input[type="password"]')).toBeNull();

    const urls = fetchMock.mock.calls.map(([input]) => {
      if (typeof input === "string") {
        return input;
      }
      if (input instanceof Request) {
        return input.url;
      }
      return String(input);
    });
    expect(urls.some((url) => url.includes("net-worth"))).toBe(false);
  });

  it("is read-only and disables with the current rowVersion", async () => {
    const posted: string[] = [];
    renderDetail(user(), (url, method, body) => {
      if (url.endsWith(`/users/customers/${customerId}/net-worth`) && method === "GET") {
        return json(emptyNetWorth);
      }
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return new Response(JSON.stringify(customer), {
          status: 200,
          headers: { "Content-Type": "application/json" },
        });
      }
      if (url.endsWith("/disable") && method === "POST") {
        posted.push(body ?? "");
        return new Response(null, { status: 204 });
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByText("Jordan Lee")).toBeInTheDocument();
    expect(screen.getByText(`Created 2026-09-14 · Id ${customerId}`)).toBeInTheDocument();
    expect(screen.queryByRole("textbox")).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Edit" })).toHaveAttribute(
      "href",
      `/customers/${customerId}/edit`,
    );

    fireEvent.click(screen.getByRole("button", { name: "Disable" }));

    await waitFor(() => {
      expect(posted).toEqual([JSON.stringify({ rowVersion: "AAAA" })]);
    });
  });

  it("asks the user to reload on 409 and does not replay the stale rowVersion", async () => {
    const posted: string[] = [];
    let gets = 0;
    renderDetail(user(), (url, method, body) => {
      if (url.endsWith(`/users/customers/${customerId}/net-worth`) && method === "GET") {
        return json(emptyNetWorth);
      }
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        gets += 1;
        return new Response(
          JSON.stringify({ ...customer, rowVersion: gets === 1 ? "AAAA" : "BBBB" }),
          { status: 200, headers: { "Content-Type": "application/json" } },
        );
      }
      if (url.endsWith("/disable") && method === "POST") {
        posted.push(body ?? "");
        return new Response("", { status: 409 });
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByText("Jordan Lee")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Disable" }));

    expect(await screen.findByText(/reload/i)).toBeInTheDocument();
    await waitFor(() => {
      expect(gets).toBeGreaterThan(1);
    });
    expect(posted).toEqual([JSON.stringify({ rowVersion: "AAAA" })]);
  });

  it("lists customer-scoped reports and does not request book scope", async () => {
    const { fetchMock } = renderReports(user(), (url, method) => {
      if (url.includes("/api/reports") && method === "GET") {
        const scope = new URL(url).searchParams.get("scope");
        return json(scope === "Customer" ? [customerTransactions] : [adviserBalances]);
      }
      if (url.includes("/api/accounts") && method === "GET") {
        return json({ items: [account], page: 1, pageSize: 20, totalCount: 1 });
      }
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return json(customer);
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByRole("heading", { name: "Reports" })).toBeInTheDocument();
    expect(screen.getByText("These run for this customer.")).toBeInTheDocument();
    expect(await reportRows()).toEqual([["Customer Transactions", customerTransactions.function, "Run"]]);
    expect(screen.queryByLabelText("From")).not.toBeInTheDocument();
    await runReport("Customer Transactions");
    expect(within(generateForm()).getByLabelText("From")).toBeInTheDocument();
    expect(within(generateForm()).queryByLabelText("Adviser")).not.toBeInTheDocument();

    const request = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => {
        if (!(input instanceof Request)) {
          return false;
        }
        return new URL(input.url).pathname === "/api/reports";
      });
    expect(request).toBeDefined();
    const url = new URL(request!.url);
    expect(url.pathname).toBe("/api/reports");
    expect(url.searchParams.get("scope")).toBe("Customer");
    expect(request!.headers.get("Authorization")).toBeNull();
    expect(request!.credentials).toBe("include");
    const scopes = fetchMock.mock.calls.map(([input]) => {
      const raw = input instanceof Request ? input.url : String(input);
      return new URL(raw, "http://localhost:3000").searchParams.get("scope");
    });
    expect(scopes).not.toContain("Book");
  });

  it("shows an empty customer report list", async () => {
    renderReports(user(), (url, method) => {
      if (url.includes("/api/reports") && method === "GET") {
        return json([]);
      }
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return json(customer);
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByText("No reports available for this customer.")).toBeInTheDocument();
    expect(screen.queryByText("No reports available.")).not.toBeInTheDocument();
  });

  it("shows a loading line while the customer report list is in flight", async () => {
    let release: () => void = () => {};
    const pending = new Promise<void>((resolve) => {
      release = resolve;
    });
    renderReports(user(), async (url, method) => {
      if (method === "GET" && new URL(url).pathname === "/api/reports") {
        await pending;
        return json([]);
      }
      if (url.includes("/reports/executions")) {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.includes("/reports/schedules")) {
        return json([]);
      }
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return json(customer);
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByText("Loading reports…")).toBeInTheDocument();
    release();
    expect(await screen.findByText("No reports available for this customer.")).toBeInTheDocument();
  });

  it("retries a failed customer report list", async () => {
    let reportGets = 0;
    renderReports(user(), (url, method) => {
      if (method === "GET" && new URL(url).pathname === "/api/reports") {
        reportGets += 1;
        if (reportGets === 1) {
          return new Response("", { status: 500 });
        }
        return json([customerTransactions]);
      }
      if (url.includes("/reports/executions")) {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.includes("/reports/schedules")) {
        return json([]);
      }
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return json(customer);
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByText("Reports could not be loaded.")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Retry" }));
    expect(await reportRows()).toEqual([["Customer Transactions", customerTransactions.function, "Run"]]);
    expect(reportGets).toBeGreaterThan(1);
  });

  it("disables generate when the selected customer report has no parameter form", async () => {
    const futureReport = {
      id: "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
      code: "future-report",
      name: "Future Report",
      function: "Not in this version.",
      scope: "Customer",
      allowedTriggers: ["manual"],
    };
    renderReports(user(), (url, method) => {
      if (url.includes("/api/reports") && method === "GET") {
        return json([futureReport]);
      }
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return json(customer);
      }
      return new Response("", { status: 404 });
    });

    await runReport("Future Report");
    expect(screen.getByText("parameters not available in this version")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Generate now" })).toBeDisabled();
  });

  function generateForm() {
    return screen.getByRole("button", { name: "Generate now" }).closest("form") as HTMLElement;
  }

  async function openGenerate(fetchImpl: Parameters<typeof renderDetail>[1]) {
    const rendered = renderReports(user(), (url, method, body) => {
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return json(customer);
      }
      if (url.includes("/api/accounts") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.includes("/api/reports") && method === "GET" && !url.includes("/executions") && !url.includes("/schedules")) {
        return json([customerTransactions]);
      }
      return fetchImpl(url, method, body);
    });
    await runReport("Customer Transactions");
    return rendered;
  }

  it("queues a customer transactions report for this customer", async () => {
    let release: (response: Response) => void = () => {};
    const pending = new Promise<Response>((resolve) => {
      release = resolve;
    });
    const { fetchMock } = await openGenerate((url, method) => {
      if (url.includes("/reports/request") && method === "POST") {
        return pending;
      }
      return new Response("", { status: 404 });
    });

    fireEvent.change(within(generateForm()).getByLabelText("From"), { target: { value: "2026-01-01" } });
    fireEvent.change(within(generateForm()).getByLabelText("To"), { target: { value: "2026-03-31" } });
    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));
    expect(within(generateForm()).getByRole("button", { name: "Generate now" })).toBeDisabled();

    release(json({ id: "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee" }, 202));

    const run = await screen.findByRole("region", { name: "Run queued" });
    // adviser-portal-page-structure PS23: the run is shown under the form that queued it.
    expect(generateForm().compareDocumentPosition(run) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();

    const request = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.url.includes("/reports/request"));
    expect(request).toBeDefined();
    expect(request!.method).toBe("POST");
    expect(request!.headers.get("Authorization")).toBeNull();
    expect(request!.headers.get("X-MyWealth-Request")).toBe("1");
    expect(request!.credentials).toBe("include");
    expect(JSON.parse(await request!.clone().text())).toEqual({
      reportId: customerTransactions.id,
      parameters: {
        customerId,
        from: "2026-01-01",
        to: "2026-03-31",
        includeClosedAccounts: false,
      },
    });
  });

  it("sends includeClosedAccounts when the box is checked", async () => {
    const { fetchMock } = await openGenerate((url, method) => {
      if (url.includes("/reports/request") && method === "POST") {
        return json({ id: "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee" }, 202);
      }
      return new Response("", { status: 404 });
    });

    fireEvent.change(within(generateForm()).getByLabelText("From"), { target: { value: "2026-01-01" } });
    fireEvent.change(within(generateForm()).getByLabelText("To"), { target: { value: "2026-03-31" } });
    fireEvent.click(within(generateForm()).getByLabelText("Include closed accounts"));
    fireEvent.click(screen.getByRole("button", { name: "Generate now" }));

    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    const request = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.url.includes("/reports/request"));
    const body = JSON.parse(await request!.clone().text()) as {
      parameters: { includeClosedAccounts: boolean };
    };
    expect(body.parameters.includeClosedAccounts).toBe(true);
    expect(body).not.toHaveProperty("tenantId");
    expect(body.parameters).not.toHaveProperty("asOf");
  });

  it("shows a parameter error and does not queue the report", async () => {
    await openGenerate((url, method) => {
      if (url.includes("/reports/request") && method === "POST") {
        return json({ errors: { From: ["From is required."] } }, 400);
      }
      return new Response("", { status: 404 });
    });

    fireEvent.change(within(generateForm()).getByLabelText("From"), { target: { value: "2026-01-01" } });
    fireEvent.change(within(generateForm()).getByLabelText("To"), { target: { value: "2026-03-31" } });
    fireEvent.click(screen.getByRole("button", { name: "Generate now" }));

    expect(await screen.findByText("From is required.")).toBeInTheDocument();
    expect(screen.queryByRole("region", { name: "Run queued" })).not.toBeInTheDocument();
    expect(within(generateForm()).getByLabelText("From")).toBeInTheDocument();
  });

  it("shows that a missing report is not available", async () => {
    await openGenerate((url, method) => {
      if (url.includes("/reports/request") && method === "POST") {
        return new Response("", { status: 404 });
      }
      return new Response("", { status: 404 });
    });

    fireEvent.change(within(generateForm()).getByLabelText("From"), { target: { value: "2026-01-01" } });
    fireEvent.change(within(generateForm()).getByLabelText("To"), { target: { value: "2026-03-31" } });
    fireEvent.click(screen.getByRole("button", { name: "Generate now" }));

    expect(await screen.findByText("Report is not available.")).toBeInTheDocument();
    expect(screen.queryByRole("region", { name: "Run queued" })).not.toBeInTheDocument();
  });

  it("does not submit a customer report when to is before from", async () => {
    const { fetchMock } = await openGenerate(() => new Response("", { status: 404 }));

    fireEvent.change(within(generateForm()).getByLabelText("From"), { target: { value: "2026-03-31" } });
    fireEvent.change(within(generateForm()).getByLabelText("To"), { target: { value: "2026-01-01" } });
    fireEvent.click(screen.getByRole("button", { name: "Generate now" }));

    expect(await screen.findByText("To must be on or after from.")).toBeInTheDocument();
    const posted = fetchMock.mock.calls.some(([input, init]) => {
      const url = input instanceof Request ? input.url : String(input);
      const method = init?.method ?? (input instanceof Request ? input.method : "GET");
      return url.includes("/reports/request") && method === "POST";
    });
    expect(posted).toBe(false);
  });

  it("creates a customer schedule from the period form (D119)", async () => {
    const { fetchMock } = renderReports(user(), (url, method) => {
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return json(customer);
      }
      if (url.includes("/api/reports") && method === "GET" && !url.includes("/schedules")) {
        return json([customerTransactions]);
      }
      if (url.includes("/reports/schedules") && method === "GET") {
        return json([]);
      }
      if (url.includes("/reports/schedules") && method === "POST") {
        return json({ id: "ssssssss-ssss-ssss-ssss-ssssssssssss" }, 201);
      }
      return new Response("", { status: 404 });
    });

    expect(screen.queryByRole("button", { name: "Schedules" })).not.toBeInTheDocument();
    await newSchedule();
    const schedule = (await screen.findByText("Times are sent as chosen. The server interprets the schedule in UTC.")).closest("form");
    expect(schedule).not.toBeNull();
    const fields = within(schedule as HTMLElement);
    expect(await screen.findByText("No schedules.")).toBeInTheDocument();
    expect(fields.queryByLabelText("Frequency")).not.toBeInTheDocument();
    expect(fields.queryByLabelText("From")).not.toBeInTheDocument();
    expect(document.querySelector('input[name="cron"]')).toBeNull();
    expect(document.querySelector("textarea")).toBeNull();

    fireEvent.change(fields.getByLabelText("Time"), { target: { value: "09:00" } });
    expect(fields.getByLabelText("Active")).toBeChecked();
    fireEvent.click(fields.getByRole("button", { name: "Create schedule" }));

    expect(await screen.findByText("Schedule saved")).toBeInTheDocument();
    const request = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.method === "POST" && input.url.includes("/reports/schedules"));
    expect(request).toBeDefined();
    expect(new URL(request!.url).pathname).toBe("/api/reports/schedules");
    expect(request!.headers.get("Authorization")).toBeNull();
    expect(request!.headers.get("X-MyWealth-Request")).toBe("1");
    expect(request!.credentials).toBe("include");
    expect(JSON.parse(await request!.clone().text())).toEqual({
      reportId: customerTransactions.id,
      parameters: {
        customerId,
        period: "LastMonth",
        includeClosedAccounts: false,
      },
      cron: "0 9 3 * *",
      isActive: true,
    });
  });

  it("reads the schedules of this customer with customerId, and shows them as the server sends them (PS24)", async () => {
    const { fetchMock } = renderReports(user(), (url, method) => {
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return json(customer);
      }
      if (url.includes("/api/reports") && method === "GET" && !url.includes("/schedules")) {
        return json([customerTransactions]);
      }
      if (url.includes("/reports/schedules") && method === "GET") {
        const params = new URL(url).searchParams;
        if (params.get("scope") !== "Customer" || params.get("customerId") !== customerId) {
          return json([]);
        }
        return json([
          {
            id: "ssssssss-ssss-ssss-ssss-ssssssssssss",
            reportId: customerTransactions.id,
            reportName: customerTransactions.name,
            parameters: { customerId, from: "2026-01-01", to: "2026-03-31" },
            cron: "0 9 * * *",
            isActive: true,
            rowVersion: "AAAA",
          },
          {
            id: "tttttttt-tttt-tttt-tttt-tttttttttttt",
            reportId: customerTransactions.id,
            reportName: customerTransactions.name,
            parameters: {
              customerId: "dddddddd-dddd-dddd-dddd-dddddddddddd",
              from: "2026-04-01",
              to: "2026-05-01",
            },
            cron: "0 9 * * 1",
            isActive: true,
            rowVersion: "BBBB",
          },
        ]);
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByRole("table", { name: "Schedules" })).toBeInTheDocument();
    expect(await screen.findByText("every day at 09:00")).toBeInTheDocument();
    expect(screen.getAllByText("Customer Transactions").length).toBeGreaterThan(0);
    // The server keeps the schedules of the Customer (reports R18); the page does not filter them again.
    expect(screen.getByText("every Monday at 09:00")).toBeInTheDocument();
    const reads = fetchMock.mock.calls
      .map(([input]) => new URL(input instanceof Request ? input.url : String(input)))
      .filter((url) => url.pathname === "/api/reports/schedules");
    expect(reads.map((url) => url.searchParams.get("customerId"))).toEqual(reads.map(() => customerId));
  });

  const customerSchedule = {
    id: "ssssssss-ssss-ssss-ssss-ssssssssssss",
    reportId: customerTransactions.id,
    reportName: customerTransactions.name,
    parameters: {
      customerId,
      from: "2026-01-01",
      to: "2026-03-31",
      includeClosedAccounts: false,
    },
    cron: "0 9 * * *",
    isActive: true,
    rowVersion: "AAAA",
  };

  it("sends rowVersion when a schedule is edited and shows a stale row", async () => {
    const puts: string[] = [];
    renderReports(user(), (url, method, body) => {
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return json(customer);
      }
      if (url.includes("/api/reports") && method === "GET" && !url.includes("/schedules")) {
        return json([customerTransactions]);
      }
      if (url.includes("/reports/schedules") && method === "GET") {
        return json([customerSchedule]);
      }
      if (url.includes("/reports/schedules/") && method === "PUT") {
        puts.push(body ?? "");
        return new Response("", { status: 409 });
      }
      return new Response("", { status: 404 });
    });

    await runReport("Customer Transactions");
    fireEvent.click(await screen.findByRole("button", { name: "Edit" }));
    fireEvent.change(screen.getByLabelText("Time"), { target: { value: "10:00" } });
    fireEvent.click(screen.getByRole("button", { name: "Save schedule" }));

    expect(await screen.findByText("This row changed. Reload and try again.")).toBeInTheDocument();
    expect(puts).toHaveLength(1);
    // D119: a schedule with two dates is saved with the period of the form.
    expect(JSON.parse(puts[0])).toEqual({
      reportId: customerTransactions.id,
      parameters: { customerId, period: "LastMonth", includeClosedAccounts: false },
      cron: "0 10 3 * *",
      isActive: true,
      rowVersion: "AAAA",
    });
  });

  it("disables a schedule and keeps the inactive row", async () => {
    let scheduleGets = 0;
    const posted: Array<{ url: string; body: string | undefined }> = [];
    renderReports(user(), (url, method, body) => {
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return json(customer);
      }
      if (url.includes("/api/reports") && method === "GET" && !url.includes("/schedules")) {
        return json([customerTransactions]);
      }
      if (url.includes("/reports/schedules") && method === "GET") {
        scheduleGets += 1;
        return json([{ ...customerSchedule, isActive: scheduleGets === 1 }]);
      }
      if (url.includes("/disable") && method === "POST") {
        posted.push({ url, body });
        return new Response(null, { status: 204 });
      }
      return new Response("", { status: 404 });
    });

    fireEvent.click(await screen.findByRole("button", { name: "Disable schedule" }));

    expect(await screen.findByText("Inactive")).toBeInTheDocument();
    expect(screen.getByText("every day at 09:00")).toBeInTheDocument();
    expect(posted).toHaveLength(1);
    expect(new URL(posted[0].url).pathname).toBe(
      `/api/reports/schedules/${customerSchedule.id}/disable`,
    );
    expect(posted[0].body ?? "").toBe("");
  });

  const succeededExecution = {
    id: "e1e1e1e1-e1e1-e1e1-e1e1-e1e1e1e1e1e1",
    reportId: customerTransactions.id,
    reportName: customerTransactions.name,
    status: "Succeeded",
    triggerKind: "Manual",
    created: "2026-10-16T08:30:00+00:00",
    parameters: { customerId, from: "2026-01-01", to: "2026-03-31" },
    asOf: "2026-10-16T09:00:00Z",
  };

  const queuedExecution = {
    id: "e2e2e2e2-e2e2-e2e2-e2e2-e2e2e2e2e2e2",
    reportId: customerTransactions.id,
    reportName: customerTransactions.name,
    status: "Queued",
    triggerKind: "Scheduled",
    created: "2026-10-15T08:30:00+00:00",
    parameters: { customerId, from: "2026-02-01", to: "2026-02-28" },
  };

  function historyPage(items: unknown[], totalCount = items.length) {
    return json({ items, page: 1, pageSize: 20, totalCount });
  }

  it("lists this customer's runs, read with customerId, and offers download only when succeeded (PS24)", async () => {
    const { fetchMock } = renderReports(user(), (url, method) => {
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return json(customer);
      }
      if (url.includes("/api/reports") && method === "GET" && !url.includes("/schedules") && !url.includes("/executions")) {
        return json([customerTransactions]);
      }
      if (url.includes("/reports/executions") && method === "GET" && !url.includes("/download")) {
        const parsed = new URL(url);
        expect(parsed.searchParams.get("scope")).toBe("Customer");
        expect(parsed.searchParams.get("pageSize")).toBe("20");
        if (parsed.searchParams.get("customerId") !== customerId) {
          return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
        }
        if (parsed.searchParams.get("page") === "2") {
          return json({ items: [], page: 2, pageSize: 20, totalCount: 21 });
        }
        return historyPage(
          [
            succeededExecution,
            queuedExecution,
            {
              ...succeededExecution,
              id: "e3e3e3e3-e3e3-e3e3-e3e3-e3e3e3e3e3e3",
              parameters: {
                customerId: "dddddddd-dddd-dddd-dddd-dddddddddddd",
                from: "2026-04-01",
                to: "2026-05-01",
              },
            },
          ],
          21,
        );
      }
      return new Response("", { status: 404 });
    });

    expect(screen.queryByRole("button", { name: "History" })).not.toBeInTheDocument();
    expect(await screen.findByRole("heading", { name: "History" })).toBeInTheDocument();
    expect((await screen.findAllByText("Succeeded")).length).toBeGreaterThan(0);
    expect(screen.getAllByText("Customer Transactions").length).toBeGreaterThan(0);
    expect(screen.getAllByText("Manual")).toHaveLength(2);
    expect(screen.getByText("Scheduled")).toBeInTheDocument();
    expect(screen.getByText("Queued")).toBeInTheDocument();
    expect(screen.getByText("2026-01-01 to 2026-03-31")).toBeInTheDocument();
    expect(screen.getAllByText("2026-10-16 22:00")).toHaveLength(2);
    expect(screen.getByText("2026-04-01 to 2026-05-01")).toBeInTheDocument();
    expect(screen.getAllByRole("button", { name: "Download" })).toHaveLength(2);

    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    await waitFor(() => {
      const pages = fetchMock.mock.calls
        .map(([input]) => (input instanceof Request ? input.url : String(input)))
        .filter((url) => url.includes("/reports/executions"));
      expect(pages.some((url) => new URL(url).searchParams.get("page") === "2")).toBe(true);
      // PS24: every read of the runs is of this Customer (reports R18).
      expect(pages.map((url) => new URL(url).searchParams.get("customerId"))).toEqual(pages.map(() => customerId));
    });
  });

  it("downloads a succeeded pdf and reports when the file is not ready", async () => {
    const createObjectURL = vi.fn((_blob: Blob) => "blob:report");
    Object.defineProperty(URL, "createObjectURL", { configurable: true, value: createObjectURL });
    let downloads = 0;
    renderReports(user(), (url, method) => {
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return json(customer);
      }
      if (url.includes("/api/reports") && method === "GET" && !url.includes("/executions")) {
        return json([customerTransactions]);
      }
      if (url.includes("/download") && method === "GET") {
        downloads += 1;
        if (downloads === 1) {
          return new Response(new Blob(["%PDF"]), {
            status: 200,
            headers: { "Content-Type": "application/pdf" },
          });
        }
        return new Response("", { status: 409 });
      }
      if (url.includes("/reports/executions") && method === "GET") {
        return historyPage([succeededExecution]);
      }
      return new Response("", { status: 404 });
    });

    fireEvent.click(await screen.findByRole("button", { name: "Download" }));
    await waitFor(() => {
      expect(createObjectURL).toHaveBeenCalled();
    });
    const blob = createObjectURL.mock.calls[0]?.[0];
    expect(blob?.type).toBe("application/pdf");

    fireEvent.click(screen.getByRole("button", { name: "Download" }));
    expect(await screen.findByText("Download not available.")).toBeInTheDocument();
  });

  it("shows an empty run list", async () => {
    renderReports(user(), (url, method) => {
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return json(customer);
      }
      if (url.includes("/api/reports") && method === "GET" && !url.includes("/executions")) {
        return json([customerTransactions]);
      }
      if (url.includes("/reports/executions") && method === "GET") {
        return historyPage([]);
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByText("No runs yet.")).toBeInTheDocument();
  });

  it("polls a queued customer report until it succeeds", async () => {
    const executionId = "e1e1e1e1-e1e1-e1e1-e1e1-e1e1e1e1e1e1";
    let polls = 0;
    const { fetchMock } = await openGenerate((url, method) => {
      if (url.includes("/reports/request") && method === "POST") {
        return json({ id: executionId }, 202);
      }
      if (url.endsWith(`/reports/executions/${executionId}`) && method === "GET") {
        polls += 1;
        return json({
          ...succeededExecution,
          id: executionId,
          status: polls < 3 ? "Queued" : "Succeeded",
          asOf: undefined,
        });
      }
      if (url.includes("/reports/executions") && method === "GET") {
        return historyPage([
          {
            ...queuedExecution,
            id: executionId,
            triggerKind: "Manual",
          },
        ]);
      }
      return new Response("", { status: 404 });
    });

    vi.useFakeTimers();
    fireEvent.change(within(generateForm()).getByLabelText("From"), { target: { value: "2026-01-01" } });
    fireEvent.change(within(generateForm()).getByLabelText("To"), { target: { value: "2026-03-31" } });
    fireEvent.click(screen.getByRole("button", { name: "Generate now" }));
    await act(async () => {
      await vi.advanceTimersByTimeAsync(0);
    });
    await act(async () => {
      await vi.advanceTimersByTimeAsync(500);
    });

    const run = screen.getByRole("region", { name: "Run queued" });
    expect(within(run).getByText("Queued")).toBeInTheDocument();
    expect(polls).toBe(0);

    await act(async () => {
      await vi.advanceTimersByTimeAsync(2000);
    });
    expect(polls).toBe(1);
    await act(async () => {
      await vi.advanceTimersByTimeAsync(2000);
    });
    expect(polls).toBe(2);
    await act(async () => {
      await vi.advanceTimersByTimeAsync(2000);
    });
    expect(polls).toBe(3);
    expect(within(run).getByRole("button", { name: "Download" })).toBeInTheDocument();

    await act(async () => {
      await vi.advanceTimersByTimeAsync(10000);
    });
    expect(polls).toBe(3);
    const byId = fetchMock.mock.calls.filter(([input]) => {
      const url = input instanceof Request ? input.url : String(input);
      return url.includes(`/reports/executions/${executionId}`);
    });
    expect(byId).toHaveLength(3);
  });

  it("stops polling a report when the customer page unmounts", async () => {
    const executionId = "e1e1e1e1-e1e1-e1e1-e1e1-e1e1e1e1e1e1";
    let polls = 0;
    const { unmount } = await openGenerate((url, method) => {
      if (url.includes("/reports/request") && method === "POST") {
        return json({ id: executionId }, 202);
      }
      if (url.endsWith(`/reports/executions/${executionId}`) && method === "GET") {
        polls += 1;
        return json({ ...queuedExecution, id: executionId });
      }
      if (url.includes("/reports/executions") && method === "GET") {
        return historyPage([{ ...queuedExecution, id: executionId, triggerKind: "Manual" }]);
      }
      return new Response("", { status: 404 });
    });

    vi.useFakeTimers();
    fireEvent.change(within(generateForm()).getByLabelText("From"), { target: { value: "2026-01-01" } });
    fireEvent.change(within(generateForm()).getByLabelText("To"), { target: { value: "2026-03-31" } });
    fireEvent.click(screen.getByRole("button", { name: "Generate now" }));
    await act(async () => {
      await vi.advanceTimersByTimeAsync(0);
    });
    expect(screen.getByRole("region", { name: "Run queued" })).toBeInTheDocument();

    unmount();
    await vi.advanceTimersByTimeAsync(10000);
    expect(polls).toBe(0);
  });
});

describe("CustomerDetailPage FIF report (D114)", () => {
  const fifReport = {
    id: "7d2f6b48-1a9c-4e35-a7d0-5c8e3b1f9a44",
    code: "customer-fif",
    name: "FIF Report",
    function: "Foreign investment fund (FIF) figures of one customer for one New Zealand tax year.",
    scope: "Customer",
    allowedTriggers: ["manual"],
  };

  beforeEach(() => {
    vi.stubGlobal("fetch", vi.fn());
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  function at(instant: string) {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date(instant));
  }

  async function openFif(fetchImpl: (url: string, method: string) => Response | Promise<Response>) {
    const rendered = renderReports(user(), (url, method) => {
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return json(customer);
      }
      if (url.includes("/api/accounts") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.includes("/api/reports") && method === "GET" && !url.includes("/executions") && !url.includes("/schedules")) {
        return json([customerTransactions, fifReport]);
      }
      return fetchImpl(url, method);
    });
    await runReport("FIF Report");
    return rendered;
  }

  async function taxYearOptions() {
    await openSelect("Tax year");
    return screen.getAllByRole("option").map((option) => option.textContent);
  }

  it("offers on 1 April every tax year up to the one before, the latest first", async () => {
    at("2026-04-01T12:00:00Z");
    await openFif(() => new Response("", { status: 404 }));

    const options = await taxYearOptions();
    expect(options[0]).toBe("2025 (1 April 2024 to 31 March 2025)");
    expect(options).not.toContain("2026 (1 April 2025 to 31 March 2026)");
    expect(options[options.length - 1]).toBe("2009 (1 April 2008 to 31 March 2009)");
    expect(options).toHaveLength(17);
  });

  it("offers on 2 April the tax year that has just ended, selected", async () => {
    at("2026-04-02T00:30:00Z");
    await openFif(() => new Response("", { status: 404 }));

    expect(screen.getByLabelText("Tax year")).toHaveTextContent("2026 (1 April 2025 to 31 March 2026)");
    const options = await taxYearOptions();
    expect(options[0]).toBe("2026 (1 April 2025 to 31 March 2026)");
    expect(options).toHaveLength(18);
  });

  it("queues the report with the page's customer and the tax year as a number, and has no schedule form", async () => {
    at("2026-11-28T03:12:45Z");
    const { fetchMock } = await openFif((url, method) => {
      if (url.includes("/reports/request") && method === "POST") {
        return json({ id: "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee" }, 202);
      }
      if (url.includes("/reports/executions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByLabelText("Tax year")).toBeInTheDocument();
    expect(screen.queryByLabelText("Frequency")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Create schedule" })).not.toBeInTheDocument();
    expect(screen.queryByLabelText("From")).not.toBeInTheDocument();
    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));

    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    const request = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.url.includes("/reports/request"));
    expect(JSON.parse(await request!.clone().text())).toEqual({
      reportId: fifReport.id,
      parameters: { customerId, taxYear: 2026 },
    });
  });

  it("sends the tax year chosen", async () => {
    at("2026-11-28T03:12:45Z");
    const { fetchMock } = await openFif((url, method) => {
      if (url.includes("/reports/request") && method === "POST") {
        return json({ id: "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee" }, 202);
      }
      return new Response("", { status: 404 });
    });

    await chooseOption("Tax year", "2024 (1 April 2023 to 31 March 2024)");
    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));

    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    const request = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.url.includes("/reports/request"));
    expect(JSON.parse(await request!.clone().text())).toEqual({
      reportId: fifReport.id,
      parameters: { customerId, taxYear: 2024 },
    });
  });

  it("shows a 400 at the form with the server's message", async () => {
    at("2026-11-28T03:12:45Z");
    await openFif((url, method) => {
      if (url.includes("/reports/request") && method === "POST") {
        return json({ errors: { customerId: ["A FIF report is made for a customer whose tax residency is New Zealand."] } }, 400);
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByLabelText("Tax year")).toBeInTheDocument();
    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));

    expect(
      await within(generateForm()).findByText("A FIF report is made for a customer whose tax residency is New Zealand."),
    ).toBeInTheDocument();
    expect(screen.queryByRole("region", { name: "Run queued" })).not.toBeInTheDocument();
  });

  it("shows Tax year in the History summary", async () => {
    renderReports(user(), (url, method) => {
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return json(customer);
      }
      if (url.includes("/api/reports") && method === "GET" && !url.includes("/executions") && !url.includes("/schedules")) {
        return json([fifReport]);
      }
      if (url.includes("/reports/executions") && method === "GET") {
        return json({
          items: [
            {
              id: "e1e1e1e1-e1e1-e1e1-e1e1-e1e1e1e1e1e1",
              reportId: fifReport.id,
              reportName: fifReport.name,
              status: "Succeeded",
              triggerKind: "Manual",
              created: "2026-11-28T03:12:40Z",
              parameters: { customerId, taxYear: 2026 },
            },
          ],
          page: 1,
          pageSize: 20,
          totalCount: 1,
        });
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByText("Tax year 2026")).toBeInTheDocument();
  });

  function generateForm() {
    return screen.getByRole("button", { name: "Generate now" }).closest("form") as HTMLElement;
  }
});

describe("CustomerDetailPage Tax Year Income Summary (D115)", () => {
  const fifReport = {
    id: "7d2f6b48-1a9c-4e35-a7d0-5c8e3b1f9a44",
    code: "customer-fif",
    name: "FIF Report",
    function: "Foreign investment fund (FIF) figures of one customer for one New Zealand tax year.",
    scope: "Customer",
    allowedTriggers: ["manual"],
  };
  const incomeReport = {
    id: "4b6e2d91-3f7a-4c18-9d52-8a1e7c0b6f55",
    code: "customer-income-summary",
    name: "Tax Year Income Summary",
    function: "Dividends and interest paid to one customer in one New Zealand tax year.",
    scope: "Customer",
    allowedTriggers: ["manual"],
  };

  beforeEach(() => {
    vi.stubGlobal("fetch", vi.fn());
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-11-28T03:12:45Z"));
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  function render(fetchImpl: (url: string, method: string) => Response | Promise<Response>) {
    return renderReports(user(), (url, method) => {
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return json(customer);
      }
      if (url.includes("/api/accounts") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.includes("/api/reports") && method === "GET" && !url.includes("/executions") && !url.includes("/schedules")) {
        return json([customerTransactions, fifReport, incomeReport]);
      }
      return fetchImpl(url, method);
    });
  }

  function queued(url: string, method: string) {
    if (url.includes("/reports/request") && method === "POST") {
      return json({ id: "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee" }, 202);
    }
    if (url.includes("/reports/executions") && method === "GET") {
      return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
    }
    return new Response("", { status: 404 });
  }

  async function requestBody(fetchMock: ReturnType<typeof vi.fn>) {
    const request = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.url.includes("/reports/request"));
    return JSON.parse(await request!.clone().text());
  }

  it("offers the tax year form for the report, queues it with the page's customer, and has no schedule form", async () => {
    const { fetchMock } = render(queued);
    await runReport("Tax Year Income Summary");

    expect(await screen.findByLabelText("Tax year")).toHaveTextContent("2026 (1 April 2025 to 31 March 2026)");
    expect(screen.queryByLabelText("Frequency")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Create schedule" })).not.toBeInTheDocument();
    expect(screen.queryByLabelText("From")).not.toBeInTheDocument();
    expect(screen.queryByText("parameters not available in this version")).not.toBeInTheDocument();
    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));

    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    expect(await requestBody(fetchMock)).toEqual({
      reportId: incomeReport.id,
      parameters: { customerId, taxYear: 2026 },
    });
  });

  it("leaves the FIF Report's form as it is", async () => {
    const { fetchMock } = render(queued);
    await runReport("FIF Report");

    expect(await screen.findByLabelText("Tax year")).toBeInTheDocument();
    await chooseOption("Tax year", "2025 (1 April 2024 to 31 March 2025)");
    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));

    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    expect(await requestBody(fetchMock)).toEqual({
      reportId: fifReport.id,
      parameters: { customerId, taxYear: 2025 },
    });
  });

  it("shows a 400 at the form with the server's message", async () => {
    render((url, method) => {
      if (url.includes("/reports/request") && method === "POST") {
        return json({ errors: { taxYear: ["Tax year 2027 can be reported from 2 April 2027."] } }, 400);
      }
      return new Response("", { status: 404 });
    });
    await runReport("Tax Year Income Summary");

    expect(await screen.findByLabelText("Tax year")).toBeInTheDocument();
    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));

    expect(await within(generateForm()).findByText("Tax year 2027 can be reported from 2 April 2027.")).toBeInTheDocument();
    expect(screen.queryByRole("region", { name: "Run queued" })).not.toBeInTheDocument();
  });

  it("shows Tax year in the History summary", async () => {
    render((url, method) => {
      if (url.includes("/reports/executions") && method === "GET") {
        return json({
          items: [
            {
              id: "e2e2e2e2-e2e2-e2e2-e2e2-e2e2e2e2e2e2",
              reportId: incomeReport.id,
              reportName: incomeReport.name,
              status: "Succeeded",
              triggerKind: "Manual",
              created: "2026-11-28T03:12:40Z",
              parameters: { customerId, taxYear: 2026 },
            },
          ],
          page: 1,
          pageSize: 20,
          totalCount: 1,
        });
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByText("Tax year 2026")).toBeInTheDocument();
  });

  function generateForm() {
    return screen.getByRole("button", { name: "Generate now" }).closest("form") as HTMLElement;
  }
});

describe("CustomerDetailPage Performance Report (D116)", () => {
  const performanceReport = {
    id: "2c8f5a36-9e1d-4b74-8a63-1f5d9c2e7b66",
    code: "customer-performance",
    name: "Performance Report",
    function: "The returns of one customer over a period of days.",
    scope: "Customer",
    allowedTriggers: ["manual", "scheduled"],
  };

  beforeEach(() => {
    vi.stubGlobal("fetch", vi.fn());
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  // Sunday 6 December 2026 in UTC: the last final day is Friday 4 December.
  function atSixDecember() {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-12-06T10:00:00Z"));
  }

  async function openPerformance(fetchImpl: (url: string, method: string) => Response | Promise<Response>) {
    const rendered = renderReports(user(), (url, method) => {
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return json(customer);
      }
      if (url.includes("/api/accounts") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.includes("/api/reports") && method === "GET" && !url.includes("/executions") && !url.includes("/schedules")) {
        return json([customerTransactions, performanceReport]);
      }
      return fetchImpl(url, method);
    });
    await runReport("Performance Report");
    return rendered;
  }

  function queuing(url: string, method: string) {
    if (url.includes("/reports/request") && method === "POST") {
      return json({ id: "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee" }, 202);
    }
    if (url.includes("/reports/executions") && method === "GET") {
      return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
    }
    return new Response("", { status: 404 });
  }

  async function sentParameters(fetchMock: ReturnType<typeof vi.fn>) {
    const request = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.url.includes("/reports/request"));
    return JSON.parse(await request!.clone().text());
  }

  function generateForm() {
    return screen.getByRole("button", { name: "Generate now" }).closest("form") as HTMLElement;
  }

  it("selects Last 12 months, says its dates, sends them with the page's customer, and has no schedule form", async () => {
    atSixDecember();
    const { fetchMock } = await openPerformance(queuing);

    expect(await screen.findByLabelText("Period")).toHaveTextContent("Last 12 months");
    expect(within(generateForm()).getByText("2025-12-05 to the last valued day")).toBeInTheDocument();
    expect(screen.queryByLabelText("Frequency")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Create schedule" })).not.toBeInTheDocument();
    expect(screen.queryByLabelText("From")).not.toBeInTheDocument();
    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));

    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    expect(await sentParameters(fetchMock)).toEqual({
      reportId: performanceReport.id,
      parameters: { customerId, from: "2025-12-05" },
    });
  });

  it.each([
    ["This year so far", "2026-01-01 to the last valued day", { from: "2026-01-01" }],
    ["Last month", "2026-11-01 to 2026-11-30", { from: "2026-11-01", to: "2026-11-30" }],
    ["Last quarter", "2026-07-01 to 2026-09-30", { from: "2026-07-01", to: "2026-09-30" }],
    ["Since the first day", "The first valued day to the last valued day", {}],
  ])("sends the dates of %s", async (choice, line, dates) => {
    atSixDecember();
    const { fetchMock } = await openPerformance(queuing);

    await chooseOption("Period", choice);
    expect(within(generateForm()).getByText(line)).toBeInTheDocument();
    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));

    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    expect(await sentParameters(fetchMock)).toEqual({
      reportId: performanceReport.id,
      parameters: { customerId, ...dates },
    });
  });

  it("Choose dates shows From and To, both required, with no date after the last final day", async () => {
    atSixDecember();
    const { fetchMock } = await openPerformance(queuing);

    await chooseOption("Period", "Choose dates");
    const from = screen.getByLabelText("From");
    const to = screen.getByLabelText("To");
    for (const input of [from, to]) {
      expect(input).toBeRequired();
      expect(input).toHaveAttribute("max", "2026-12-04");
    }
    fireEvent.change(from, { target: { value: "2026-01-01" } });
    fireEvent.change(to, { target: { value: "2026-03-31" } });
    expect(within(generateForm()).getByText("2026-01-01 to 2026-03-31")).toBeInTheDocument();
    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));

    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    expect(await sentParameters(fetchMock)).toEqual({
      reportId: performanceReport.id,
      parameters: { customerId, from: "2026-01-01", to: "2026-03-31" },
    });
  });

  it("shows a 400 at the form with the server's message", async () => {
    atSixDecember();
    await openPerformance((url, method) => {
      if (url.includes("/reports/request") && method === "POST") {
        return json({ errors: { customerId: ["A performance report is made for a customer with an account held on the platform."] } }, 400);
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByLabelText("Period")).toBeInTheDocument();
    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));

    expect(
      await within(generateForm()).findByText("A performance report is made for a customer with an account held on the platform."),
    ).toBeInTheDocument();
    expect(screen.queryByRole("region", { name: "Run queued" })).not.toBeInTheDocument();
  });

  it("shows the period of each form of the snapshot in the History summary", async () => {
    const run = (id: string, parameters: Record<string, unknown>) => ({
      id,
      reportId: performanceReport.id,
      reportName: performanceReport.name,
      status: "Succeeded",
      triggerKind: "Manual",
      created: "2026-12-06T10:00:00Z",
      parameters: { customerId, ...parameters },
    });
    renderReports(user(), (url, method) => {
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return json(customer);
      }
      if (url.includes("/api/reports") && method === "GET" && !url.includes("/executions") && !url.includes("/schedules")) {
        return json([performanceReport]);
      }
      if (url.includes("/reports/executions") && method === "GET") {
        return json({
          items: [
            run("e1e1e1e1-e1e1-e1e1-e1e1-e1e1e1e1e1e1", { from: "2026-01-01", to: "2026-03-31" }),
            run("e2e2e2e2-e2e2-e2e2-e2e2-e2e2e2e2e2e2", { from: "2025-12-05" }),
            run("e3e3e3e3-e3e3-e3e3-e3e3-e3e3e3e3e3e3", {}),
          ],
          page: 1,
          pageSize: 20,
          totalCount: 3,
        });
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByText("2026-01-01 to 2026-03-31")).toBeInTheDocument();
    expect(screen.getByText("From 2025-12-05")).toBeInTheDocument();
    expect(screen.getByText("Since the first day")).toBeInTheDocument();
  });
});

describe("CustomerDetailPage closed tax year in the tax year form (adviser-portal-closed-tax-year TY1-TY6)", () => {
  const fifReport = {
    id: "7d2f6b48-1a9c-4e35-a7d0-5c8e3b1f9a44",
    code: "customer-fif",
    name: "FIF Report",
    function: "Foreign investment fund (FIF) figures of one customer for one New Zealand tax year.",
    scope: "Customer",
    allowedTriggers: ["manual"],
  };
  const incomeReport = {
    id: "4b6e2d91-3f7a-4c18-9d52-8a1e7c0b6f55",
    code: "customer-income-summary",
    name: "Tax Year Income Summary",
    function: "Dividends and interest paid to one customer in one New Zealand tax year.",
    scope: "Customer",
    allowedTriggers: ["manual"],
  };
  const closedLine =
    "Tax year 2026 is closed: the ledger is closed through 2026-03-31 UTC. While it stays closed, no transaction of this tax year can be entered, changed in date or reversed. The report says so.";
  const openLine =
    "Tax year 2026 is not closed: the ledger is closed through 2026-02-28 UTC, and this tax year ends on 31 March 2026. A report made later can differ, when a transaction is entered, changed in date or reversed. The report says so.";
  const noCloseLine =
    "Tax year 2026 is not closed: no period is closed. A report made later can differ, when a transaction is entered, changed in date or reversed. The report says so.";

  beforeEach(() => {
    vi.stubGlobal("fetch", vi.fn());
    // 10 April 2026: tax year 2026 is the latest the form offers.
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-04-10T03:00:00Z"));
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  type Tenant = { closedThrough: string | null } | "pending" | "failed";

  function tenantItem(closedThrough: string | null) {
    return {
      id: customer.tenantId,
      name: "North Advisory",
      code: "north-advisory",
      reportingCurrency: "NZD",
      allowedCustodyModes: ["External", "Custodial"],
      clientMoneyCurrencies: [],
      isActive: true,
      rowVersion: "AAAA",
      created: "2026-01-01T00:00:00Z",
      closedThrough,
    };
  }

  function render(tenant: Tenant, me: CurrentUser = user()) {
    return renderReports(me, (url, method) => {
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return json(customer);
      }
      if (url.endsWith("/tenants/by-code/north-advisory") && method === "GET") {
        if (tenant === "pending") {
          return new Promise<Response>(() => {});
        }
        if (tenant === "failed") {
          return new Response("", { status: 500 });
        }
        return json(tenantItem(tenant.closedThrough));
      }
      if (url.includes("/api/accounts") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.includes("/api/reports") && method === "GET" && !url.includes("/executions") && !url.includes("/schedules")) {
        return json([customerTransactions, fifReport, incomeReport]);
      }
      if (url.includes("/reports/request") && method === "POST") {
        return json({ id: "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee" }, 202);
      }
      if (url.includes("/reports/executions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      return new Response("", { status: 404 });
    });
  }

  function tenantReads(fetchMock: ReturnType<typeof vi.mocked<typeof fetch>>) {
    return fetchMock.mock.calls
      .map(([input]) => (typeof input === "string" ? input : input instanceof Request ? input.url : String(input)))
      .filter((url) => url.includes("/tenants/by-code/"));
  }

  async function taxYearOptions() {
    await openSelect("Tax year");
    const options = screen.getAllByRole("option").map((option) => option.textContent);
    fireEvent.keyDown(document.activeElement ?? document.body, { key: "Escape" });
    return options;
  }

  function generateForm() {
    return screen.getByRole("button", { name: "Generate now" }).closest("form") as HTMLElement;
  }

  it("reads the Tenant item again when the FIF Report or the Income Summary is selected, and not for Customer Transactions (TY1)", async () => {
    const { fetchMock } = render({ closedThrough: "2026-03-31" });
    await runReport("Customer Transactions");
    expect(await screen.findByRole("button", { name: "Generate now" })).toBeInTheDocument();
    expect(screen.queryByLabelText("Tax year")).not.toBeInTheDocument();
    expect(tenantReads(fetchMock)).toEqual([]);
    expect(screen.queryByText(/^Tax year \d{4} is/)).not.toBeInTheDocument();

    await runReport("FIF Report");
    expect(await screen.findByText(closedLine)).toBeInTheDocument();
    expect(tenantReads(fetchMock)).toHaveLength(1);

    await runReport("Tax Year Income Summary");
    await waitFor(() => expect(tenantReads(fetchMock)).toHaveLength(2));
    expect(await screen.findByText(closedLine)).toBeInTheDocument();
    expect(fetchMock.mock.calls.some(([input]) => String(input instanceof Request ? input.url : input).includes("/tax-years/"))).toBe(false);
  });

  it("marks tax year 2026 and every earlier one closed with the close date 31 March 2026 (TY2)", async () => {
    render({ closedThrough: "2026-03-31" });
    await runReport("FIF Report");
    await screen.findByText(closedLine);

    const options = await taxYearOptions();
    expect(options[0]).toBe("2026 (1 April 2025 to 31 March 2026), closed");
    expect(options[1]).toBe("2025 (1 April 2024 to 31 March 2025), closed");
    expect(options.every((option) => option!.endsWith(", closed"))).toBe(true);
  });

  it("does not mark tax year 2026 with the close date 30 March 2026, and marks 2025 (TY2)", async () => {
    render({ closedThrough: "2026-03-30" });
    await runReport("FIF Report");
    await screen.findByText(/^Tax year 2026 is not closed/);

    const options = await taxYearOptions();
    expect(options[0]).toBe("2026 (1 April 2025 to 31 March 2026)");
    expect(options[1]).toBe("2025 (1 April 2024 to 31 March 2025), closed");
  });

  it("marks no tax year with no close date (TY2)", async () => {
    render({ closedThrough: null });
    await runReport("FIF Report");
    await screen.findByText(noCloseLine);

    const options = await taxYearOptions();
    expect(options.some((option) => option!.endsWith(", closed"))).toBe(false);
  });

  it("says under the select whether the selected tax year is closed, and follows the selection (TY3)", async () => {
    render({ closedThrough: "2026-02-28" });
    await runReport("FIF Report");

    expect(await screen.findByText(openLine)).toBeInTheDocument();
    await chooseOption("Tax year", "2025 (1 April 2024 to 31 March 2025), closed");
    expect(
      await screen.findByText(
        "Tax year 2025 is closed: the ledger is closed through 2026-02-28 UTC. While it stays closed, no transaction of this tax year can be entered, changed in date or reversed. The report says so.",
      ),
    ).toBeInTheDocument();
    expect(screen.queryByText(openLine)).not.toBeInTheDocument();
  });

  it.each([
    [{ closedThrough: "2026-03-31" }, closedLine],
    [{ closedThrough: "2026-02-28" }, openLine],
    [{ closedThrough: null }, noCloseLine],
  ])("links a TenantAdmin to the Period close page after the line (TY4)", async (tenant, line) => {
    render(tenant);
    await runReport("FIF Report");
    await screen.findByText(line);

    expect(within(generateForm()).getByRole("link", { name: "Period close" })).toHaveAttribute("href", "/period-close");
  });

  it("gives an Adviser the line and no link (TY4)", async () => {
    render({ closedThrough: "2026-03-31" }, user({ role: "adviser", adviserId: "abababab-abab-abab-abab-abababababab" }));
    await runReport("FIF Report");
    await screen.findByText(closedLine);

    expect(within(generateForm()).queryByRole("link", { name: "Period close" })).not.toBeInTheDocument();
  });

  it.each([
    ["a closed tax year", "2026-03-31", closedLine],
    ["a tax year that is not closed", "2026-02-28", openLine],
  ])("generates %s with no step in between (TY5)", async (_case, closedThrough, line) => {
    const { fetchMock } = render({ closedThrough });
    await runReport("FIF Report");
    await screen.findByText(line);

    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));

    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    const request = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.url.includes("/reports/request"));
    expect(JSON.parse(await request!.clone().text())).toEqual({
      reportId: fifReport.id,
      parameters: { customerId, taxYear: 2026 },
    });
  });

  it.each([["pending" as const], ["failed" as const]])(
    "shows no mark and no line while the Tenant item is %s, and Generate works (TY6)",
    async (tenant) => {
      render(tenant);
      await runReport("FIF Report");
      expect(await screen.findByLabelText("Tax year")).toBeInTheDocument();
      await new Promise((resolve) => setTimeout(resolve, 50));

      expect(screen.queryByText(/^Tax year \d{4} is/)).not.toBeInTheDocument();
      const options = await taxYearOptions();
      expect(options.some((option) => option!.endsWith(", closed"))).toBe(false);
      fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));
      expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    },
  );
});

describe("CustomerDetailPage report widths (adviser-portal-control-widths CW2, CW5)", () => {
  const fifReport = {
    id: "7d2f6b48-1a9c-4e35-a7d0-5c8e3b1f9a44",
    code: "customer-fif",
    name: "FIF Report",
    function: "Foreign investment fund (FIF) figures of one customer for one New Zealand tax year.",
    scope: "Customer",
    allowedTriggers: ["manual"],
  };

  beforeEach(() => {
    vi.stubGlobal("fetch", vi.fn());
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  function formOf(button: string) {
    return screen.getByRole("button", { name: button }).closest("form") as HTMLElement;
  }

  async function open(report: string) {
    renderReports(user(), (url, method) => {
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return json(customer);
      }
      if (url.includes("/api/accounts") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.includes("/reports/schedules") && method === "GET") {
        return json([]);
      }
      if (url.includes("/reports/executions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.includes("/api/reports") && method === "GET") {
        return json([customerTransactions, fifReport]);
      }
      return new Response("", { status: 404 });
    });
    await runReport(report);
  }

  it("gives the dates of Customer Transactions short fields, with its action a form-actions", async () => {
    await open("Customer Transactions");

    expect(notStandard(formOf("Generate now"))).toEqual({ From: "short", To: "short" });
    expect(formActions(formOf("Generate now"))).toEqual([["Generate now"]]);
  });

  it("gives the tax year of the FIF Report a short field, with its action a form-actions", async () => {
    await open("FIF Report");

    expect(notStandard(formOf("Generate now"))).toEqual({ "Tax year": "short" });
    expect(formActions(formOf("Generate now"))).toEqual([["Generate now"]]);
  });

  it("gives the report of the schedule form a long field and its time a short field, with its actions a form-actions", async () => {
    await open("Customer Transactions");

    const form = await newSchedule();
    expect(notStandard(form)).toEqual({ Report: "long", Time: "short" });
    expect(formActions(form)).toEqual([["Create schedule", "Cancel"]]);
  });
});

describe("CustomerDetailPage a period in a schedule (D119)", () => {
  const performanceReport = {
    id: "2c8f5a36-9e1d-4b74-8a63-1f5d9c2e7b66",
    code: "customer-performance",
    name: "Performance Report",
    function: "The returns of one customer over a period of days.",
    scope: "Customer",
    allowedTriggers: ["manual", "scheduled"],
  };

  beforeEach(() => {
    vi.stubGlobal("fetch", vi.fn());
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  function open(
    schedules: unknown[],
    write: (url: string, method: string, body: string | undefined) => Response | undefined = () => undefined,
  ) {
    const writes: Array<{ method: string; body: unknown }> = [];
    renderReports(user(), (url, method, body) => {
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return json(customer);
      }
      if (url.includes("/api/accounts") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.includes("/reports/schedules") && method === "GET") {
        return json(schedules);
      }
      if (url.includes("/reports/executions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.includes("/api/reports") && method === "GET") {
        return json([customerTransactions, performanceReport]);
      }
      if (url.includes("/reports/schedules") && (method === "POST" || method === "PUT")) {
        writes.push({ method, body: JSON.parse(body ?? "{}") });
        return write(url, method, body) ?? (method === "POST" ? json({ id: "ssssssss-ssss-ssss-ssss-ssssssssssss" }, 201) : new Response(null, { status: 204 }));
      }
      return new Response("", { status: 404 });
    });
    return writes;
  }

  it("offers the Performance Report in New schedule, with a period and a run day and no dates", async () => {
    const writes = open([]);

    const form = await newSchedule("Performance Report");
    const fields = within(form);
    expect(fields.getByLabelText("Period")).toHaveTextContent("Last month");
    expect(fields.getByText("Each run covers the calendar month before the day it runs. Days are UTC days.")).toBeInTheDocument();
    expect(fields.getByLabelText("Run on day")).toHaveTextContent("3");
    expect(
      fields.getByText("The day of the month after the period ends. A period can be reported from the 3rd day, when its prices are final."),
    ).toBeInTheDocument();
    expect(fields.getByText("Times are sent as chosen. The server interprets the schedule in UTC.")).toBeInTheDocument();
    expect(fields.queryByLabelText("Frequency")).not.toBeInTheDocument();
    expect(fields.queryByLabelText("From")).not.toBeInTheDocument();
    expect(fields.queryByLabelText("To")).not.toBeInTheDocument();
    expect(fields.queryByLabelText("Include closed accounts")).not.toBeInTheDocument();
    fireEvent.click(fields.getByRole("button", { name: "Create schedule" }));

    expect(await screen.findByText("Schedule saved")).toBeInTheDocument();
    expect(writes).toEqual([
      {
        method: "POST",
        body: {
          reportId: performanceReport.id,
          parameters: { customerId, period: "LastMonth" },
          cron: "0 9 3 * *",
          isActive: true,
        },
      },
    ]);
  });

  it.each([
    ["Last month", "LastMonth", "month", "30 8 5 * *"],
    ["Last quarter", "LastQuarter", "quarter", "30 8 5 1,4,7,10 *"],
    ["Last half year", "LastHalfYear", "half year", "30 8 5 1,7 *"],
    ["Last year", "LastYear", "year", "30 8 5 1 *"],
  ])("sends %s of Customer Transactions as %s with the cron of the day, and no dates", async (label, period, unit, cron) => {
    const writes = open([]);

    const form = await newSchedule("Customer Transactions");
    const fields = within(form);
    expect(fields.queryByLabelText("From")).not.toBeInTheDocument();
    expect(fields.queryByLabelText("Frequency")).not.toBeInTheDocument();
    await chooseOption("Period", label, fields);
    expect(fields.getByText(`Each run covers the calendar ${unit} before the day it runs. Days are UTC days.`)).toBeInTheDocument();
    await chooseOption("Run on day", "5", fields);
    fireEvent.change(fields.getByLabelText("Time"), { target: { value: "08:30" } });
    fireEvent.click(fields.getByLabelText("Include closed accounts"));
    fireEvent.click(fields.getByRole("button", { name: "Create schedule" }));

    expect(await screen.findByText("Schedule saved")).toBeInTheDocument();
    expect(writes[0].body).toEqual({
      reportId: customerTransactions.id,
      parameters: { customerId, period, includeClosedAccounts: true },
      cron,
      isActive: true,
    });
  });

  it("offers the days 3 to 28 to run on", async () => {
    open([]);

    const form = await newSchedule("Customer Transactions");
    await openSelect("Run on day", within(form));

    const days = screen.getAllByRole("option").map((option) => option.textContent);
    expect(days).toEqual(Array.from({ length: 26 }, (_, index) => String(index + 3)));
  });

  it("opens a schedule with a period with its values, and a day outside 3 to 28 as 3", async () => {
    const writes = open([
      {
        id: "ssssssss-ssss-ssss-ssss-ssssssssssss",
        reportId: performanceReport.id,
        reportName: performanceReport.name,
        parameters: { customerId, period: "LastHalfYear" },
        cron: "15 7 12 1,7 *",
        isActive: true,
        rowVersion: "AAAA",
      },
      {
        id: "tttttttt-tttt-tttt-tttt-tttttttttttt",
        reportId: customerTransactions.id,
        reportName: customerTransactions.name,
        parameters: { customerId, period: "LastQuarter", includeClosedAccounts: false },
        cron: "0 9 1 1,4,7,10 *",
        isActive: true,
        rowVersion: "BBBB",
      },
    ]);

    const table = await screen.findByRole("table", { name: "Schedules" });
    const rows = within(table).getAllByRole("row").slice(1);
    fireEvent.click(within(rows[0]).getByRole("button", { name: "Edit" }));
    let form = (await screen.findByRole("button", { name: "Save schedule" })).closest("form") as HTMLElement;
    expect(within(form).getByLabelText("Period")).toHaveTextContent("Last half year");
    expect(within(form).getByLabelText("Run on day")).toHaveTextContent("12");
    expect(within(form).getByLabelText("Time")).toHaveValue("07:15");
    fireEvent.click(within(form).getByRole("button", { name: "Save schedule" }));
    await waitFor(() => expect(writes).toHaveLength(1));
    expect(writes[0].body).toEqual({
      reportId: performanceReport.id,
      parameters: { customerId, period: "LastHalfYear" },
      cron: "15 7 12 1,7 *",
      isActive: true,
      rowVersion: "AAAA",
    });

    fireEvent.click(within(rows[1]).getByRole("button", { name: "Edit" }));
    form = (await screen.findByRole("button", { name: "Save schedule" })).closest("form") as HTMLElement;
    expect(within(form).getByLabelText("Period")).toHaveTextContent("Last quarter");
    expect(within(form).getByLabelText("Run on day")).toHaveTextContent("3");
  });

  it("opens a Customer Transactions schedule with two dates as Last month, says what it reports, and sends no dates", async () => {
    const writes = open([
      {
        id: "ssssssss-ssss-ssss-ssss-ssssssssssss",
        reportId: customerTransactions.id,
        reportName: customerTransactions.name,
        parameters: { customerId, from: "2026-01-01", to: "2026-03-31", includeClosedAccounts: false },
        cron: "0 9 * * *",
        isActive: true,
        rowVersion: "AAAA",
      },
    ]);

    fireEvent.click(await screen.findByRole("button", { name: "Edit" }));
    const form = (await screen.findByRole("button", { name: "Save schedule" })).closest("form") as HTMLElement;
    expect(within(form).getByLabelText("Period")).toHaveTextContent("Last month");
    expect(
      within(form).getByText("This schedule reports 2026-01-01 to 2026-03-31 on every run. Saving replaces the dates with the period."),
    ).toBeInTheDocument();
    expect(within(form).getByLabelText("Run on day")).toHaveTextContent("3");
    expect(within(form).getByLabelText("Time")).toHaveValue("09:00");
    fireEvent.click(within(form).getByRole("button", { name: "Save schedule" }));

    await waitFor(() => expect(writes).toHaveLength(1));
    expect(writes[0].body).toEqual({
      reportId: customerTransactions.id,
      parameters: { customerId, period: "LastMonth", includeClosedAccounts: false },
      cron: "0 9 3 * *",
      isActive: true,
      rowVersion: "AAAA",
    });
  });

  it("reads the frequency and the period of a schedule with a period in the table", async () => {
    open([
      {
        id: "ssssssss-ssss-ssss-ssss-ssssssssssss",
        reportId: performanceReport.id,
        reportName: performanceReport.name,
        parameters: { customerId, period: "LastQuarter" },
        cron: "0 9 3 1,4,7,10 *",
        isActive: true,
        rowVersion: "AAAA",
      },
      {
        id: "tttttttt-tttt-tttt-tttt-tttttttttttt",
        reportId: customerTransactions.id,
        reportName: customerTransactions.name,
        parameters: { customerId, period: "LastYear", includeClosedAccounts: false },
        cron: "30 6 10 1 *",
        isActive: true,
        rowVersion: "BBBB",
      },
      {
        id: "uuuuuuuu-uuuu-uuuu-uuuu-uuuuuuuuuuuu",
        reportId: customerTransactions.id,
        reportName: customerTransactions.name,
        parameters: { customerId, from: "2026-01-01", to: "2026-03-31", includeClosedAccounts: false },
        cron: "0 9 * * 1",
        isActive: true,
        rowVersion: "CCCC",
      },
    ]);

    const rows = await reportRows("Schedules");
    expect(rows.map((row) => row.slice(0, 3))).toEqual([
      ["Performance Report", "day 3 of each quarter at 09:00", "Last quarter"],
      ["Customer Transactions", "day 10 of each year at 06:30", "Last year"],
      ["Customer Transactions", "every Monday at 09:00", "2026-01-01 to 2026-03-31"],
    ]);
  });

  it("shows the server's message of a 400 at the form", async () => {
    open([], () =>
      json(
        {
          title: "One or more validation errors occurred.",
          status: 400,
          errors: { customerId: ["A performance report is made for a customer with an account held on the platform."] },
        },
        400,
      ),
    );

    const form = await newSchedule("Performance Report");
    fireEvent.click(within(form).getByRole("button", { name: "Create schedule" }));

    expect(
      await within(form).findByText("A performance report is made for a customer with an account held on the platform."),
    ).toBeInTheDocument();
    expect(screen.queryByText("Schedule saved")).not.toBeInTheDocument();
  });
});

describe("CustomerDetailPage Customer Statement (D120)", () => {
  const statementReport = {
    id: "9a3d7e15-5c2b-4f80-b6e4-3d1f8a0c2e77",
    code: "customer-statement",
    name: "Customer Statement",
    function: "What the firm held for one customer on the platform at the end of a period and everything that happened in it.",
    scope: "Customer",
    allowedTriggers: ["manual", "scheduled"],
  };

  beforeEach(() => {
    vi.stubGlobal("fetch", vi.fn());
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  // Sunday 6 December 2026 in UTC: the last final day is Friday 4 December.
  function atSixDecember() {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-12-06T10:00:00Z"));
  }

  function base(url: string, method: string) {
    if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
      return json(customer);
    }
    if (url.includes("/api/accounts") && method === "GET") {
      return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
    }
    if (url.includes("/api/reports") && method === "GET" && !url.includes("/executions") && !url.includes("/schedules")) {
      return json([customerTransactions, statementReport]);
    }
    return null;
  }

  async function openStatement(fetchImpl: (url: string, method: string) => Response | Promise<Response>) {
    const rendered = renderReports(user(), (url, method) => base(url, method) ?? fetchImpl(url, method));
    await runReport("Customer Statement");
    return rendered;
  }

  function queuing(url: string, method: string) {
    if (url.includes("/reports/request") && method === "POST") {
      return json({ id: "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee" }, 202);
    }
    if (url.includes("/reports/executions") && method === "GET") {
      return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
    }
    return new Response("", { status: 404 });
  }

  async function sentParameters(fetchMock: ReturnType<typeof vi.fn>) {
    const request = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.url.includes("/reports/request"));
    return JSON.parse(await request!.clone().text());
  }

  function generateForm() {
    return screen.getByRole("button", { name: "Generate now" }).closest("form") as HTMLElement;
  }

  it("selects Last quarter, says its dates and sends both with the page's customer", async () => {
    atSixDecember();
    const { fetchMock } = await openStatement(queuing);

    expect(await screen.findByLabelText("Period")).toHaveTextContent("Last quarter");
    expect(within(generateForm()).getByText("2026-07-01 to 2026-09-30")).toBeInTheDocument();
    expect(screen.queryByLabelText("From")).not.toBeInTheDocument();
    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));

    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    expect(await sentParameters(fetchMock)).toEqual({
      reportId: statementReport.id,
      parameters: { customerId, from: "2026-07-01", to: "2026-09-30" },
    });
  });

  it.each([
    ["Last half year", "2026-01-01", "2026-06-30"],
    ["Last month", "2026-11-01", "2026-11-30"],
    ["Last year", "2025-01-01", "2025-12-31"],
  ])("sends the two days of %s", async (choice, from, to) => {
    atSixDecember();
    const { fetchMock } = await openStatement(queuing);

    await chooseOption("Period", choice);
    expect(within(generateForm()).getByText(`${from} to ${to}`)).toBeInTheDocument();
    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));

    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    expect(await sentParameters(fetchMock)).toEqual({ reportId: statementReport.id, parameters: { customerId, from, to } });
  });

  it("Choose dates shows From and To, both required, with no date after the last final day", async () => {
    atSixDecember();
    const { fetchMock } = await openStatement(queuing);

    await chooseOption("Period", "Choose dates");
    const from = screen.getByLabelText("From");
    const to = screen.getByLabelText("To");
    for (const input of [from, to]) {
      expect(input).toBeRequired();
      expect(input).toHaveAttribute("max", "2026-12-04");
    }
    fireEvent.change(from, { target: { value: "2026-04-01" } });
    fireEvent.change(to, { target: { value: "2026-06-30" } });
    expect(within(generateForm()).getByText("2026-04-01 to 2026-06-30")).toBeInTheDocument();
    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));

    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    expect(await sentParameters(fetchMock)).toEqual({
      reportId: statementReport.id,
      parameters: { customerId, from: "2026-04-01", to: "2026-06-30" },
    });
  });

  it("shows a 400 at the form with the server's message", async () => {
    atSixDecember();
    await openStatement((url, method) => {
      if (url.includes("/reports/request") && method === "POST") {
        return json({ errors: { customerId: ["A statement is made for a customer with an account held on the platform."] } }, 400);
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByLabelText("Period")).toBeInTheDocument();
    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));

    expect(
      await within(generateForm()).findByText("A statement is made for a customer with an account held on the platform."),
    ).toBeInTheDocument();
    expect(screen.queryByRole("region", { name: "Run queued" })).not.toBeInTheDocument();
  });

  it("offers the statement in New schedule with Last quarter selected, and sends its period and no dates", async () => {
    const writes: Array<{ method: string; body: unknown }> = [];
    renderReports(user(), (url, method, body) => {
      const answer = base(url, method);
      if (answer) {
        return answer;
      }
      if (url.includes("/reports/schedules") && method === "GET") {
        return json([]);
      }
      if (url.includes("/reports/executions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.includes("/reports/schedules") && method === "POST") {
        writes.push({ method, body: JSON.parse(body ?? "{}") });
        return json({ id: "ssssssss-ssss-ssss-ssss-ssssssssssss" }, 201);
      }
      return new Response("", { status: 404 });
    });

    const form = await newSchedule("Customer Statement");
    const fields = within(form);
    expect(fields.getByLabelText("Period")).toHaveTextContent("Last quarter");
    expect(fields.queryByLabelText("From")).not.toBeInTheDocument();
    expect(fields.queryByLabelText("Include closed accounts")).not.toBeInTheDocument();
    fireEvent.click(fields.getByRole("button", { name: "Create schedule" }));

    expect(await screen.findByText("Schedule saved")).toBeInTheDocument();
    expect(writes).toEqual([
      {
        method: "POST",
        body: {
          reportId: statementReport.id,
          parameters: { customerId, period: "LastQuarter" },
          cron: "0 9 3 1,4,7,10 *",
          isActive: true,
        },
      },
    ]);
  });
});

describe("CustomerDetailPage Automatic reports (D125)", () => {
  const statementId = "9a3d7e15-5c2b-4f80-b6e4-3d1f8a0c2e77";
  const performanceId = "2c8f5a36-9e1d-4b74-8a63-1f5d9c2e7b66";
  const automatic = [
    { reportId: statementId, reportName: "Customer Statement", enabled: false, chosen: false },
    { reportId: performanceId, reportName: "Performance Report", enabled: true, chosen: true },
  ];

  beforeEach(() => {
    vi.stubGlobal("fetch", vi.fn());
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  function serve(items: unknown, put?: (url: string, body: string | undefined) => Response) {
    return (url: string, method: string, body: string | undefined) => {
      if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
        return json(customer);
      }
      if (url.endsWith(`/users/customers/${customerId}/automatic-reports`) && method === "GET") {
        return json(items);
      }
      if (url.includes("/automatic-reports/") && method === "PUT") {
        return put ? put(url, body) : json(null, 204);
      }
      if (url.includes("/api/accounts") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.includes("/reports/executions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.includes("/reports/schedules") && method === "GET") {
        return json([]);
      }
      if (url.includes("/api/reports") && method === "GET") {
        return json([customerTransactions]);
      }
      return new Response("", { status: 404 });
    };
  }

  function row(name: string) {
    return screen.getByRole("row", { name: new RegExp(name) });
  }

  it("lists each report with its note and its switch, after Reports and before Schedules", async () => {
    renderReports(user(), serve(automatic));

    expect(await screen.findByRole("heading", { name: "Automatic reports" })).toBeInTheDocument();
    const headings = screen.getAllByRole("heading").map((heading) => heading.textContent);
    expect(headings.indexOf("Automatic reports")).toBeGreaterThan(headings.indexOf("Reports"));
    expect(headings.indexOf("Automatic reports")).toBeLessThan(headings.indexOf("Schedules"));
    const statement = row("Customer Statement");
    expect(within(statement).getByText("Made for this customer when the firm makes it for its customers.")).toBeInTheDocument();
    expect(within(statement).getByRole("switch")).not.toBeChecked();
    expect(within(statement).getByText("Off")).toBeInTheDocument();
    expect(within(row("Performance Report")).getByRole("switch")).toBeChecked();
    expect(within(row("Performance Report")).getByText("On")).toBeInTheDocument();
  });

  it("lets a TenantAdmin turn a report on, which sends the PUT", async () => {
    const { fetchMock } = renderReports(user(), serve(automatic));

    await screen.findByRole("heading", { name: "Automatic reports" });
    fireEvent.click(within(row("Customer Statement")).getByRole("switch"));

    await waitFor(() => expect(within(row("Customer Statement")).getByText("On")).toBeInTheDocument());
    const put = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.method === "PUT");
    expect(put!.url).toContain(`/api/users/customers/${customerId}/automatic-reports/${statementId}`);
    expect(JSON.parse(await put!.clone().text())).toEqual({ enabled: true });
  });

  it("shows a failure at the row and puts the switch back", async () => {
    renderReports(
      user(),
      serve(automatic, () => json({ errors: { Report: ["The report is not available."] } }, 400)),
    );

    await screen.findByRole("heading", { name: "Automatic reports" });
    fireEvent.click(within(row("Customer Statement")).getByRole("switch"));

    expect(await within(row("Customer Statement")).findByText("The report is not available.")).toBeInTheDocument();
    expect(within(row("Customer Statement")).getByRole("switch")).not.toBeChecked();
    expect(within(row("Customer Statement")).getByText("Off")).toBeInTheDocument();
  });

  it("shows an Adviser the switch, which cannot be changed", async () => {
    const { fetchMock } = renderReports(user({ role: "adviser", adviserId }), serve(automatic));

    await screen.findByRole("heading", { name: "Automatic reports" });
    const statement = row("Customer Statement");
    expect(within(statement).getByRole("switch")).toHaveAttribute("aria-disabled", "true");
    expect(screen.getByText("Set by an administrator of the firm.")).toBeInTheDocument();
    fireEvent.click(within(statement).getByRole("switch"));
    expect(within(row("Customer Statement")).getByText("Off")).toBeInTheDocument();
    expect(
      fetchMock.mock.calls.some(([input]) => input instanceof Request && input.method === "PUT"),
    ).toBe(false);
  });

  it("shows no section when no report takes a batch", async () => {
    renderReports(user(), serve([]));

    expect(await screen.findByRole("heading", { name: "Schedules" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Automatic reports" })).not.toBeInTheDocument();
  });
});

describe("CustomerDetailPage a report made by an event (D128)", () => {
  const confirmationId = "6e1b4c83-7a2f-4d96-a5c8-0b3e9f7d1a88";
  const tradeConfirmation = {
    id: confirmationId,
    code: "customer-trade-confirmation",
    name: "Trade Confirmation",
    function: "A confirmation of each trade the firm makes for a Customer.",
    scope: "Customer",
    allowedTriggers: ["event"],
    everyCustomer: false,
  };

  beforeEach(() => {
    vi.stubGlobal("fetch", vi.fn());
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  function serve(url: string, method: string) {
    if (url.endsWith(`/users/customers/${customerId}`) && method === "GET") {
      return json(customer);
    }
    if (url.endsWith(`/users/customers/${customerId}/automatic-reports`) && method === "GET") {
      return json([{ reportId: confirmationId, reportName: "Trade Confirmation", enabled: true, chosen: true }]);
    }
    if (url.includes("/api/accounts") && method === "GET") {
      return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
    }
    if (url.includes("/reports/executions") && method === "GET") {
      return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
    }
    if (url.includes("/reports/schedules") && method === "GET") {
      return json([]);
    }
    if (url.includes("/api/reports") && method === "GET") {
      return json([customerTransactions, tradeConfirmation]);
    }
    return new Response("", { status: 404 });
  }

  it("leaves the report off the Reports list and the report select of History", async () => {
    renderReports(user(), serve);

    const reports = await screen.findByRole("table", { name: "Reports" });
    expect(within(reports).getByText("Customer Transactions")).toBeInTheDocument();
    expect(within(reports).queryByText("Trade Confirmation")).not.toBeInTheDocument();
    await openSelect("Report", within(document.getElementById("report-history")!));
    expect(await screen.findByRole("option", { name: "Customer Transactions" })).toBeInTheDocument();
    expect(screen.queryByRole("option", { name: "Trade Confirmation" })).not.toBeInTheDocument();
  });

  it("shows its own sentence in Automatic reports", async () => {
    renderReports(user(), serve);

    const row = await screen.findByRole("row", { name: /Trade Confirmation/ });
    expect(within(row).getByText("Made for this customer for each trade the firm makes for them.")).toBeInTheDocument();
    expect(within(row).queryByText("Made for this customer when the firm makes it for its customers.")).not.toBeInTheDocument();
  });
});

describe("the customer page for a ComplianceOfficer (adviser-portal-compliance-officer-accounts CO1, CO2)", () => {
  const base = `/customers/${officerWorld.customerId}`;

  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  function tabsShown() {
    const nav = screen.getByRole("navigation", { name: "Customer pages" });
    return within(nav)
      .getAllByRole("link")
      .map((link) => [link.textContent, link.getAttribute("href")]);
  }

  it("shows the tabs Due diligence, Advice, Accounts and Bank accounts, in this order, and /customers/:id opens Due diligence (adviser-portal-advice AV1)", async () => {
    const me = officerWorld.officer();
    const { router } = renderPortal(me, appRoutes, base, officerWorld.signedIn(me));

    await screen.findByRole("navigation", { name: "Customer pages" }, { timeout: 3000 });
    await waitFor(() => expect(router.state.location.pathname).toBe(`${base}/due-diligence`));
    expect(tabsShown()).toEqual([
      ["Due diligence", `${base}/due-diligence`],
      ["Advice", `${base}/advice`],
      ["Accounts", `${base}/accounts`],
      ["Bank accounts", `${base}/bank-accounts`],
    ]);
  });

  it("shows on /customers/:id/accounts the accounts of the Customer, each a link to its page, with no New account", async () => {
    const me = officerWorld.officer();
    renderPortal(me, appRoutes, `${base}/accounts`, officerWorld.signedIn(me));

    expect(await screen.findByRole("link", { name: "Managed portfolio" }, { timeout: 3000 })).toHaveAttribute(
      "href",
      `/accounts/${officerWorld.custodialId}`,
    );
    expect(screen.getByRole("link", { name: "Share trading" })).toHaveAttribute("href", `/accounts/${officerWorld.externalId}`);
    expect(screen.queryByRole("link", { name: "New account" })).not.toBeInTheDocument();
    const nav = screen.getByRole("navigation", { name: "Customer pages" });
    expect(within(nav).getByRole("link", { name: "Accounts" })).toHaveAttribute("aria-current", "page");
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it.each([
    ["a TenantAdmin", () => feeUser()],
    ["an Adviser", () => feeUser({ role: "adviser", name: "Sam Reed" })],
  ])("opens /customers/:id from /customers/:id/accounts for %s, with the tab Accounts and New account", async (_, who) => {
    const me = who();
    const { router } = renderPortal(me, appRoutes, `${base}/accounts`, officerWorld.signedIn(me));

    await waitFor(() => expect(router.state.location.pathname).toBe(base), { timeout: 3000 });
    expect(await screen.findByRole("link", { name: "New account" }, { timeout: 3000 })).toBeInTheDocument();
    const nav = screen.getByRole("navigation", { name: "Customer pages" });
    expect(within(nav).getByRole("link", { name: "Accounts" })).toHaveAttribute("href", base);
  });

  it("shows on the tab Bank accounts the nominated bank accounts with their status, and no action", async () => {
    const me = officerWorld.officer();
    renderPortal(me, appRoutes, `${base}/bank-accounts`, officerWorld.signedIn(me));

    const table = await screen.findByRole("table", { name: "Bank accounts" }, { timeout: 3000 });
    expect(within(table).getByText("06-0123-0456789-00")).toBeInTheDocument();
    expect(within(table).getByText("Verified")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Add bank account" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Remove" })).not.toBeInTheDocument();
    const nav = screen.getByRole("navigation", { name: "Customer pages" });
    expect(within(nav).getByRole("link", { name: "Bank accounts" })).toHaveAttribute("aria-current", "page");
  });

  it("keeps Add bank account and Remove on the tab Bank accounts for a TenantAdmin (CO9)", async () => {
    const me = feeUser();
    renderPortal(me, appRoutes, `${base}/bank-accounts`, officerWorld.signedIn(me));

    expect(await screen.findByRole("link", { name: "Add bank account" }, { timeout: 3000 })).toBeInTheDocument();
    expect(await screen.findByRole("button", { name: "Remove" }, { timeout: 3000 })).toBeInTheDocument();
  });
});
