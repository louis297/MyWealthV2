import { configureStore } from "@reduxjs/toolkit";
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { Provider } from "react-redux";
import { createMemoryRouter, RouterProvider } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { appRoutes } from "@/app/router";
import { sessionSlice } from "@/features/session/sessionSlice";
import { api } from "@/shared/api/api";
import { chooseOption, openSelect, pickOption } from "@/test/chooseOption";
import { exampleAccountPerformance, exampleCustomerPerformance, openingIncompletePerformance } from "@/test/performance";

const me = {
  id: "cccccccc-cccc-cccc-cccc-cccccccccccc",
  name: "Cee Customer",
  email: "cee@firm.example",
  role: "customer",
  status: "Active",
  tenantId: "tttttttt-tttt-tttt-tttt-tttttttttttt",
  tenantCode: "firm",
  adviserId: null,
  rowVersion: "AAAA",
};

const netWorth = {
  asOf: "2026-11-02T00:00:00.000Z",
  currencies: [
    {
      currency: "NZD",
      assets: { cash: 100, holdings: 40, total: 140 },
      liabilities: { total: 0 },
      net: 140,
    },
  ],
  folded: { currency: "NZD", total: 140, complete: true, currencies: [{ currency: "NZD", total: 140, status: "Folded", fx: null, value: 140 }] },
  breakdowns: {
    byCustomer: [{ customerId: me.id, name: "Someone else", currencies: [] }],
    byCustodyMode: [],
    byAccountType: [
      {
        type: "Bank",
        currencies: [
          {
            currency: "NZD",
            assets: { cash: 100, holdings: 0, total: 100 },
            liabilities: { total: 0 },
            net: 100,
          },
        ],
        folded: { currency: "NZD", total: 100, complete: true, currencies: [{ currency: "NZD", total: 100, status: "Folded", fx: null, value: 100 }] },
      },
    ],
    topHoldings: [
      {
        instrumentId: "iiiiiiii-iiii-iiii-iiii-iiiiiiiiiiii",
        symbol: "DEMO",
        quantity: 2,
        marketValue: 40,
        currency: "NZD",
        folded: { status: "Folded", fx: null, value: 40 },
      },
    ],
  },
};

/** customer-portal-due-diligence: the Customer's own read with no record (due-diligence-records R24). */
const myNoRecord = {
  status: "InProgress",
  holderKind: null,
  parties: [],
  missing: ["FamilyName", "DateOfBirth", "Address", "Purpose"],
  updatedAt: null,
};

const reportId = "8c4e1a20-7b3d-4f6a-9e15-2d0c6b8a4f11";
const fifReportId = "7d2f6b48-1a9c-4e35-a7d0-5c8e3b1f9a44";
const incomeSummaryReportId = "4b6e2d91-3f7a-4c18-9d52-8a1e7c0b6f55";
const performanceReportId = "2c8f5a36-9e1d-4b74-8a63-1f5d9c2e7b66";
const statementReportId = "9a3d7e15-5c2b-4f80-b6e4-3d1f8a0c2e77";
const tradeConfirmationId = "6e1b4c83-7a2f-4d96-a5c8-0b3e9f7d1a88";

function callOf(input: RequestInfo | URL, init?: RequestInit) {
  const request = input instanceof Request ? input : null;
  const url = request?.url ?? String(input);
  const method = (init?.method ?? request?.method ?? "GET").toUpperCase();
  const credentials = init?.credentials ?? request?.credentials;
  const headers = new Headers(init?.headers ?? request?.headers);
  return { url, method, credentials, headers };
}

type AccountItem = { id: string; name: string; type: string; custodyMode: string; currency: string; cashBalance: number; status: string };

function renderAt(
  path: string,
  person = me,
  activity: unknown[] = [],
  custodyMode = "External",
  options: {
    netWorth?: unknown;
    accounts?: AccountItem[];
    account?: Record<string, unknown>;
    depositInstructions?: () => Response;
    cash?: Record<string, unknown>;
    withdrawals?: unknown[];
    transfers?: unknown[];
    orders?: unknown[];
    holdings?: unknown[];
    nominated?: unknown[];
    taxProfile?: unknown;
    /** customer-portal-due-diligence: the Customer's own due diligence read; a Customer with no record by default. */
    dueDiligence?: unknown | (() => Response);
    valuations?: unknown;
    requestReport?: () => Response;
    executions?: unknown[];
    execution?: unknown;
    taxYear?: () => Response | Promise<Response>;
    advisorySchedule?: unknown;
    advisoryCharges?: (params: URLSearchParams) => unknown;
    closureItem?: unknown;
    /** customer-portal-performance: the answer of each performance read, given its query string. */
    accountPerformance?: (query: string) => Response | Promise<Response>;
    customerPerformance?: (query: string) => Response | Promise<Response>;
  } = {},
) {
  const accounts = options.accounts ?? [
    { id: "account-1", name: "Everyday", type: "Bank", custodyMode, currency: "NZD", cashBalance: 100, status: "Open" },
  ];
  const fetchMock = vi.mocked(fetch);
  fetchMock.mockImplementation(async (input, init) => {
    const { url, method } = callOf(input, init);
    if (url.endsWith("/users/me") && method === "PUT") {
      return new Response(null, { status: 204 });
    }
    if (url.endsWith("/users/me/password") && method === "PUT") {
      return new Response(null, { status: 204 });
    }
    if (url.endsWith("/users/me/due-diligence")) {
      const answer = options.dueDiligence ?? myNoRecord;
      return typeof answer === "function" ? (answer as () => Response)() : json(answer);
    }
    if (url.endsWith("/users/me/tax-profile")) {
      return json(options.taxProfile ?? {
        taxResidency: "NewZealand",
        irdNumberHeld: false,
        irdNumber: null,
        rwtRatePercent: null,
        withholding: { kind: "Rwt", ratePercent: 45, basis: "NonDeclaration" },
        investorRate: null,
        investorRates: [10.5, 17.5, 28],
        fundTaxRate: { ratePercent: 28, basis: "NoIrdNumber" },
        updatedBy: null,
        updatedAt: null,
        rowVersion: null,
      });
    }
    if (url.endsWith("/users/me")) {
      return json(person);
    }
    if (url.includes("/accounts/account-1/advisory-fee-schedule")) {
      return options.advisorySchedule ? json(options.advisorySchedule) : new Response("", { status: 404 });
    }
    if (url.includes("/accounts/account-1/advisory-fee-charges")) {
      const params = new URL(url, "http://localhost").searchParams;
      return options.advisoryCharges
        ? json(options.advisoryCharges(params))
        : json({ items: [], page: 1, pageSize: 12, totalCount: 0 });
    }
    if (url.includes("/accounts/account-1/closures/")) {
      return options.closureItem ? json(options.closureItem) : new Response("", { status: 404 });
    }
    if (url.includes("/accounts/account-1/performance")) {
      return options.accountPerformance?.(url.split("/performance")[1]) ?? new Response("", { status: 404 });
    }
    if (url.includes(`/users/customers/${person.id}/performance`)) {
      return options.customerPerformance?.(url.split("/performance")[1]) ?? new Response("", { status: 404 });
    }
    if (url.includes("/accounts/account-1/valuations")) {
      return options.valuations ? json(options.valuations) : new Response("", { status: 404 });
    }
    if (url.includes(`/users/customers/${person.id}/net-worth`)) {
      return json(options.netWorth ?? netWorth);
    }
    if (url.includes("/accounts/") && url.endsWith("/cash-balance")) {
      return json({ accountId: "account-1", currency: "NZD", cashBalance: 100, ...options.cash });
    }
    if (url.includes("/nominated-bank-accounts")) {
      const items = options.nominated ?? [];
      return json({ items, page: 1, pageSize: 100, totalCount: items.length });
    }
    if (url.includes("/in-kind-transfers")) {
      const items = options.transfers ?? [];
      return json({ items, page: 1, pageSize: 100, totalCount: items.length });
    }
    if (url.includes("/withdrawals")) {
      const items = options.withdrawals ?? [];
      return json({ items, page: 1, pageSize: 100, totalCount: items.length });
    }
    if (url.includes("/orders?accountId=")) {
      const items = options.orders ?? [];
      return json({ items, page: 1, pageSize: 100, totalCount: items.length });
    }
    if (url.includes("/accounts/") && url.endsWith("/holdings")) {
      return json({ items: options.holdings ?? [] });
    }
    if (url.includes("/transactions?accountId=")) {
      return json({ items: activity, page: 1, pageSize: 20, totalCount: activity.length });
    }
    if (url.endsWith("/accounts/account-1/deposit-instructions")) {
      return options.depositInstructions?.() ?? new Response("", { status: 404 });
    }
    if (url.endsWith("/accounts/account-1")) {
      return json({
        id: "account-1",
        name: "Everyday",
        type: "Bank",
        custodyMode,
        currency: "NZD",
        status: "Open",
        ...options.account,
      });
    }
    if (url.includes("/accounts/missing")) {
      return new Response(JSON.stringify({ detail: "missing" }), { status: 404 });
    }
    if (url.includes("/accounts?")) {
      const mode = new URL(url, "http://localhost").searchParams.get("custodyMode");
      const items = mode ? accounts.filter((account) => account.custodyMode === mode) : accounts;
      return json({ items, page: 1, pageSize: 100, totalCount: items.length });
    }
    if (url.includes("/reports?scope=Customer")) {
      return json([
        { id: reportId, code: "customer-transactions", name: "Customer Transactions", allowedTriggers: ["manual", "scheduled"] },
        { id: "unknown-report", code: "mystery", name: "Mystery", allowedTriggers: ["manual"] },
        { id: fifReportId, code: "customer-fif", name: "FIF Report", allowedTriggers: ["manual"] },
        { id: incomeSummaryReportId, code: "customer-income-summary", name: "Tax Year Income Summary", allowedTriggers: ["manual"] },
        { id: performanceReportId, code: "customer-performance", name: "Performance Report", allowedTriggers: ["manual", "scheduled"] },
        { id: statementReportId, code: "customer-statement", name: "Customer Statement", allowedTriggers: ["manual", "scheduled"] },
        { id: tradeConfirmationId, code: "customer-trade-confirmation", name: "Trade Confirmation", allowedTriggers: ["event"] },
      ]);
    }
    if (url.includes(`/users/customers/${me.id}/tax-years/`)) {
      return options.taxYear?.() ?? new Response("", { status: 404 });
    }
    if (url.endsWith("/reports/request") && method === "POST") {
      return options.requestReport?.() ?? json({ id: "execution-1" }, 202);
    }
    if (url.includes("/reports/executions?")) {
      const items = options.executions ?? [];
      return json({ items, page: 1, pageSize: 20, totalCount: items.length });
    }
    if (url.includes("/reports/executions/")) {
      return options.execution ? json(options.execution) : new Response("", { status: 404 });
    }
    return new Response("", { status: 404 });
  });

  const store = configureStore({
    reducer: {
      session: sessionSlice.reducer,
      [api.reducerPath]: api.reducer,
    },
    middleware: (getDefault) => getDefault().concat(api.middleware),
  });
  const router = createMemoryRouter(appRoutes, { initialEntries: [path] });
  render(
    <Provider store={store}>
      <RouterProvider router={router} />
    </Provider>,
  );
  return { fetchMock, router };
}

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/json" },
  });
}

function urls(fetchMock: ReturnType<typeof vi.mocked<typeof fetch>>) {
  return fetchMock.mock.calls.map(([input]) => (
    typeof input === "string" ? input : input instanceof Request ? input.url : String(input)
  ));
}

describe("Customer Portal", () => {
  afterEach(() => {
    vi.useRealTimers();
  });

  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: "/",
      search: "",
      href: "http://localhost:3000/",
      assign: vi.fn(),
    });
  });

  it("lands a customer on the dashboard and reads their own net worth", async () => {
    const { fetchMock } = renderAt("/");

    expect(await screen.findByRole("heading", { name: "Dashboard" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Accounts" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Reports" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Profile" })).toBeInTheDocument();
    expect(screen.getByText("Cee Customer")).toBeInTheDocument();
    expect(await screen.findByRole("cell", { name: "NZD" })).toBeInTheDocument();
    expect(screen.getByRole("cell", { name: "Bank" })).toBeInTheDocument();
    expect(screen.getByText(/DEMO/)).toBeInTheDocument();
    expect(screen.queryByText("Someone else")).not.toBeInTheDocument();
    expect(urls(fetchMock).some((url) => url.includes("/tenants"))).toBe(false);
    expect(urls(fetchMock).some((url) => url.includes(`/users/customers/${me.id}/net-worth`))).toBe(true);
    const meCall = fetchMock.mock.calls
      .map(([input, init]) => callOf(input, init))
      .find((call) => call.url.includes("/users/me") && call.method === "GET");
    expect(meCall?.credentials).toBe("include");
    expect(meCall?.headers.get("Authorization")).toBeNull();
  });

  it("C73: lists the five items in a nav named Main with no group label, marks the current item, and shows no role badge", async () => {
    renderAt("/accounts");

    expect(await screen.findByRole("heading", { name: "Accounts" })).toBeInTheDocument();
    const nav = screen.getByRole("navigation", { name: "Main" });
    expect(within(nav).getAllByRole("link").map((link) => link.textContent)).toEqual([
      "Dashboard",
      "Accounts",
      "Advice",
      "Reports",
      "Profile",
    ]);
    expect(screen.queryByText("Navigate")).not.toBeInTheDocument();
    const current = within(nav).getByRole("link", { name: "Accounts" });
    expect(current).toHaveAttribute("data-active");
    expect(current).toHaveClass("data-active:bg-sidebar-primary", "data-active:text-sidebar-primary-foreground");
    expect(within(nav).getByRole("link", { name: "Dashboard" })).not.toHaveAttribute("data-active");
    expect(screen.getByText("Cee Customer")).toBeInTheDocument();
    expect(screen.queryByText("customer")).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Sign out" })).toBeInTheDocument();
    expect(screen.getByText("Customer Portal")).toHaveClass("font-heading");
  });

  it("sends a non-customer to forbidden only after the role is known", async () => {
    renderAt("/dashboard", { ...me, role: "tenantAdmin", name: "Tess" });
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
    expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
  });

  it("C83: lists the accounts with Name, Type, Currency, Cash balance and Status, and no Custody column", async () => {
    renderAt("/accounts", me, [], "External", {
      accounts: [
        { id: "account-1", name: "Everyday", type: "Bank", custodyMode: "External", currency: "NZD", cashBalance: 1250.5, status: "Open" },
        { id: "account-2", name: "Tokyo", type: "Brokerage", custodyMode: "External", currency: "JPY", cashBalance: 50000, status: "Closed" },
      ],
    });

    expect(await screen.findByRole("link", { name: "Everyday" })).toBeInTheDocument();
    const headers = screen.getAllByRole("columnheader");
    expect(headers.map((header) => header.textContent)).toEqual(["Name", "Type", "Currency", "Cash balance", "Status"]);
    expect(headers[3]).toHaveClass("text-right");
    const rows = screen.getAllByRole("row").slice(1);
    expect(rows.map((row) => within(row).getAllByRole("cell").map((cell) => cell.textContent))).toEqual([
      ["Everyday", "Bank", "NZD", "1,250.50", "Open"],
      ["Tokyo", "Brokerage", "JPY", "50,000", "Closed"],
    ]);
    expect(within(rows[0]).getAllByRole("cell")[3]).toHaveClass("text-right");
    expect(within(rows[0]).getByText("Open")).toHaveAttribute("data-tone", "done");
    expect(within(rows[1]).getByText("Closed")).toHaveAttribute("data-tone", "neutral");
    expect(screen.queryByRole("cell", { name: "Held elsewhere" })).not.toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Held elsewhere" })).toBeInTheDocument();
  });

  it.each([
    ["External", "Held elsewhere"],
    ["Custodial", "Held on platform"],
    ["Vault", "Vault"],
  ])("shows custody mode %s on the account page as %s", async (custodyMode, label) => {
    renderAt("/accounts/account-1", me, [], custodyMode);

    expect(await screen.findByRole("heading", { name: "Everyday" })).toBeInTheDocument();
    expect(screen.getByText("Custody")).toBeInTheDocument();
    expect(screen.getByText(label)).toBeInTheDocument();
  });

  const note = "Held elsewhere: recorded by your adviser from outside statements. The platform has not checked these figures.";

  it("lists accounts in two groups from two filtered requests with the note under held elsewhere", async () => {
    const { fetchMock } = renderAt("/accounts", me, [], "External", {
      accounts: [
        { id: "account-1", name: "Everyday", type: "Bank", custodyMode: "External", currency: "NZD", cashBalance: 100, status: "Open" },
        { id: "account-2", name: "Managed", type: "Brokerage", custodyMode: "Custodial", currency: "USD", cashBalance: 70, status: "Open" },
      ],
    });

    const onPlatform = await screen.findByRole("heading", { name: "Held on platform" });
    const elsewhere = await screen.findByRole("heading", { name: "Held elsewhere" });
    expect(onPlatform.compareDocumentPosition(elsewhere) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    const platformSection = onPlatform.closest("section")!;
    const elsewhereSection = elsewhere.closest("section")!;
    expect(within(platformSection).getByRole("link", { name: "Managed" })).toBeInTheDocument();
    expect(within(platformSection).queryByRole("link", { name: "Everyday" })).not.toBeInTheDocument();
    expect(within(platformSection).queryByText(note)).not.toBeInTheDocument();
    expect(within(elsewhereSection).getByRole("link", { name: "Everyday" })).toBeInTheDocument();
    expect(within(elsewhereSection).getByText(note)).toBeInTheDocument();

    const accountUrls = urls(fetchMock).filter((url) => url.includes("/accounts?"));
    expect(accountUrls.some((url) => url.includes("custodyMode=Custodial") && url.includes("pageSize=100"))).toBe(true);
    expect(accountUrls.some((url) => url.includes("custodyMode=External") && url.includes("pageSize=100"))).toBe(true);
    expect(accountUrls.every((url) => url.includes("custodyMode="))).toBe(true);
  });

  it("hides an empty account group and shows no accounts when both are empty", async () => {
    renderAt("/accounts");

    expect(await screen.findByRole("heading", { name: "Held elsewhere" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Held on platform" })).not.toBeInTheDocument();
    cleanup();

    renderAt("/accounts", me, [], "External", { accounts: [] });
    expect(await screen.findByText("No accounts.")).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Held elsewhere" })).not.toBeInTheDocument();
  });

  it.each([
    ["External", true],
    ["Custodial", false],
  ])("shows the note on the account page of a %s account: %s", async (custodyMode, shown) => {
    renderAt("/accounts/account-1", me, [], custodyMode);

    expect(await screen.findByRole("heading", { name: "Everyday" })).toBeInTheDocument();
    if (shown) {
      expect(screen.getByText(note)).toBeInTheDocument();
    } else {
      expect(screen.queryByText(note)).not.toBeInTheDocument();
    }
  });

  it("shows not found for another account and no write controls", async () => {
    renderAt("/accounts/missing");
    expect(await screen.findByText("Not found")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /close/i })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /new account/i })).not.toBeInTheDocument();
  });

  it("shows an internal transfer as Transfer with the visible leg amount and no counterparty", async () => {
    renderAt("/accounts/account-1", me, [
      {
        id: "71111111-1111-1111-1111-111111111111",
        tenantId: "22222222-2222-2222-2222-222222222222",
        type: "InternalTransfer",
        bookedAt: "2026-11-09T20:00:00Z",
        memo: null,
        reference: null,
        originalTransactionId: null,
        reversedByTransactionId: null,
        rowVersion: "AAAA",
        cash: [{ accountId: "account-1", customerId: me.id, amount: 500, currency: "NZD" }],
        security: [],
      },
    ]);

    const row = await screen.findByRole("row", { name: /Transfer/ });
    expect(row).toHaveTextContent("Transfer");
    expect(row).not.toHaveTextContent("InternalTransfer");
    expect(row).toHaveTextContent("500.00 NZD");
    expect(row).toHaveTextContent("2026-11-10 09:00");
    expect(screen.getByRole("columnheader", { name: "Amount" })).toBeInTheDocument();
  });

  it("shows an FX conversion as Currency exchange with this account's leg and the rate line", async () => {
    renderAt("/accounts/account-1", me, [
      {
        id: "72222222-2222-2222-2222-222222222222",
        tenantId: "22222222-2222-2222-2222-222222222222",
        type: "FxConversion",
        bookedAt: "2026-11-09T20:00:00Z",
        memo: null,
        reference: null,
        originalTransactionId: null,
        reversedByTransactionId: null,
        rowVersion: "AAAA",
        cash: [
          { accountId: "account-1", customerId: me.id, amount: -845.74, currency: "NZD" },
          { accountId: "account-2", customerId: me.id, amount: 500, currency: "USD" },
        ],
        security: [],
        fx: { baseCurrency: "NZD", quoteCurrency: "USD", rate: 0.5912, rateAsOfDate: "2026-11-09" },
      },
    ]);

    const row = await screen.findByRole("row", { name: /Currency exchange/ });
    expect(row).not.toHaveTextContent("FxConversion");
    expect(row).toHaveTextContent("-845.74 NZD");
    expect(row).not.toHaveTextContent("500 USD");
    expect(row).toHaveTextContent("1 NZD = 0.5912 USD (as of 2026-11-09)");
  });

  it("shows an adjustment as Adjustment with its memo and no reason, and its reversal as Reversal (C18)", async () => {
    const adjustment = {
      id: "73333333-3333-3333-3333-333333333333",
      tenantId: "22222222-2222-2222-2222-222222222222",
      type: "Adjustment",
      bookedAt: "2026-11-19T03:00:00Z",
      memo: "Buy of 18 November was filled at 25.40",
      reference: null,
      originalTransactionId: null,
      reversedByTransactionId: null,
      rowVersion: "AAAA",
      cash: [{ accountId: "account-1", customerId: me.id, amount: -0.6, currency: "NZD" }],
      security: [],
      adjustment: { reason: "EntryError" },
    };
    renderAt("/accounts/account-1", me, [
      adjustment,
      {
        ...adjustment,
        id: "74444444-4444-4444-4444-444444444444",
        type: "Reversal",
        memo: null,
        originalTransactionId: adjustment.id,
        cash: [{ accountId: "account-1", customerId: me.id, amount: 0.6, currency: "NZD" }],
      },
    ]);

    const row = await screen.findByRole("row", { name: /^Adjustment/ });
    expect(row).toHaveTextContent("Buy of 18 November was filled at 25.40");
    expect(row).toHaveTextContent("-0.60 NZD");
    expect(row).not.toHaveTextContent("Entry error");
    expect(row).not.toHaveTextContent("EntryError");
    expect(screen.getByRole("row", { name: /^Reversal/ })).toHaveTextContent("0.60 NZD");
  });

  it("labels a bank deposit as Deposit with its value date and no payer details, and keeps Reversal and TransferIn (C21)", async () => {
    const deposit = {
      id: "75555555-5555-5555-5555-555555555555",
      tenantId: "22222222-2222-2222-2222-222222222222",
      type: "TransferIn",
      bookedAt: "2026-11-20T02:01:08Z",
      memo: "Bank deposit",
      reference: null,
      originalTransactionId: null,
      reversedByTransactionId: null,
      rowVersion: "AAAA",
      source: { kind: "BankFeed", id: "3f2c0000-0000-0000-0000-0000000000e1" },
      cash: [{ accountId: "account-1", customerId: me.id, amount: 500, currency: "NZD" }],
      security: [],
      bankReceipt: { valueDate: "2026-11-19", reference: "K7M3Q9PXB", payerName: "J SMITH", payerAccount: "****4200" },
    };
    renderAt("/accounts/account-1", me, [
      deposit,
      {
        ...deposit,
        id: "76666666-6666-6666-6666-666666666666",
        type: "Reversal",
        originalTransactionId: deposit.id,
        cash: [{ accountId: "account-1", customerId: me.id, amount: -500, currency: "NZD" }],
      },
      {
        ...deposit,
        id: "77777777-7777-7777-7777-777777777777",
        memo: null,
        source: { kind: "Manual", id: null },
        bankReceipt: null,
        cash: [{ accountId: "account-1", customerId: me.id, amount: 20, currency: "NZD" }],
      },
    ]);

    const row = await screen.findByRole("row", { name: /^Deposit/ });
    expect(row).toHaveTextContent("Value date 2026-11-19");
    expect(row).toHaveTextContent("500.00 NZD");
    expect(row).not.toHaveTextContent("J SMITH");
    expect(row).not.toHaveTextContent("****4200");
    expect(screen.getByRole("row", { name: /^Reversal/ })).not.toHaveTextContent("Deposit");
    expect(screen.getByRole("row", { name: /^TransferIn/ })).toHaveTextContent("20.00 NZD");
  });

  it("generates a customer report with the caller's id and no schedule controls", async () => {
    const { fetchMock } = renderAt("/reports");
    await openSelect("Report");
    expect(screen.getByRole("option", { name: "Customer Transactions" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /schedule/i })).not.toBeInTheDocument();
    await pickOption("Mystery");
    expect(screen.getByText("parameters not available in this version")).toBeInTheDocument();
    await chooseOption("Report", "Customer Transactions");
    fireEvent.change(screen.getByLabelText("From"), { target: { value: "2026-01-01" } });
    fireEvent.change(screen.getByLabelText("To"), { target: { value: "2026-03-31" } });
    fireEvent.submit(screen.getByRole("button", { name: "Generate" }).closest("form")!);

    await waitFor(() => {
      expect(fetchMock.mock.calls.some(([input, init]) => callOf(input, init).url.endsWith("/reports/request"))).toBe(true);
    });
    const requestCall = fetchMock.mock.calls.find(([input, init]) => callOf(input, init).url.endsWith("/reports/request"));
    expect(requestCall).toBeTruthy();
    const request = callOf(requestCall![0], requestCall![1]);
    const raw = requestCall![0] instanceof Request
      ? await requestCall![0].clone().text()
      : String(requestCall![1]?.body);
    const body = JSON.parse(raw);
    expect(body.parameters.customerId).toBe(me.id);
    expect(request.headers.get("X-MyWealth-Request")).toBe("1");
    expect(request.headers.get("Authorization")).toBeNull();
    expect(request.credentials).toBe("include");
  });

  async function requestBody(fetchMock: ReturnType<typeof vi.mocked<typeof fetch>>) {
    await waitFor(() => {
      expect(fetchMock.mock.calls.some(([input, init]) => callOf(input, init).url.endsWith("/reports/request"))).toBe(true);
    });
    const call = fetchMock.mock.calls.find(([input, init]) => callOf(input, init).url.endsWith("/reports/request"))!;
    const raw = call[0] instanceof Request ? await call[0].clone().text() : String(call[1]?.body);
    return JSON.parse(raw) as unknown;
  }

  it("C50: the FIF Report form offers the tax years that can be reported and sends the caller's id and the year", async () => {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-04-02T00:30:00Z"));
    const { fetchMock } = renderAt("/reports");
    await chooseOption("Report", "FIF Report");

    expect(screen.queryByLabelText("From")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /schedule/i })).not.toBeInTheDocument();
    expect(screen.getByLabelText("Tax year")).toHaveTextContent("2026 (1 April 2025 to 31 March 2026)");
    await openSelect("Tax year");
    const options = screen.getAllByRole("option").map((option) => option.textContent);
    expect(options[0]).toBe("2026 (1 April 2025 to 31 March 2026)");
    expect(options.at(-1)).toBe("2009 (1 April 2008 to 31 March 2009)");
    await pickOption("2025 (1 April 2024 to 31 March 2025)");
    fireEvent.submit(screen.getByRole("button", { name: "Generate" }).closest("form")!);

    expect(await requestBody(fetchMock)).toEqual({
      reportId: fifReportId,
      parameters: { customerId: me.id, taxYear: 2025 },
    });
  });

  it("C50: on 1 April the tax year just ended is not offered yet", async () => {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-04-01T12:00:00Z"));
    renderAt("/reports");
    await chooseOption("Report", "FIF Report");

    expect(screen.getByLabelText("Tax year")).toHaveTextContent("2025 (1 April 2024 to 31 March 2025)");
  });

  it("C51: an Overseas customer sees the server's message at the form", async () => {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-11-28T03:12:45Z"));
    renderAt("/reports", me, [], "External", {
      requestReport: () => json(
        { errors: { customerId: ["A FIF report is made for a customer whose tax residency is New Zealand."] } },
        400,
      ),
    });
    await chooseOption("Report", "FIF Report");
    fireEvent.submit(screen.getByRole("button", { name: "Generate" }).closest("form")!);

    expect(await screen.findByText("A FIF report is made for a customer whose tax residency is New Zealand.")).toBeInTheDocument();
    expect(screen.queryByText("Report is not available.")).not.toBeInTheDocument();
  });

  it("C52: the Tax Year Income Summary has the tax year form and sends the caller's id and the year", async () => {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-11-28T03:12:45Z"));
    const { fetchMock } = renderAt("/reports");
    await chooseOption("Report", "Tax Year Income Summary");

    expect(screen.queryByText(/parameters not available/i)).not.toBeInTheDocument();
    expect(screen.queryByLabelText("From")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /schedule/i })).not.toBeInTheDocument();
    expect(screen.getByLabelText("Tax year")).toHaveTextContent("2026 (1 April 2025 to 31 March 2026)");
    fireEvent.submit(screen.getByRole("button", { name: "Generate" }).closest("form")!);

    expect(await requestBody(fetchMock)).toEqual({
      reportId: incomeSummaryReportId,
      parameters: { customerId: me.id, taxYear: 2026 },
    });
  });

  it("C52: a 400 is shown at the form with the server's message", async () => {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-11-28T03:12:45Z"));
    renderAt("/reports", me, [], "External", {
      requestReport: () => json({ errors: { taxYear: ["Tax year 2027 can be reported from 2 April 2027."] } }, 400),
    });
    await chooseOption("Report", "Tax Year Income Summary");
    fireEvent.submit(screen.getByRole("button", { name: "Generate" }).closest("form")!);

    expect(await screen.findByText("Tax year 2027 can be reported from 2 April 2027.")).toBeInTheDocument();
    expect(screen.queryByText("Report is not available.")).not.toBeInTheDocument();
  });

  // C88, performance-report R38: the period form of D116 with the Customer themselves. Sunday 6 December 2026 in
  // UTC: the last final day is Friday 4 December.
  it("C88: the Performance Report has the period form, Last 12 months selected, and sends the caller's id and its date", async () => {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-12-06T10:00:00Z"));
    const { fetchMock } = renderAt("/reports");
    await chooseOption("Report", "Performance Report");

    expect(screen.queryByText(/parameters not available/i)).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /schedule/i })).not.toBeInTheDocument();
    expect(screen.queryByLabelText("From")).not.toBeInTheDocument();
    expect(screen.getByLabelText("Period")).toHaveTextContent("Last 12 months");
    expect(screen.getByText("2025-12-05 to the last valued day")).toBeInTheDocument();
    fireEvent.submit(screen.getByRole("button", { name: "Generate" }).closest("form")!);

    expect(await requestBody(fetchMock)).toEqual({
      reportId: performanceReportId,
      parameters: { customerId: me.id, from: "2025-12-05" },
    });
  });

  it.each([
    ["This year so far", "2026-01-01 to the last valued day", { from: "2026-01-01" }],
    ["Last month", "2026-11-01 to 2026-11-30", { from: "2026-11-01", to: "2026-11-30" }],
    ["Last quarter", "2026-07-01 to 2026-09-30", { from: "2026-07-01", to: "2026-09-30" }],
    ["Since the first day", "The first valued day to the last valued day", {}],
  ])("C88: %s sends its dates", async (choice, line, dates) => {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-12-06T10:00:00Z"));
    const { fetchMock } = renderAt("/reports");
    await chooseOption("Report", "Performance Report");
    await chooseOption("Period", choice);

    expect(screen.getByText(line)).toBeInTheDocument();
    fireEvent.submit(screen.getByRole("button", { name: "Generate" }).closest("form")!);

    expect(await requestBody(fetchMock)).toEqual({
      reportId: performanceReportId,
      parameters: { customerId: me.id, ...dates },
    });
  });

  it("C88: Choose dates has From and To, both required, with no date after the last final day", async () => {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-12-06T10:00:00Z"));
    const { fetchMock } = renderAt("/reports");
    await chooseOption("Report", "Performance Report");
    await chooseOption("Period", "Choose dates");

    for (const label of ["From", "To"]) {
      expect(screen.getByLabelText(label)).toBeRequired();
      expect(screen.getByLabelText(label)).toHaveAttribute("max", "2026-12-04");
    }
    fireEvent.change(screen.getByLabelText("From"), { target: { value: "2026-01-01" } });
    fireEvent.change(screen.getByLabelText("To"), { target: { value: "2026-03-31" } });
    fireEvent.submit(screen.getByRole("button", { name: "Generate" }).closest("form")!);

    expect(await requestBody(fetchMock)).toEqual({
      reportId: performanceReportId,
      parameters: { customerId: me.id, from: "2026-01-01", to: "2026-03-31" },
    });
  });

  it("C88: a 400 is shown at the form with the server's message", async () => {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-12-06T10:00:00Z"));
    renderAt("/reports", me, [], "External", {
      requestReport: () => json({ errors: { customerId: ["The accounts of this customer have not been valued yet."] } }, 400),
    });
    await chooseOption("Report", "Performance Report");
    fireEvent.submit(screen.getByRole("button", { name: "Generate" }).closest("form")!);

    expect(await screen.findByText("The accounts of this customer have not been valued yet.")).toBeInTheDocument();
  });

  it("C88: History shows the period of a Performance Report run", async () => {
    const run = (id: string, parameters: Record<string, unknown>) => ({
      id,
      reportId: performanceReportId,
      status: "Succeeded",
      created: "2026-12-06T10:00:00Z",
      parameters: { customerId: me.id, ...parameters },
    });
    renderAt("/reports", me, [], "External", {
      executions: [run("e-1", { from: "2026-01-01", to: "2026-03-31" }), run("e-2", { from: "2025-12-05" }), run("e-3", {})],
    });

    const section = (await screen.findByRole("heading", { name: "History" })).closest("section")!;
    expect(await within(section).findByText("2026-01-01 to 2026-03-31")).toBeInTheDocument();
    expect(within(section).getByText("From 2025-12-05")).toBeInTheDocument();
    expect(within(section).getByText("Since the first day")).toBeInTheDocument();
  });

  // C99, customer-statement R35: the statement form of D120 with the Customer themselves. Sunday 6 December 2026 in
  // UTC: the last final day is Friday 4 December.
  it("C99: the Customer Statement has the statement form, Last quarter selected, and sends the caller's id and both days", async () => {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-12-06T10:00:00Z"));
    const { fetchMock } = renderAt("/reports");
    await chooseOption("Report", "Customer Statement");

    expect(screen.queryByText(/parameters not available/i)).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /schedule/i })).not.toBeInTheDocument();
    expect(screen.queryByLabelText("From")).not.toBeInTheDocument();
    expect(screen.getByLabelText("Period")).toHaveTextContent("Last quarter");
    expect(screen.getByText("2026-07-01 to 2026-09-30")).toBeInTheDocument();
    fireEvent.submit(screen.getByRole("button", { name: "Generate" }).closest("form")!);

    expect(await requestBody(fetchMock)).toEqual({
      reportId: statementReportId,
      parameters: { customerId: me.id, from: "2026-07-01", to: "2026-09-30" },
    });
  });

  it.each([
    ["Last half year", "2026-01-01", "2026-06-30"],
    ["Last month", "2026-11-01", "2026-11-30"],
    ["Last year", "2025-01-01", "2025-12-31"],
  ])("C99: %s sends its two days", async (choice, from, to) => {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-12-06T10:00:00Z"));
    const { fetchMock } = renderAt("/reports");
    await chooseOption("Report", "Customer Statement");
    await chooseOption("Period", choice);

    expect(screen.getByText(`${from} to ${to}`)).toBeInTheDocument();
    fireEvent.submit(screen.getByRole("button", { name: "Generate" }).closest("form")!);

    expect(await requestBody(fetchMock)).toEqual({ reportId: statementReportId, parameters: { customerId: me.id, from, to } });
  });

  it("C99: Choose dates has From and To, both required, with no date after the last final day", async () => {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-12-06T10:00:00Z"));
    const { fetchMock } = renderAt("/reports");
    await chooseOption("Report", "Customer Statement");
    await chooseOption("Period", "Choose dates");

    for (const label of ["From", "To"]) {
      expect(screen.getByLabelText(label)).toBeRequired();
      expect(screen.getByLabelText(label)).toHaveAttribute("max", "2026-12-04");
    }
    fireEvent.change(screen.getByLabelText("From"), { target: { value: "2026-04-01" } });
    fireEvent.change(screen.getByLabelText("To"), { target: { value: "2026-06-30" } });
    fireEvent.submit(screen.getByRole("button", { name: "Generate" }).closest("form")!);

    expect(await requestBody(fetchMock)).toEqual({
      reportId: statementReportId,
      parameters: { customerId: me.id, from: "2026-04-01", to: "2026-06-30" },
    });
  });

  it("C99: History shows the two days of a Customer Statement run", async () => {
    renderAt("/reports", me, [], "External", {
      executions: [{
        id: "e-1",
        reportId: statementReportId,
        status: "Succeeded",
        created: "2026-12-06T10:00:00Z",
        parameters: { customerId: me.id, from: "2026-04-01", to: "2026-06-30" },
      }],
    });

    const section = (await screen.findByRole("heading", { name: "History" })).closest("section")!;
    expect(await within(section).findByText("2026-04-01 to 2026-06-30")).toBeInTheDocument();
  });

  it("C7, C100: leaves a report made by an event out of the dropdown and the report select of History", async () => {
    renderAt("/reports");

    await openSelect("Report");
    expect(screen.getByRole("option", { name: "Customer Transactions" })).toBeInTheDocument();
    expect(screen.queryByRole("option", { name: "Trade Confirmation" })).not.toBeInTheDocument();
    fireEvent.keyDown(screen.getByRole("listbox"), { key: "Escape" });

    const section = (await screen.findByRole("heading", { name: "History" })).closest("section")!;
    await openSelect("History report", within(section));
    expect(screen.getByRole("option", { name: "Customer Statement" })).toBeInTheDocument();
    expect(screen.queryByRole("option", { name: "Trade Confirmation" })).not.toBeInTheDocument();
  });

  it("C84: shows the status of each run in History as a badge with its tone", async () => {
    const run = (id: string, status: string) => ({ id, reportId, status, created: "2026-12-01T00:00:00Z" });
    renderAt("/reports", me, [], "External", {
      executions: [run("e-1", "Queued"), run("e-2", "Running"), run("e-3", "Succeeded"), run("e-4", "Failed")],
    });

    const section = (await screen.findByRole("heading", { name: "History" })).closest("section")!;
    expect(await within(section).findByText("Queued")).toHaveAttribute("data-tone", "progress");
    expect(within(section).getByText("Running")).toHaveAttribute("data-tone", "progress");
    expect(within(section).getByText("Succeeded")).toHaveAttribute("data-tone", "done");
    expect(within(section).getByText("Failed")).toHaveAttribute("data-tone", "failed");
  });

  it("C84: shows a run that failed under the form as a badge of tone failed", async () => {
    renderAt("/reports", me, [], "External", {
      execution: { id: "execution-1", reportId, status: "Failed", created: "2026-12-01T00:00:00Z" },
    });
    await chooseOption("Report", "Customer Transactions");
    fireEvent.change(screen.getByLabelText("From"), { target: { value: "2026-01-01" } });
    fireEvent.change(screen.getByLabelText("To"), { target: { value: "2026-03-31" } });
    fireEvent.submit(screen.getByRole("button", { name: "Generate" }).closest("form")!);

    expect(await screen.findByText("Failed")).toHaveAttribute("data-tone", "failed");
  });

  it("starts login again after a password change", async () => {
    renderAt("/profile");
    fireEvent.change(await screen.findByLabelText("Current password"), { target: { value: "Password1!" } });
    fireEvent.change(screen.getByLabelText("New password"), { target: { value: "Password2!" } });
    fireEvent.submit(screen.getByRole("button", { name: "Change password" }).closest("form")!);
    await waitFor(() => {
      expect(window.location.assign).toHaveBeenCalledWith(expect.stringContaining("/bff/login?returnUrl="));
    });
  });
});

// client-money-accounts C19, C20: "How to pay in" on a Custodial account.
/**
 * customer-portal-look, "Worked example": a firm whose reporting currency is NZD; USD into NZD at 1.6; no rate of JPY.
 * A: on platform, Brokerage, NZD 1,000 cash and 5,000 FNZ. B: on platform, Brokerage, USD 200 cash and 800 VTI.
 * C: held elsewhere, Bank, NZD 2,400. D: held elsewhere, Brokerage, JPY 50,000 of 7203.
 */
const workedExample = (() => {
  const amounts = (currency: string, cash: number, holdings: number, liabilities = 0) => ({
    currency,
    assets: { cash, holdings, total: cash + holdings },
    liabilities: { total: liabilities },
    net: cash + holdings - liabilities,
  });
  type Line = {
    currency: string;
    total: number;
    status: string;
    fx: { rate: number; date: string; source: string } | null;
    value: number | null;
  };
  const line = (currency: string, total: number): Line =>
    currency === "NZD"
      ? { currency, total, status: "Folded", fx: null, value: total }
      : currency === "USD"
        ? { currency, total, status: "Folded", fx: { rate: 1.6, date: "2026-12-04", source: "Frankfurter" }, value: total * 1.6 }
        : { currency, total, status: "NoRate", fx: null, value: null };
  const fold = (...lines: Line[]) => ({
    currency: "NZD",
    total: lines.reduce((sum, item) => sum + (item.value ?? 0), 0),
    complete: lines.every((item) => item.status === "Folded"),
    currencies: lines,
  });
  return {
    amounts,
    line,
    fold,
    netWorth: {
      asOf: "2026-12-05T00:00:00.000Z",
      currencies: [amounts("JPY", 0, 50000), amounts("NZD", 3400, 5000), amounts("USD", 200, 800)],
      folded: fold(line("JPY", 50000), line("NZD", 8400), line("USD", 1000)),
      breakdowns: {
        byCustomer: [],
        byCustodyMode: [
          { custodyMode: "Custodial", currencies: [amounts("NZD", 1000, 5000), amounts("USD", 200, 800)], folded: fold(line("NZD", 6000), line("USD", 1000)) },
          { custodyMode: "External", currencies: [amounts("JPY", 0, 50000), amounts("NZD", 2400, 0)], folded: fold(line("JPY", 50000), line("NZD", 2400)) },
        ],
        byAccountType: [
          { type: "Bank", currencies: [amounts("NZD", 2400, 0)], folded: fold(line("NZD", 2400)) },
          {
            type: "Brokerage",
            currencies: [amounts("JPY", 0, 50000), amounts("NZD", 1000, 5000), amounts("USD", 200, 800)],
            folded: fold(line("JPY", 50000), line("NZD", 6000), line("USD", 1000)),
          },
        ],
        topHoldings: [
          { instrumentId: "fnz", symbol: "FNZ", quantity: 1000, marketValue: 5000, currency: "NZD", folded: { status: "Folded", fx: null, value: 5000 } },
          { instrumentId: "vti", symbol: "VTI", quantity: 3, marketValue: 800, currency: "USD", folded: { status: "Folded", fx: { rate: 1.6, date: "2026-12-04", source: "Frankfurter" }, value: 1280 } },
          { instrumentId: "7203", symbol: "7203", quantity: 20, marketValue: 50000, currency: "JPY", folded: { status: "NoRate", fx: null, value: null } },
        ],
      },
    },
  };
})();

describe("Customer Portal Dashboard (customer-portal-look C76–C82)", () => {
  const note = "Held elsewhere: recorded by your adviser from outside statements. The platform has not checked these figures.";

  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: "/",
      search: "",
      href: "http://localhost:3000/",
      assign: vi.fn(),
    });
  });

  async function netWorthCard(netWorthBody: unknown = workedExample.netWorth) {
    renderAt("/dashboard", me, [], "External", { netWorth: netWorthBody });
    return (await screen.findByText("Your net worth")).closest<HTMLElement>("[data-slot=card]")!;
  }

  it("C76: opens on the net worth card with the total in the reporting currency, the note on rates and what is not counted", async () => {
    const card = await netWorthCard();

    expect(within(card).getByText("10,000.00 NZD")).toHaveClass("font-heading");
    expect(within(card).getByText("In NZD, at today's exchange rates.")).toBeInTheDocument();
    expect(within(card).getByText("Not counted: JPY (no exchange rate)")).toHaveClass("text-status-attention-foreground");
    const heading = screen.getByRole("heading", { level: 1, name: "Dashboard" });
    expect(heading.compareDocumentPosition(card) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    const firstSection = screen.getAllByRole("heading", { level: 2 })[0];
    expect(card.compareDocumentPosition(firstSection) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(screen.queryByText(/^Total in NZD/)).not.toBeInTheDocument();
  });

  it("C76: says why each currency is not counted", async () => {
    const { netWorth: worked, fold, line } = workedExample;
    const card = await netWorthCard({
      ...worked,
      folded: fold(line("JPY", 50000), line("NZD", 8400), { ...line("USD", 1000), status: "StaleRate", value: null }),
    });

    expect(within(card).getByText("8,400.00 NZD")).toBeInTheDocument();
    expect(
      within(card).getByText("Not counted: JPY (no exchange rate), USD (exchange rate too old)"),
    ).toBeInTheDocument();
  });

  it("C76: shows 0.00 NZD and No balances. with no Open account", async () => {
    const card = await netWorthCard({
      asOf: "2026-12-05T00:00:00.000Z",
      currencies: [],
      folded: { currency: "NZD", total: 0, complete: true, currencies: [] },
      breakdowns: { byCustomer: [], byCustodyMode: [], byAccountType: [], topHoldings: [] },
    });

    expect(within(card).getByText("0.00 NZD")).toBeInTheDocument();
    expect(within(card).getByText("No balances.")).toBeInTheDocument();
    expect(within(card).queryByText(/today's exchange rates/)).not.toBeInTheDocument();
    expect(within(card).queryByText("Held on platform")).not.toBeInTheDocument();
  });

  function parts(card: HTMLElement) {
    return [...card.querySelectorAll<HTMLElement>("[data-slot=net-worth-part]")];
  }

  it("C77: shows held on platform and held elsewhere on the card, each with its value, share and amounts, and a parts bar", async () => {
    const card = await netWorthCard();

    const [platform, elsewhere] = parts(card);
    expect(parts(card)).toHaveLength(2);
    expect(within(platform).getByText("Held on platform")).toBeInTheDocument();
    expect(within(platform).getByText("6,000.00 NZD · 1,000.00 USD")).toBeInTheDocument();
    expect(within(platform).getByText("7,600.00 NZD")).toBeInTheDocument();
    expect(within(platform).getByText("76.0%")).toBeInTheDocument();
    expect(within(platform).queryByText(note)).not.toBeInTheDocument();
    expect(within(platform).queryByText(/^Not counting/)).not.toBeInTheDocument();

    expect(within(elsewhere).getByText("Held elsewhere")).toBeInTheDocument();
    expect(within(elsewhere).getByText("50,000 JPY · 2,400.00 NZD")).toBeInTheDocument();
    expect(within(elsewhere).getByText(note)).toBeInTheDocument();
    expect(within(elsewhere).getByText("2,400.00 NZD")).toBeInTheDocument();
    expect(within(elsewhere).getByText("24.0%")).toBeInTheDocument();
    expect(within(elsewhere).getByText("Not counting JPY")).toHaveClass("text-status-attention-foreground");

    const bar = card.querySelector("[data-slot=parts-bar]")!;
    expect([...bar.querySelectorAll<HTMLElement>("[data-slot=parts-bar-part]")].map((part) => part.style.width)).toEqual(["76%", "24%"]);
    expect(screen.queryByRole("heading", { name: "Held on platform and elsewhere" })).not.toBeInTheDocument();
  });

  it("C77: shows the one custody mode the Customer has, with no bar and no note", async () => {
    const { netWorth: worked, amounts, fold, line } = workedExample;
    const card = await netWorthCard({
      ...worked,
      currencies: [amounts("NZD", 1000, 5000)],
      folded: fold(line("NZD", 6000)),
      breakdowns: {
        ...worked.breakdowns,
        byCustodyMode: [{ custodyMode: "Custodial", currencies: [amounts("NZD", 1000, 5000)], folded: fold(line("NZD", 6000)) }],
      },
    });

    expect(parts(card)).toHaveLength(1);
    expect(within(parts(card)[0]).getByText("Held on platform")).toBeInTheDocument();
    expect(within(parts(card)[0]).getByText("100.0%")).toBeInTheDocument();
    expect(within(card).queryByText("Held elsewhere")).not.toBeInTheDocument();
    expect(screen.queryByText(note)).not.toBeInTheDocument();
    expect(card.querySelector("[data-slot=parts-bar]")).toBeNull();
  });

  it("C77: says Not converted, with no share, for an entry with nothing converted, and draws no bar", async () => {
    const { netWorth: worked, amounts, fold, line } = workedExample;
    const card = await netWorthCard({
      ...worked,
      breakdowns: {
        ...worked.breakdowns,
        byCustodyMode: [
          worked.breakdowns.byCustodyMode[0],
          { custodyMode: "External", currencies: [amounts("JPY", 0, 50000)], folded: fold(line("JPY", 50000)) },
        ],
      },
    });

    const elsewhere = parts(card)[1];
    expect(within(elsewhere).getByText("Not converted")).toHaveClass("text-status-attention-foreground");
    expect(within(elsewhere).queryByText(/%$/)).not.toBeInTheDocument();
    expect(within(elsewhere).getByText("50,000 JPY")).toBeInTheDocument();
    expect(card.querySelector("[data-slot=parts-bar]")).toBeNull();
  });

  function tableOf(title: string) {
    const section = screen.getByRole("heading", { name: title }).closest("section")!;
    const headers = within(section).getAllByRole("columnheader");
    const rows = within(section).getAllByRole("row").slice(1);
    return {
      section,
      headers,
      names: headers.map((header) => header.textContent),
      rows,
      cells: rows.map((row) => within(row).getAllByRole("cell").map((cell) => cell.textContent)),
    };
  }

  it("C79: lists By currency ranked by the value in the reporting currency, with the ones not converted last", async () => {
    await netWorthCard();

    const table = tableOf("By currency");
    expect(table.names).toEqual(["Currency", "Cash", "Holdings", "Net", "In NZD"]);
    expect(table.cells).toEqual([
      ["NZD", "3,400.00", "5,000.00", "8,400.00", "8,400.00"],
      ["USD", "200.00", "800.00", "1,000.00", "1,600.00"],
      ["JPY", "0", "50,000", "50,000", "Not converted (no exchange rate)"],
    ]);
    for (const header of table.headers.slice(1)) {
      expect(header).toHaveClass("text-right");
    }
    expect(within(table.rows[0]).getAllByRole("cell")[4]).toHaveClass("text-right");
    expect(within(table.rows[2]).getByText("Not converted (no exchange rate)")).toHaveClass("text-status-attention-foreground");
    expect(screen.queryByRole("table", { name: "Per currency" })).not.toBeInTheDocument();
  });

  it("C79: says when the rate of a currency is too old, and shows Liabilities only when a row has one", async () => {
    const { netWorth: worked, amounts, fold, line } = workedExample;
    await netWorthCard({
      ...worked,
      currencies: [amounts("JPY", 0, 50000), amounts("NZD", 3400, 5000, 100), amounts("USD", 200, 800)],
      folded: fold(line("JPY", 50000), line("NZD", 8300), { ...line("USD", 1000), status: "StaleRate", value: null }),
    });

    const table = tableOf("By currency");
    expect(table.names).toEqual(["Currency", "Cash", "Holdings", "Liabilities", "Net", "In NZD"]);
    expect(table.cells).toEqual([
      ["NZD", "3,400.00", "5,000.00", "100.00", "8,300.00", "8,300.00"],
      ["JPY", "0", "50,000", "0", "50,000", "Not converted (no exchange rate)"],
      ["USD", "200.00", "800.00", "0.00", "1,000.00", "Not converted (exchange rate too old)"],
    ]);
  });

  it("C80: lists Top holdings in the order sent, with the market value and the value in the reporting currency", async () => {
    const { netWorth: worked } = workedExample;
    const [fnz, vti, toyota] = worked.breakdowns.topHoldings;
    await netWorthCard({
      ...worked,
      breakdowns: {
        ...worked.breakdowns,
        topHoldings: [vti, fnz, { ...toyota, folded: { status: "StaleRate", fx: null, value: null } }],
      },
    });

    const table = tableOf("Top holdings");
    expect(table.names).toEqual(["Holding", "Market value", "In NZD"]);
    expect(table.cells).toEqual([
      ["VTI", "800.00 USD", "1,280.00"],
      ["FNZ", "5,000.00 NZD", "5,000.00"],
      ["7203", "50,000 JPY", "Not converted (exchange rate too old)"],
    ]);
    expect(table.headers[1]).toHaveClass("text-right");
    expect(table.headers[2]).toHaveClass("text-right");
    expect(within(table.rows[2]).getByText("Not converted (exchange rate too old)")).toHaveClass("text-status-attention-foreground");
  });

  it("C81: lists By account type ranked by its value, with the amounts under the type and what is not counted", async () => {
    const { netWorth: worked, amounts, fold, line } = workedExample;
    await netWorthCard({
      ...worked,
      breakdowns: {
        ...worked.breakdowns,
        byAccountType: [
          { type: "Abroad", currencies: [amounts("JPY", 10, 0)], folded: fold(line("JPY", 10)) },
          ...worked.breakdowns.byAccountType,
        ],
      },
    });

    const table = tableOf("By account type");
    expect(table.names).toEqual(["Type", "In NZD"]);
    const [brokerage, bank, abroad] = table.rows;
    expect(within(brokerage).getByText("Brokerage")).toBeInTheDocument();
    expect(within(brokerage).getByText("50,000 JPY · 6,000.00 NZD · 1,000.00 USD")).toBeInTheDocument();
    expect(within(brokerage).getByText("7,600.00")).toBeInTheDocument();
    expect(within(brokerage).getByText("Not counting JPY")).toHaveClass("text-status-attention-foreground");
    expect(within(brokerage).getAllByRole("cell")[1]).toHaveClass("text-right");
    expect(within(bank).getByText("Bank")).toBeInTheDocument();
    expect(within(bank).getByText("2,400.00")).toBeInTheDocument();
    expect(within(bank).queryByText(/NZD/)).not.toBeInTheDocument();
    expect(within(abroad).getByText("Abroad")).toBeInTheDocument();
    expect(within(abroad).getByText("10 JPY")).toBeInTheDocument();
    expect(within(abroad).getByText("Not converted")).toHaveClass("text-status-attention-foreground");
  });

  it("C82: shows no note on rates, no In NZD column and no amounts under an entry when the only currency is the reporting currency", async () => {
    const { amounts, fold, line } = workedExample;
    const card = await netWorthCard({
      asOf: "2026-12-05T00:00:00.000Z",
      currencies: [amounts("NZD", 3400, 5000)],
      folded: fold(line("NZD", 8400)),
      breakdowns: {
        byCustomer: [],
        byCustodyMode: [
          { custodyMode: "Custodial", currencies: [amounts("NZD", 1000, 5000)], folded: fold(line("NZD", 6000)) },
          { custodyMode: "External", currencies: [amounts("NZD", 2400, 0)], folded: fold(line("NZD", 2400)) },
        ],
        byAccountType: [{ type: "Brokerage", currencies: [amounts("NZD", 1000, 5000)], folded: fold(line("NZD", 6000)) }],
        topHoldings: [
          { instrumentId: "fnz", symbol: "FNZ", quantity: 1000, marketValue: 5000, currency: "NZD", folded: { status: "Folded", fx: null, value: 5000 } },
        ],
      },
    });

    expect(within(card).getByText("8,400.00 NZD")).toBeInTheDocument();
    expect(within(card).queryByText(/exchange rates/)).not.toBeInTheDocument();
    const [platform, elsewhere] = parts(card);
    expect(within(platform).getAllByText(/NZD/).map((item) => item.textContent?.replace(/\s/g, " "))).toEqual(["6,000.00 NZD"]);
    expect(within(platform).getByText("71.4%")).toBeInTheDocument();
    expect(within(elsewhere).getByText("28.6%")).toBeInTheDocument();
    expect(card.querySelector("[data-slot=parts-bar]")).not.toBeNull();
    expect(tableOf("By currency").names).toEqual(["Currency", "Cash", "Holdings", "Net"]);
    expect(tableOf("Top holdings").names).toEqual(["Holding", "Market value"]);
    expect(tableOf("By account type").names).toEqual(["Type", "In NZD"]);
    expect(within(tableOf("By account type").rows[0]).queryByText(/NZD/)).not.toBeInTheDocument();
  });
});

describe("Customer Portal deposit instructions", () => {
  const reference = "K7M3Q9PXB";
  const custodialUsd = { type: "Brokerage", currency: "USD", depositReference: reference };
  const instructions = {
    accountId: "account-1",
    currency: "USD",
    reference,
    bankName: "Simulator Bank",
    accountName: "North Advisory Ltd Client Funds Trust Account",
    accountNumber: "02-0100-0123456-00",
  };
  const payInSentence = "Pay in USD only, and quote the reference exactly so the payment is matched to this account.";
  const notAvailable = "Deposit instructions are not available yet. Contact your adviser.";

  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: "/accounts/account-1",
      search: "",
      href: "http://localhost:3000/accounts/account-1",
      assign: vi.fn(),
    });
  });

  function instructionUrls(fetchMock: ReturnType<typeof vi.mocked<typeof fetch>>) {
    return urls(fetchMock).filter((url) => url.includes("/deposit-instructions"));
  }

  it("shows where to pay and which reference to quote on an Open Custodial account", async () => {
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: custodialUsd,
      depositInstructions: () => json(instructions),
    });

    const section = (await screen.findByRole("heading", { name: "How to pay in" })).closest("section")!;
    expect(await within(section).findByText("Simulator Bank")).toBeInTheDocument();
    expect(within(section).getByText("North Advisory Ltd Client Funds Trust Account")).toBeInTheDocument();
    expect(within(section).getByText("02-0100-0123456-00")).toBeInTheDocument();
    expect(within(section).getByText(reference)).toBeInTheDocument();
    expect(within(section).getByText(payInSentence)).toBeInTheDocument();
  });

  it("says the instructions are not available yet when the route returns 404", async () => {
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: custodialUsd,
      depositInstructions: () => new Response("", { status: 404 }),
    });

    const section = (await screen.findByRole("heading", { name: "How to pay in" })).closest("section")!;
    expect(await within(section).findByText(notAvailable)).toBeInTheDocument();
  });

  it("shows no section and calls no route on a Closed Custodial account", async () => {
    const { fetchMock } = renderAt("/accounts/account-1", me, [], "Custodial", {
      account: { ...custodialUsd, status: "Closed" },
      depositInstructions: () => json(instructions),
    });

    expect(await screen.findByRole("heading", { name: "Holdings" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "How to pay in" })).not.toBeInTheDocument();
    expect(screen.queryByText(notAvailable)).not.toBeInTheDocument();
    expect(instructionUrls(fetchMock)).toEqual([]);
  });

  it("shows no section and calls no route on an External account", async () => {
    const { fetchMock } = renderAt("/accounts/account-1", me, [], "External", {
      depositInstructions: () => json(instructions),
    });

    expect(await screen.findByRole("heading", { name: "Holdings" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "How to pay in" })).not.toBeInTheDocument();
    expect(instructionUrls(fetchMock)).toEqual([]);
  });
});

describe("Customer Portal bank accounts and withdrawals (withdrawals C22–C25)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: "/accounts/account-1",
      search: "",
      href: "http://localhost:3000/accounts/account-1",
      assign: vi.fn(),
    });
  });

  const custodialUsd = { type: "Brokerage", currency: "USD", depositReference: "K7M3Q9PXB" };

  function payee(status: string, accountNumber: string) {
    return {
      id: `payee-${accountNumber}`,
      customerId: me.id,
      currency: "USD",
      bankName: "ANZ",
      accountName: "J Smith",
      accountNumber,
      status,
      added: { by: { id: "a", name: "Ann Adviser" }, at: "2026-11-20T03:00:00Z" },
      review: null,
      removal: null,
      rowVersion: "AAAA",
    };
  }

  function withdrawal(status: string, requestedAt: string, id: string) {
    return {
      id,
      accountId: "account-1",
      customerId: me.id,
      nominatedBankAccount: { id: "payee", bankName: "ANZ", accountName: "J Smith", accountNumber: "****8900" },
      amount: 300,
      currency: "USD",
      reference: "K7M3Q9PXB",
      memo: null,
      status,
      requestedBy: { id: "a", name: "Ann Adviser" },
      requestedAt,
      decision: null,
      payment: null,
      payoutTransactionId: null,
      returnTransactionId: null,
      failureReason: null,
      returnReason: null,
      rowVersion: "AAAA",
    };
  }

  it("lists Pending and Verified bank accounts on the profile, with no add or remove control (C22)", async () => {
    renderAt("/profile", me, [], "External", {
      nominated: [payee("Verified", "06-0123-0456789-00"), payee("Pending", "111"), payee("Removed", "222")],
    });

    const section = (await screen.findByRole("heading", { name: "Bank accounts" })).closest("section")!;
    expect(await within(section).findByText("06-0123-0456789-00")).toBeInTheDocument();
    expect(within(section).getByText("Verified")).toHaveAttribute("data-tone", "done");
    expect(within(section).getByText("Being checked")).toHaveAttribute("data-tone", "progress");
    expect(within(section).queryByText("222")).not.toBeInTheDocument();
    expect(within(section).getByText("To change your bank accounts, contact your adviser.")).toBeInTheDocument();
    expect(within(section).queryByRole("button")).not.toBeInTheDocument();
  });

  it("shows Available to withdraw, and Reserved when cash is reserved (C23, C33)", async () => {
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: custodialUsd,
      cash: { currency: "USD", cashBalance: 1000, reservedCash: 300, availableCash: 700 },
    });

    expect(await screen.findByText("Available to withdraw")).toBeInTheDocument();
    expect(screen.getByText("700.00 USD")).toBeInTheDocument();
    expect(screen.getByText("Reserved")).toBeInTheDocument();
    expect(screen.getByText("300.00 USD")).toBeInTheDocument();
    expect(screen.getByText("Cash")).toBeInTheDocument();
    expect(screen.queryByText("From sales, not settled yet")).not.toBeInTheDocument();
  });

  it("shows the cash from sales that has not settled, and Available to withdraw without it (C33)", async () => {
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: custodialUsd,
      cash: { currency: "USD", cashBalance: 6200, reservedCash: 1055.25, availableCash: 5144.75, unsettledCash: 2000, withdrawableCash: 3144.75 },
    });

    expect(await screen.findByText("From sales, not settled yet")).toBeInTheDocument();
    expect(screen.getByText("2,000.00 USD")).toBeInTheDocument();
    expect(screen.getByText("1,055.25 USD")).toBeInTheDocument();
    expect(screen.getByText("3,144.75 USD")).toBeInTheDocument();
    expect(screen.queryByText("5,144.75 USD")).not.toBeInTheDocument();
  });

  it("lists open orders and those that ended in the last 30 days, in the Customer's words, with no action (C32)", async () => {
    const days = (count: number) => new Date(Date.now() - count * 86400000).toISOString();
    const order = (id: string, overrides: Record<string, unknown>) => ({
      id,
      instrument: { id: "i-1", symbol: "ACME.SIM", name: "Acme Holdings" },
      side: "Buy",
      quantity: 10,
      filledQuantity: 0,
      status: "Working",
      placedAt: "2026-11-23T02:10:00Z",
      closedAt: null,
      ...overrides,
    });
    const { fetchMock } = renderAt("/accounts/account-1", me, [], "Custodial", {
      account: custodialUsd,
      orders: [
        order("o-1", { status: "Placed" }),
        order("o-2", { status: "PartlyFilled", filledQuantity: 4, side: "Sell", quantity: 10 }),
        order("o-3", { status: "Filled", filledQuantity: 10, closedAt: days(2) }),
        order("o-4", { status: "Rejected", closedAt: days(3), instrument: { id: "i-2", symbol: "BETA.SIM", name: "Beta" } }),
        order("o-5", { status: "Cancelled", closedAt: days(4) }),
        order("o-6", { status: "Expired", closedAt: days(5) }),
        order("o-7", { status: "Filled", closedAt: days(40), instrument: { id: "i-3", symbol: "OLD.SIM", name: "Old" } }),
      ],
    });

    const table = await screen.findByRole("table", { name: "Orders" });
    const rows = within(table).getAllByRole("row").slice(1).map((row) =>
      within(row).getAllByRole("cell").slice(0, 2).map((cell) => cell.textContent));
    expect(rows).toEqual([
      ["Buy 10 ACME.SIM", "With the broker"],
      ["Sell 10 ACME.SIM", "Partly filled (4 of 10)"],
      ["Buy 10 ACME.SIM", "Done"],
      ["Buy 10 BETA.SIM", "Not accepted"],
      ["Buy 10 ACME.SIM", "Cancelled"],
      ["Buy 10 ACME.SIM", "Expired"],
    ]);
    // C84: each status is a badge with its tone.
    expect(within(table).getAllByRole("row").slice(1).map((row) => row.querySelector("[data-tone]")?.getAttribute("data-tone")))
      .toEqual(["progress", "progress", "done", "failed", "neutral", "neutral"]);
    expect(within(table).queryByText(/OLD\.SIM/)).not.toBeInTheDocument();
    expect(within(table).queryByRole("button")).not.toBeInTheDocument();
    expect(within(table).queryByRole("link")).not.toBeInTheDocument();
    expect(fetchMock.mock.calls.some(([input]) => String(input instanceof Request ? input.url : input).includes("/orders?accountId=account-1")))
      .toBe(true);
  });

  it("labels the order of a rebalance with no link and no action (C37)", async () => {
    const order = (id: string, rebalanceId: string | null) => ({
      id,
      instrument: { id: "i-1", symbol: "ACME.SIM", name: "Acme Holdings" },
      side: "Buy",
      quantity: 10,
      filledQuantity: 0,
      status: "Working",
      placedAt: "2026-11-23T02:10:00Z",
      closedAt: null,
      rebalanceId,
    });
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: custodialUsd,
      orders: [order("o-1", "12121212-0000-0000-0000-000000000001"), order("o-2", null)],
    });

    const table = await screen.findByRole("table", { name: "Orders" });
    const rows = within(table).getAllByRole("row").slice(1);
    expect(within(rows[0]).getByText("Rebalance")).toBeInTheDocument();
    expect(within(rows[1]).queryByText("Rebalance")).not.toBeInTheDocument();
    expect(within(table).queryByRole("link")).not.toBeInTheDocument();
    expect(within(table).queryByRole("button")).not.toBeInTheDocument();
  });

  it("labels a migrated opening balance and holdings with where they came from (C38)", async () => {
    const migration = { asOfDate: "2026-11-20", previousProvider: "Acme Wealth" };
    const opening = {
      id: "t-1", type: "Opening", bookedAt: "2026-11-24T02:15:00Z", memo: "Opening balance",
      cash: [{ accountId: "account-1", amount: 150000, currency: "USD" }], security: [],
      source: { kind: "Migration", id: "b-1" }, migration,
    };
    const holdings = {
      id: "t-2", type: "OpeningHoldings", bookedAt: "2026-11-24T02:15:00Z", memo: "Opening balance", cash: [],
      security: [{ accountId: "account-1", instrumentId: "i-1", quantity: 800 }],
      source: { kind: "Migration", id: "b-1" }, migration,
    };
    const typed = { id: "t-3", type: "Opening", bookedAt: "2026-10-01T02:13:00Z", memo: null, cash: [], security: [], source: { kind: "Seed", id: null } };
    renderAt("/accounts/account-1", me, [opening, holdings, typed], "Custodial", { account: custodialUsd, orders: [] });

    expect(await screen.findByText("Opening balance")).toBeInTheDocument();
    expect(screen.getByText("Holdings transferred in")).toBeInTheDocument();
    expect(screen.getAllByText("From Acme Wealth, as at 2026-11-20")).toHaveLength(2);
    expect(screen.getByText("Opening")).toBeInTheDocument();
  });

  it("asks for no orders on an External account (C32)", async () => {
    const { fetchMock } = renderAt("/accounts/account-1");

    expect(await screen.findByText("No holdings.")).toBeInTheDocument();
    expect(fetchMock.mock.calls.some(([input]) => String(input instanceof Request ? input.url : input).includes("/orders")))
      .toBe(false);
    expect(screen.queryByRole("table", { name: "Orders" })).not.toBeInTheDocument();
  });

  it("labels a fill by what was bought or sold, with its trade date, settlement and contract note (C34)", async () => {
    const fill = (id: string, type: string, quantity: number, settledAt: string | null) => ({
      id,
      type,
      bookedAt: "2026-11-23T02:13:00Z",
      memo: null,
      cash: [{ accountId: "account-1", amount: type === "Buy" ? -400.48 : 400.48, currency: "USD" }],
      security: [{ accountId: "account-1", instrumentId: "i-1", quantity }],
      source: { kind: "OrderFill", id: "o-1" },
      execution: { orderId: "o-1", price: 100.12, tradeDate: "2026-11-23", settlementDate: "2026-11-25", brokerReference: "CN-1", settledAt },
    });
    const hand = {
      id: "t-3", type: "Buy", bookedAt: "2026-10-01T02:13:00Z", memo: null, cash: [], security: [], source: { kind: "Rebalance", id: "r" },
    };
    renderAt("/accounts/account-1", me, [fill("t-1", "Buy", 4, null), fill("t-2", "Sell", -4, "2026-11-25T00:10:00Z"), hand], "Custodial", {
      account: custodialUsd,
      orders: [{
        id: "o-1", instrument: { id: "i-1", symbol: "ACME.SIM", name: "Acme Holdings" }, side: "Buy", quantity: 4, filledQuantity: 4,
        status: "Filled", placedAt: "2026-11-23T02:10:00Z", closedAt: "2026-11-23T02:13:00Z",
      }],
    });

    expect(await screen.findByText("Bought 4 ACME.SIM at 100.12")).toBeInTheDocument();
    expect(screen.getByText("Sold 4 ACME.SIM at 100.12")).toBeInTheDocument();
    expect(screen.getByText("Settles 25 Nov")).toBeInTheDocument();
    expect(screen.getByText("Settled")).toBeInTheDocument();
    expect(screen.getAllByText("Trade date 2026-11-23")).toHaveLength(2);
    expect(screen.getAllByText("Contract note CN-1")).toHaveLength(2);
    // A trade that is not a fill keeps its row.
    expect(screen.getByText("Buy")).toBeInTheDocument();
  });

  it("labels the Reversal of a broken fill, and shows Cancelled on the fill in place of the settlement (C36)", async () => {
    const execution = {
      orderId: "o-1", price: 100.12, tradeDate: "2026-11-23", settlementDate: "2026-11-25", brokerReference: "CN-1", settledAt: null,
      brokenAt: "2026-11-24T04:10:02Z",
    };
    const fill = {
      id: "t-1", type: "Buy", bookedAt: "2026-11-23T02:13:00Z", memo: null,
      cash: [{ accountId: "account-1", amount: -405.48, currency: "USD" }],
      security: [{ accountId: "account-1", instrumentId: "i-1", quantity: 4 }],
      source: { kind: "OrderFill", id: "o-1" },
      execution,
    };
    const reversal = {
      ...fill, id: "t-2", type: "Reversal", bookedAt: "2026-11-24T04:10:03Z",
      cash: [{ accountId: "account-1", amount: 405.48, currency: "USD" }],
      security: [{ accountId: "account-1", instrumentId: "i-1", quantity: -4 }],
    };
    renderAt("/accounts/account-1", me, [reversal, fill], "Custodial", {
      account: custodialUsd,
      orders: [{
        id: "o-1", instrument: { id: "i-1", symbol: "ACME.SIM", name: "Acme Holdings" }, side: "Buy", quantity: 4, filledQuantity: 0,
        status: "Cancelled", placedAt: "2026-11-23T02:10:00Z", closedAt: "2026-11-24T04:10:03Z",
      }],
    });

    expect(await screen.findByText("Trade cancelled by the broker: Bought 4 ACME.SIM at 100.12")).toBeInTheDocument();
    const fillRow = screen.getByText("Bought 4 ACME.SIM at 100.12").closest("tr")!;
    expect(within(fillRow).getByText("Cancelled")).toBeInTheDocument();
    expect(screen.queryByText("Settles 25 Nov")).not.toBeInTheDocument();
  });

  it("links the trade documents that were made on a fill and on its Reversal, and nothing else (C100)", async () => {
    const createObjectURL = vi.fn((_blob: Blob) => "blob:document");
    Object.defineProperty(URL, "createObjectURL", { configurable: true, value: createObjectURL });
    Object.defineProperty(URL, "revokeObjectURL", { configurable: true, value: vi.fn() });
    const execution = (documents: unknown) => ({
      orderId: "o-1", price: 100.12, tradeDate: "2026-11-23", settlementDate: "2026-11-25", brokerReference: "CN-1", settledAt: null,
      brokenAt: "2026-11-24T04:10:02Z", documents,
    });
    const both = {
      confirmation: { executionId: "e-confirmation", status: "Succeeded" },
      cancellation: { executionId: "e-notice", status: "Succeeded" },
    };
    const row = (id: string, type: string, quantity: number, documents: unknown) => ({
      id, type, bookedAt: "2026-11-23T02:13:00Z", memo: null,
      cash: [{ accountId: "account-1", amount: quantity > 0 ? -405.48 : 405.48, currency: "USD" }],
      security: [{ accountId: "account-1", instrumentId: "i-1", quantity }],
      source: { kind: "OrderFill", id: "o-1" },
      execution: execution(documents),
    });
    const { fetchMock } = renderAt("/accounts/account-1", me, [
      row("t-2", "Reversal", -4, both),
      row("t-1", "Buy", 4, both),
      row("t-3", "Buy", 1, { confirmation: { executionId: "e-queued", status: "Queued" }, cancellation: null }),
      row("t-4", "Buy", 2, { confirmation: { executionId: "e-failed", status: "Failed" }, cancellation: null }),
      row("t-5", "Buy", 3, { confirmation: null, cancellation: null }),
    ], "Custodial", {
      account: custodialUsd,
      execution: { id: "e-confirmation" },
      orders: [{
        id: "o-1", instrument: { id: "i-1", symbol: "ACME.SIM", name: "Acme Holdings" }, side: "Buy", quantity: 10, filledQuantity: 6,
        status: "Cancelled", placedAt: "2026-11-23T02:10:00Z", closedAt: "2026-11-24T04:10:03Z",
      }],
    });

    const reversalRow = (await screen.findByText("Trade cancelled by the broker: Bought 4 ACME.SIM at 100.12")).closest("tr")!;
    expect(within(reversalRow).getByRole("button", { name: "Cancellation notice" })).toBeInTheDocument();
    expect(within(reversalRow).queryByRole("button", { name: "Trade confirmation" })).not.toBeInTheDocument();
    const fillRow = screen.getByText("Bought 4 ACME.SIM at 100.12").closest("tr")!;
    expect(within(fillRow).getByRole("button", { name: "Trade confirmation" })).toBeInTheDocument();
    expect(within(fillRow).queryByRole("button", { name: "Cancellation notice" })).not.toBeInTheDocument();
    expect(screen.getAllByRole("button", { name: "Trade confirmation" })).toHaveLength(1);

    fireEvent.click(within(fillRow).getByRole("button", { name: "Trade confirmation" }));

    await waitFor(() => expect(createObjectURL).toHaveBeenCalled());
    expect(urls(fetchMock).some((url) => url.endsWith("/api/reports/executions/e-confirmation/download"))).toBe(true);
  });

  it("shows the quantity a sell order or a transfer out reserves under a holding (C35, in-kind-transfers C41)", async () => {
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: custodialUsd,
      holdings: [
        { id: "h-1", instrumentId: "i-1", symbol: "ACME.SIM", name: "Acme Holdings", quantity: 100, reservedQuantity: 40 },
        { id: "h-2", instrumentId: "i-2", symbol: "BETA.SIM", name: "Beta", quantity: 5, reservedQuantity: 0 },
      ],
    });

    expect(await screen.findByText("40 reserved for a sale or a transfer")).toBeInTheDocument();
    expect(screen.getAllByText(/reserved for a sale or a transfer/)).toHaveLength(1);
  });

  it("hides Reserved when nothing is reserved (C23)", async () => {
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: custodialUsd,
      cash: { currency: "USD", cashBalance: 1000, reservedCash: 0, availableCash: 1000 },
    });

    expect(await screen.findByText("Available to withdraw")).toBeInTheDocument();
    expect(screen.queryByText("Reserved")).not.toBeInTheDocument();
  });

  it("C84: shows each status of a withdrawal and the status of the account as a badge with its tone", async () => {
    const recent = new Date(Date.now() - 5 * 86400000).toISOString();
    const statuses = ["Requested", "Approved", "Sent", "Paid", "Rejected", "Cancelled", "Failed", "Returned"];
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: custodialUsd,
      withdrawals: statuses.map((status) => withdrawal(status, recent, `w-${status}`)),
    });

    const section = (await screen.findByRole("heading", { name: "Withdrawals" })).closest("section")!;
    await within(section).findByText("Waiting for approval");
    const tones = within(section).getAllByRole("row").slice(1).map((row) => {
      const badge = row.querySelector("[data-tone]");
      return [badge?.textContent, badge?.getAttribute("data-tone")];
    });
    expect(tones).toEqual([
      ["Waiting for approval", "progress"],
      ["Approved", "progress"],
      ["Sent to bank", "progress"],
      ["Paid", "done"],
      ["Rejected", "failed"],
      ["Cancelled", "neutral"],
      ["Bank refused", "failed"],
      ["Returned by bank", "failed"],
    ]);
    expect(screen.getByText("Open")).toHaveAttribute("data-tone", "done");
  });

  it("C85: aligns the quantity of a holding, the amount of a withdrawal and the amount of an activity row right", async () => {
    const recent = new Date(Date.now() - 5 * 86400000).toISOString();
    renderAt("/accounts/account-1", me, [
      { id: "tx-1", type: "TransferIn", bookedAt: recent, memo: null, cash: [{ accountId: "account-1", amount: 1250.5, currency: "USD" }] },
    ], "Custodial", {
      account: custodialUsd,
      holdings: [{ id: "h-1", symbol: "ACME.SIM", name: "Acme", quantity: 1000, reservedQuantity: 0, unsettledQuantity: 0 }],
      withdrawals: [withdrawal("Requested", recent, "w-1")],
    });

    const numericOf = async (title: string) => {
      const section = (await screen.findByRole("heading", { name: title })).closest("section")!;
      const table = await within(section).findByRole("table");
      const headers = within(table).getAllByRole("columnheader");
      const cells = within(within(table).getAllByRole("row")[1]).getAllByRole("cell");
      return {
        headers: headers.map((cell) => [cell.textContent, cell.classList.contains("text-right")]),
        cells: cells.map((cell) => cell.classList.contains("text-right")),
      };
    };
    expect(await numericOf("Holdings")).toEqual({ headers: [["Symbol", false], ["Quantity", true]], cells: [false, true] });
    expect(await numericOf("Withdrawals")).toEqual({
      headers: [["Requested", false], ["Amount", true], ["To", false], ["Status", false]],
      cells: [false, true, false, false],
    });
    expect(await numericOf("Activity")).toEqual({
      headers: [["Type", false], ["Booked at", false], ["Amount", true]],
      cells: [false, false, true],
    });
    // C86: an amount of money by formatMoney, with the minor unit of its currency.
    expect(screen.getByRole("cell", { name: "300.00 USD" })).toBeInTheDocument();
    expect(screen.getByRole("cell", { name: "1,250.50 USD" })).toBeInTheDocument();
  });

  it("lists open withdrawals and those of the last 90 days, with no action (C24)", async () => {
    const recent = new Date(Date.now() - 5 * 86400000).toISOString();
    const old = new Date(Date.now() - 120 * 86400000).toISOString();
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: custodialUsd,
      withdrawals: [
        withdrawal("Requested", old, "w-open"),
        withdrawal("Paid", recent, "w-recent"),
        withdrawal("Rejected", old, "w-old"),
      ],
    });

    const section = (await screen.findByRole("heading", { name: "Withdrawals" })).closest("section")!;
    expect(await within(section).findByText("Waiting for approval")).toBeInTheDocument();
    expect(within(section).getByText("Paid")).toBeInTheDocument();
    expect(within(section).queryByText("Rejected")).not.toBeInTheDocument();
    expect(within(section).getAllByText("****8900")).toHaveLength(2);
    expect(within(section).queryByRole("button")).not.toBeInTheDocument();
  });

  it("labels a payout as Withdrawal with its value date and keeps Reversal and TransferOut (C25)", async () => {
    const payout = {
      id: "75555555-5555-5555-5555-555555555555",
      tenantId: "22222222-2222-2222-2222-222222222222",
      type: "TransferOut",
      bookedAt: "2026-11-20T04:07:02Z",
      memo: "Withdrawal",
      reference: null,
      originalTransactionId: null,
      reversedByTransactionId: null,
      rowVersion: "AAAA",
      source: { kind: "Payment", id: "w" },
      cash: [{ accountId: "account-1", customerId: me.id, amount: -300, currency: "USD" }],
      security: [],
      bankReceipt: null,
      payment: { valueDate: "2026-11-20", reference: "K7M3Q9PXB", payeeName: "J Smith", payeeAccount: "****8900" },
    };
    renderAt("/accounts/account-1", me, [
      payout,
      { ...payout, id: "76666666-6666-6666-6666-666666666666", type: "Reversal", originalTransactionId: payout.id,
        cash: [{ accountId: "account-1", customerId: me.id, amount: 300, currency: "USD" }] },
      { ...payout, id: "77777777-7777-7777-7777-777777777777", source: { kind: "Manual", id: null }, payment: null, memo: null,
        cash: [{ accountId: "account-1", customerId: me.id, amount: -20, currency: "USD" }] },
    ], "Custodial", { account: custodialUsd });

    const row = await screen.findByRole("row", { name: /^Withdrawal/ });
    expect(row).toHaveTextContent("Value date 2026-11-20");
    expect(row).toHaveTextContent("-300.00 USD");
    expect(screen.getByRole("row", { name: /^Reversal/ })).not.toHaveTextContent("Withdrawal");
    expect(screen.getByRole("row", { name: /^TransferOut/ })).toHaveTextContent("-20.00 USD");
  });
});

describe("Customer Portal account closure (account-closure C26, C27)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: "/accounts/account-1",
      search: "",
      href: "http://localhost:3000/accounts/account-1",
      assign: vi.fn(),
    });
  });

  const closure = {
    id: "closure-1",
    status: "InProgress",
    payoutAmount: 300,
    withdrawalId: "w-closure",
    requestedAt: "2026-11-22T03:00:00Z",
    completedAt: null,
  };
  const custodialUsd = { type: "Brokerage", currency: "USD", depositReference: "K7M3Q9PXB" };
  const closureWithdrawal = {
    id: "w-closure",
    accountId: "account-1",
    customerId: me.id,
    nominatedBankAccount: { id: "payee", bankName: "ANZ", accountName: "J Smith", accountNumber: "****8900" },
    amount: 300,
    currency: "USD",
    reference: "K7M3Q9PXB",
    memo: null,
    status: "Requested",
    requestedBy: { id: "a", name: "Ann Adviser" },
    requestedAt: "2026-11-22T03:00:00Z",
    decision: null,
    payment: null,
    payoutTransactionId: null,
    returnTransactionId: null,
    failureReason: null,
    returnReason: null,
    accountClosureId: "closure-1",
    rowVersion: "AAAA",
  };

  it("notes that a closing account is being closed, what is paid and to which bank account (C26)", async () => {
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: { ...custodialUsd, closure },
      cash: { currency: "USD", cashBalance: 300.004, reservedCash: 300, availableCash: 0.004 },
      withdrawals: [closureWithdrawal],
    });

    expect(await screen.findByText("This account is being closed. 300.00 USD is being paid to your bank account ****8900."))
      .toBeInTheDocument();
  });

  it("notes when a Closed account was closed by its closure (C26)", async () => {
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: { ...custodialUsd, status: "Closed", closure: { ...closure, status: "Completed", completedAt: "2026-11-23T03:00:00Z" } },
      withdrawals: [{ ...closureWithdrawal, status: "Paid" }],
    });

    expect(await screen.findByText("Closed on 2026-11-23.")).toBeInTheDocument();
    expect(screen.queryByText(/is being closed/)).not.toBeInTheDocument();
  });

  it("shows no note for an account without a closure, or with a Cancelled one (C26)", async () => {
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: { ...custodialUsd, closure: { ...closure, status: "Cancelled" } },
    });

    expect(await screen.findByText("Available to withdraw")).toBeInTheDocument();
    expect(screen.queryByText(/is being closed/)).not.toBeInTheDocument();
    expect(screen.queryByText(/^Closed on/)).not.toBeInTheDocument();
  });

  it("labels the closure's write-off Rounding write-off, and keeps the label of another CloseOut (C27)", async () => {
    const writeOff = {
      id: "78888888-8888-8888-8888-888888888888",
      tenantId: "22222222-2222-2222-2222-222222222222",
      type: "CloseOut",
      bookedAt: "2026-11-23T03:00:00Z",
      memo: "Account closure remainder",
      reference: null,
      originalTransactionId: null,
      reversedByTransactionId: null,
      rowVersion: "AAAA",
      source: { kind: "AccountClosure", id: "closure-1" },
      cash: [{ accountId: "account-1", customerId: me.id, amount: -0.004, currency: "USD" }],
      security: [],
      bankReceipt: null,
      payment: null,
    };
    renderAt("/accounts/account-1", me, [
      writeOff,
      { ...writeOff, id: "79999999-9999-9999-9999-999999999999", source: { kind: "Manual", id: null }, memo: null },
    ], "Custodial", { account: custodialUsd });

    expect(await screen.findByRole("row", { name: /^Rounding write-off/ })).toHaveTextContent("-0.004 USD");
    expect(screen.getByRole("row", { name: /^CloseOut/ })).toBeInTheDocument();
  });
});

describe("Customer Portal interest (interest-run C28–C30)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: "/profile",
      search: "",
      href: "http://localhost:3000/profile",
      assign: vi.fn(),
    });
  });

  const custodialUsd = { type: "Brokerage", currency: "USD", depositReference: "K7M3Q9PXB" };
  const posting = {
    id: "71111111-1111-1111-1111-111111111111",
    tenantId: "22222222-2222-2222-2222-222222222222",
    type: "Interest",
    bookedAt: "2027-01-01T00:30:04Z",
    memo: "Interest",
    reference: null,
    originalTransactionId: null,
    reversedByTransactionId: null,
    rowVersion: "AAAA",
    source: { kind: "InterestRun", id: "run-1" },
    interest: { periodFrom: "2026-12-02", periodTo: "2026-12-31", days: 30, accruedAmount: 12.328767, grossAmount: 12.33 },
    cash: [
      { accountId: "account-1", customerId: me.id, role: "Principal", amount: 12.33, currency: "USD", tax: null },
      {
        accountId: "account-1", customerId: me.id, role: "Tax", amount: -2.16, currency: "USD",
        tax: { kind: "Rwt", ratePercent: 17.5, basisAmount: 12.33, amount: 2.16, currency: "USD" },
      },
    ],
    security: [],
    bankReceipt: null,
    payment: null,
  };

  it("shows the Customer's tax details, read only (C28)", async () => {
    renderAt("/profile", me, [], "External", {
      taxProfile: {
        taxResidency: "NewZealand",
        irdNumberHeld: true,
        irdNumber: null,
        rwtRatePercent: 17.5,
        withholding: { kind: "Rwt", ratePercent: 17.5, basis: "Elected" },
        investorRate: null,
        investorRates: [10.5, 17.5, 28],
        fundTaxRate: { ratePercent: 28, basis: "NotNotified" },
        updatedBy: null,
        updatedAt: "2026-11-22T03:00:00Z",
        rowVersion: "AAAB",
      },
    });

    expect(await screen.findByText("Tax details")).toBeInTheDocument();
    expect(screen.getByText("New Zealand")).toBeInTheDocument();
    expect(screen.getByText("On file")).toBeInTheDocument();
    expect(screen.getByText("17.5 %")).toBeInTheDocument();
    expect(screen.getByText("Tax taken from your interest: 17.5 %")).toBeInTheDocument();
    // "Your details" ends with the same sentence (customer-portal-due-diligence C101).
    const taxCard = screen.getByText("Tax details").closest("[data-slot=card]") as HTMLElement;
    expect(within(taxCard).getByText("To change these details, contact your adviser.")).toBeInTheDocument();
  });

  it("shows Not on file and the non-declaration rate when nothing is saved (C28)", async () => {
    renderAt("/profile", me);

    expect(await screen.findByText("Not on file")).toBeInTheDocument();
    expect(screen.getByText("Not chosen")).toBeInTheDocument();
    expect(screen.getByText("Tax taken from your interest: 45 %")).toBeInTheDocument();
  });

  it("shows the interest earned so far on a Custodial account, rounded down to the cent (C29)", async () => {
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: { ...custodialUsd, accruedInterest: 4.5295479, interestAccruedThrough: "2026-12-12" },
      cash: { currency: "USD", cashBalance: 5000, reservedCash: 0, availableCash: 5000 },
    });

    expect(await screen.findByText("Interest earned so far this period: 4.52 USD")).toBeInTheDocument();
    expect(screen.getByText("Paid after the end of the month.")).toBeInTheDocument();
  });

  it("shows no interest line without accrued interest (C29)", async () => {
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: { ...custodialUsd, accruedInterest: 0, interestAccruedThrough: null },
      cash: { currency: "USD", cashBalance: 5000, reservedCash: 0, availableCash: 5000 },
    });

    expect(await screen.findByText("Available to withdraw")).toBeInTheDocument();
    expect(screen.queryByText(/Interest earned so far/)).not.toBeInTheDocument();
  });

  it("labels an interest posting with its period, gross, tax withheld and net (C30)", async () => {
    const handInterest = {
      ...posting,
      id: "72222222-2222-2222-2222-222222222222",
      source: { kind: "Manual", id: null },
      interest: null,
      cash: [{ accountId: "account-1", customerId: me.id, role: "Principal", amount: 5, currency: "USD", tax: null }],
    };
    renderAt("/accounts/account-1", me, [posting, handInterest], "Custodial", {
      account: custodialUsd,
      cash: { currency: "USD", cashBalance: 5000, reservedCash: 0, availableCash: 5000 },
    });

    const row = await screen.findByRole("row", { name: /2026-12-02 to 2026-12-31/ });
    expect(row).toHaveTextContent("Interest");
    expect(row).toHaveTextContent("Gross 12.33 USD");
    expect(row).toHaveTextContent("Tax withheld (RWT 17.5 %) 2.16 USD");
    expect(row).toHaveTextContent("10.17 USD");
    const hand = screen.getAllByRole("row").find((item) => item.textContent?.includes("5.00 USD"));
    expect(hand).toBeDefined();
    expect(hand).not.toHaveTextContent("Tax withheld");
  });
});

describe("Customer Portal corporate actions (corporate-actions C31)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: "/accounts/account-1",
      search: "",
      href: "http://localhost:3000/accounts/account-1",
      assign: vi.fn(),
    });
  });

  const custodialUsd = { type: "Brokerage", currency: "USD", depositReference: "K7M3Q9PXB" };

  function entitlementPosting(id: string, kind: string, ratioNew: number, ratioHeld: number, before: number, after: number) {
    return {
      id,
      tenantId: "22222222-2222-2222-2222-222222222222",
      type: kind === "Bonus" ? "Bonus" : "Split",
      bookedAt: "2026-11-24T03:41:02Z",
      memo: `${kind} ${ratioNew} for ${ratioHeld}`,
      reference: null,
      originalTransactionId: null,
      reversedByTransactionId: null,
      rowVersion: "AAAA",
      source: { kind: "CorporateAction", id: "ca-1" },
      corporateAction: {
        id: "ca-1", kind, ratioNew, ratioHeld, exDate: "2026-11-24", recordDate: null, paymentDate: null,
        quantityBefore: before, quantityAfter: after,
      },
      cash: [],
      security: [{ accountId: "account-1", customerId: me.id, instrumentId: "i-1", quantity: after - before, cost: 0, costCurrency: "USD" }],
      bankReceipt: null,
      payment: null,
      interest: null,
    };
  }

  it("labels an entitlement posting with its kind and ratio, the quantities and the ex-date, and no cash amount", async () => {
    const handSplit = {
      ...entitlementPosting("74444444-4444-4444-4444-444444444444", "Split", 2, 1, 100, 200),
      source: { kind: "Manual", id: null },
      corporateAction: null,
      memo: "Hand split",
    };
    renderAt("/accounts/account-1", me, [
      entitlementPosting("71111111-1111-1111-1111-111111111111", "Split", 2, 1, 100, 200),
      entitlementPosting("72222222-2222-2222-2222-222222222222", "Consolidation", 1, 10, 105, 10.5),
      entitlementPosting("73333333-3333-3333-3333-333333333333", "Bonus", 1, 5, 12.34567891, 14.81481469),
      handSplit,
    ], "Custodial", {
      account: custodialUsd,
      cash: { currency: "USD", cashBalance: 0, reservedCash: 0, availableCash: 0 },
    });

    const split = await screen.findByRole("row", { name: /Share split 2 for 1/ });
    expect(split).toHaveTextContent("100 → 200 shares");
    expect(split).toHaveTextContent("Ex-date 2026-11-24");
    expect(split).not.toHaveTextContent("USD");
    expect(screen.getByRole("row", { name: /Share consolidation 1 for 10/ })).toHaveTextContent("105 → 10.5 shares");
    expect(screen.getByRole("row", { name: /Bonus issue 1 for 5/ })).toHaveTextContent("12.34567891 → 14.81481469 shares");
    const hand = screen.getAllByRole("row").filter((row) => row.textContent?.startsWith("Split"));
    expect(hand).toHaveLength(1);
    expect(hand[0]).not.toHaveTextContent("Ex-date");
  });
});

describe("Customer Portal dividends (dividends C42–C44)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: "/accounts/account-1",
      search: "",
      href: "http://localhost:3000/accounts/account-1",
      assign: vi.fn(),
    });
  });

  const custodialUsd = { type: "Brokerage", currency: "USD", depositReference: "K7M3Q9PXB" };
  const usdCash = { currency: "USD", cashBalance: 0, reservedCash: 0, availableCash: 0 };

  function dividendPosting(reinvested: boolean) {
    const leg = (role: string, amount: number, tax: unknown = null) =>
      ({ accountId: "account-1", customerId: me.id, role, amount, currency: "USD", fee: null, tax });
    return {
      id: reinvested ? "75555555-5555-5555-5555-555555555555" : "76666666-6666-6666-6666-666666666666",
      tenantId: "22222222-2222-2222-2222-222222222222",
      type: "Dividend",
      bookedAt: "2026-11-24T04:10:31Z",
      memo: "Dividend ACME.SIM 1.00 per share",
      reference: null,
      originalTransactionId: null,
      reversedByTransactionId: null,
      rowVersion: "AAAA",
      source: { kind: "CorporateAction", id: "ca-1" },
      corporateAction: null,
      dividend: {
        corporateActionId: "ca-1", instrument: { id: "i-1", symbol: "ACME.SIM", name: "Acme" }, quantity: 100, amountPerShare: 1,
        currency: "USD", taxSource: "NewZealand", imputationCredit: 2.5,
        reinvestedQuantity: reinvested ? 2.68 : null, reinvestmentPrice: reinvested ? 25 : null,
        exDate: "2026-11-26", recordDate: null, paymentDate: "2026-11-30",
      },
      cash: [
        leg("Principal", 100),
        leg("Tax", -15, { kind: "ForeignWithholding", ratePercent: 15, basisAmount: 100, amount: 15, currency: "USD" }),
        leg("Tax", -18, { kind: "Rwt", ratePercent: 33, basisAmount: 100, amount: 18, currency: "USD" }),
        ...(reinvested ? [leg("Reinvestment", -67)] : []),
      ],
      security: reinvested ? [{ accountId: "account-1", customerId: me.id, instrumentId: "i-1", quantity: 2.68, cost: 67, costCurrency: "USD" }] : [],
      bankReceipt: null,
      payment: null,
      interest: null,
    };
  }

  it("labels a dividend with its shares, gross, taxes, credit and net (C42)", async () => {
    renderAt("/accounts/account-1", me, [dividendPosting(false)], "Custodial", { account: custodialUsd, cash: usdCash });

    const row = await screen.findByRole("row", { name: /Dividend ACME.SIM/ });
    expect(row).toHaveTextContent("100 shares × 1.00");
    expect(row).toHaveTextContent("Gross 100.00 USD");
    expect(row).toHaveTextContent("Foreign tax 15 % 15.00 USD");
    expect(row).toHaveTextContent("RWT 33 % 18.00 USD");
    expect(row).toHaveTextContent("Imputation credit 2.50 USD");
    expect(row).toHaveTextContent("67.00 USD");
    expect(row).not.toHaveTextContent("Reinvested");
  });

  it("shows the reinvestment of a reinvested dividend and a net of zero (C43)", async () => {
    renderAt("/accounts/account-1", me, [dividendPosting(true)], "Custodial", { account: custodialUsd, cash: usdCash });

    const row = await screen.findByRole("row", { name: /Dividend ACME.SIM/ });
    expect(row).toHaveTextContent("Reinvested in 2.68 shares at 25.00");
    expect(row).toHaveTextContent("0.00 USD");
  });

  it("says whether dividends are reinvested, read only (C44)", async () => {
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: { ...custodialUsd, reinvestDividends: true }, cash: usdCash,
    });

    expect(await screen.findByText("Dividends are reinvested")).toBeInTheDocument();
    expect(screen.getByText("Ask your adviser to change this.")).toBeInTheDocument();
    expect(screen.queryByRole("checkbox", { name: /Reinvest/ })).not.toBeInTheDocument();
  });

  it("says dividends are paid in cash (C44)", async () => {
    renderAt("/accounts/account-1", me, [], "Custodial", { account: { ...custodialUsd, reinvestDividends: false }, cash: usdCash });
    expect(await screen.findByText("Dividends are paid in cash")).toBeInTheDocument();
  });
});

describe("Customer Portal in-kind transfers (in-kind-transfers C39–C41)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: "/accounts/account-1",
      search: "",
      href: "http://localhost:3000/accounts/account-1",
      assign: vi.fn(),
    });
  });

  const custodialUsd = { type: "Brokerage", currency: "USD", depositReference: "K7M3Q9PXB" };

  function transfer(id: string, status: string, direction: string, requestedAt: string, completedAt: string | null = null) {
    return {
      id,
      accountId: "account-1",
      customerId: me.id,
      direction,
      instrument: { id: "i-1", symbol: "ACME.SIM", name: "Acme Simulated" },
      quantity: 100,
      currency: "USD",
      cost: null,
      acquiredOn: null,
      changesBeneficialOwner: false,
      counterparty: { name: "Harbour Brokers", account: "HB-0044172", holderName: "J Smith" },
      memo: null,
      status,
      requestedBy: { id: "a", name: "Ann Adviser" },
      requestedAt,
      decision: null,
      send: null,
      failureReason: null,
      setAside: null,
      transactionId: null,
      completedAt,
      rowVersion: "AAAA",
    };
  }

  it("C84: shows each status of a transfer as a badge with its tone", async () => {
    const recent = new Date(Date.now() - 5 * 86400000).toISOString();
    const statuses = ["Requested", "Approved", "Sent", "Completed", "Rejected", "Cancelled", "Failed", "SetAside"];
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: custodialUsd,
      transfers: statuses.map((status) => transfer(`t-${status}`, status, "In", recent)),
    });

    const section = (await screen.findByRole("heading", { name: "Transfers" })).closest("section")!;
    await within(section).findByText("Being checked");
    const tones = within(section).getAllByRole("row").slice(1).map((row) => {
      const badge = row.querySelector("[data-tone]");
      return [badge?.textContent, badge?.getAttribute("data-tone")];
    });
    expect(tones).toEqual([
      ["Being checked", "progress"],
      ["On its way", "progress"],
      ["On its way", "progress"],
      ["Done", "done"],
      ["Not accepted", "failed"],
      ["Cancelled", "neutral"],
      ["Not completed", "failed"],
      ["Not completed", "failed"],
    ]);
  });

  it("lists open transfers and those that ended in the last 30 days, in the Customer's words, with no action (C39)", async () => {
    const recent = new Date(Date.now() - 5 * 86400000).toISOString();
    const old = new Date(Date.now() - 60 * 86400000).toISOString();
    const { fetchMock } = renderAt("/accounts/account-1", me, [], "Custodial", {
      account: custodialUsd,
      transfers: [
        transfer("t-open", "Sent", "In", old),
        transfer("t-done", "Completed", "Out", old, recent),
        transfer("t-old", "Completed", "In", old, old),
      ],
    });

    const section = (await screen.findByRole("heading", { name: "Transfers" })).closest("section")!;
    expect(await within(section).findByText("100 ACME.SIM from Harbour Brokers")).toBeInTheDocument();
    expect(within(section).getByText("On its way")).toBeInTheDocument();
    expect(within(section).getByText("100 ACME.SIM to Harbour Brokers")).toBeInTheDocument();
    expect(within(section).getAllByText("Done")).toHaveLength(1);
    expect(within(section).queryByRole("button")).not.toBeInTheDocument();
    const lookup = urls(fetchMock).find((url) => url.includes("/in-kind-transfers"))!;
    expect(new URL(lookup, "http://localhost").searchParams.get("accountId")).toBe("account-1");
  });

  it("labels the postings of a transfer, and keeps StockIn without one (C40)", async () => {
    const posting = (id: string, type: string, quantity: number, inKindTransfer: unknown) => ({
      id,
      type,
      bookedAt: "2026-11-24T01:12:00Z",
      memo: null,
      cash: [],
      security: [{ accountId: "account-1", instrumentId: "i-1", quantity, cost: 9500 }],
      inKindTransfer,
    });
    const detail = (direction: string) => ({
      transferId: "t-1",
      direction,
      counterpartyName: "Harbour Brokers",
      counterpartyAccount: "****4172",
      changesBeneficialOwner: false,
      acquiredOn: null,
      settlementDate: "2026-11-24",
      custodianReference: "w-M12",
    });
    renderAt("/accounts/account-1", me, [
      posting("tx-in", "StockIn", 100, detail("In")),
      posting("tx-out", "StockOut", -40, detail("Out")),
      posting("tx-hand", "StockIn", 5, null),
    ], "Custodial", {
      account: custodialUsd,
      holdings: [{ id: "h-1", instrumentId: "i-1", symbol: "ACME.SIM", name: "Acme Simulated", quantity: 65 }],
    });

    expect(await screen.findByText("Shares transferred in")).toBeInTheDocument();
    expect(screen.getByText("Shares transferred out")).toBeInTheDocument();
    expect(screen.getByText("100 ACME.SIM, Harbour Brokers")).toBeInTheDocument();
    expect(screen.getByText("40 ACME.SIM, Harbour Brokers")).toBeInTheDocument();
    expect(screen.getByText("StockIn")).toBeInTheDocument();
  });

  it("shows the quantity not settled yet under a holding (C41)", async () => {
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: custodialUsd,
      holdings: [{ id: "h-1", instrumentId: "i-1", symbol: "ACME.SIM", name: "Acme Simulated", quantity: 100, unsettledQuantity: 10 }],
    });

    expect(await screen.findByText("10 not settled yet")).toBeInTheDocument();
  });
});

describe("Customer Portal valuation history (C47, C59)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-03-13T10:00:00Z"));
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: "/",
      search: "",
      href: "http://localhost:3000/",
      assign: vi.fn(),
    });
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  const valuations = {
    items: [
      { date: "2026-03-11", currency: "NZD", cash: 14356.6, holdingsValue: 20394.12, total: 34750.72, complete: false, unvaluedCount: 1 },
      { date: "2026-03-10", currency: "NZD", cash: 14356.6, holdingsValue: 28573.49, total: 42930.09, complete: true, unvaluedCount: 0 },
    ],
    page: 1,
    pageSize: 100,
    totalCount: 2,
  };

  function valuationUrls(fetchMock: ReturnType<typeof vi.mocked<typeof fetch>>) {
    return urls(fetchMock).filter((url) => url.includes("/valuations"));
  }

  it("says when a Custodial account is not valued yet (C47)", async () => {
    const { fetchMock } = renderAt("/accounts/account-1", me, [], "Custodial", { account: { valuedThrough: null }, valuations });

    expect(
      await screen.findByText("Not valued yet. The first value appears two days after the account was opened."),
    ).toBeInTheDocument();
    expect(valuationUrls(fetchMock)).toEqual([]);
  });

  it("shows no chart and no sentence on an External account with no stored day (C47, C59)", async () => {
    const { fetchMock } = renderAt("/accounts/account-1", me, [], "External", { account: { valuedThrough: null }, valuations });

    expect(await screen.findByRole("heading", { name: "Activity" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: /^Value over the/ })).not.toBeInTheDocument();
    expect(screen.queryByText(/^Shown up to/)).not.toBeInTheDocument();
    expect(valuationUrls(fetchMock)).toEqual([]);
  });

  it("charts an External account up to its valued-through date, titled with that day, in the Customer's words (C59)", async () => {
    const { fetchMock } = renderAt("/accounts/account-1", me, [], "External", {
      account: { valuedThrough: "2026-03-31" },
      valuations,
    });

    const section = (await screen.findByRole("heading", { name: "Value over the 90 days to 2026-03-31" })).closest(
      "section",
    )!;
    expect(
      within(section).getByText(
        "Shown up to 2026-03-31. Later days are added when your adviser's firm closes its records for them.",
      ),
    ).toBeInTheDocument();
    const points = await within(section).findAllByRole("button", { name: /^2026-03-1/ });
    expect(points.map((point) => point.getAttribute("aria-label"))).toEqual([
      "2026-03-10: 42,930.09 NZD",
      "2026-03-11: 34,750.72 NZD. Some holdings could not be valued on this day.",
    ]);
    expect(valuationUrls(fetchMock)).toEqual([
      "http://localhost:3000/api/accounts/account-1/valuations?from=2026-01-01&to=2026-03-31&pageSize=100",
    ]);
    fireEvent.click(within(section).getByText("Show figures"));
    const figures = within(section).getByRole("table", { name: "Value over the 90 days to 2026-03-31" });
    expect(within(figures).getAllByRole("link").map((link) => link.getAttribute("href"))).toEqual([
      "/accounts/account-1/valuation?date=2026-03-10",
      "/accounts/account-1/valuation?date=2026-03-11",
    ]);
    expect(within(section).queryByText(/^Held elsewhere:/)).not.toBeInTheDocument();
  });

  it("says only how far a Closed External account is shown (C59)", async () => {
    renderAt("/accounts/account-1", me, [], "External", {
      account: { valuedThrough: "2026-03-31", status: "Closed" },
      valuations,
    });

    const section = (await screen.findByRole("heading", { name: "Value over the 90 days to 2026-03-31" })).closest(
      "section",
    )!;
    expect(within(section).getByText("Shown up to 2026-03-31.")).toBeInTheDocument();
    expect(within(section).queryByText(/Later days are added/)).not.toBeInTheDocument();
  });
});

describe("Customer Portal performance, the Dashboard (customer-portal-performance C92, C93, C96, C98)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: "/",
      search: "",
      href: "http://localhost:3000/",
      assign: vi.fn(),
    });
  });

  const base = `http://localhost:3000/api/users/customers/${me.id}/performance`;
  const title = "Held on platform over time";

  function open(
    answer: (query: string) => Response | Promise<Response> = () => json(exampleCustomerPerformance(me.id)),
    worth: unknown = netWorth,
  ) {
    return renderAt("/dashboard", me, [], "External", { customerPerformance: answer, netWorth: worth });
  }

  async function card() {
    const heading = await screen.findByRole("heading", { name: title });
    return heading.closest<HTMLElement>("[data-slot=card]")!;
  }

  async function loaded() {
    const found = await card();
    await within(found).findAllByRole("button", { name: /^2026-/ });
    return found;
  }

  function rowsOf(table: HTMLElement) {
    return within(table)
      .getAllByRole("row")
      .map((row) => [...row.children].map((cell) => cell.textContent));
  }

  it("reads the performance of the Customer with no parameter, opened on Since the first day, in a card under the net worth card (C92)", async () => {
    const { fetchMock } = open();

    const found = await loaded();
    expect(urls(fetchMock).filter((url) => url.includes("/performance"))).toEqual([base]);
    expect(urls(fetchMock).filter((url) => url.includes("/funds-under-management"))).toEqual([]);
    const pressed = ["90 days", "This year", "1 year", "Since the first day"].map((name) =>
      within(found).getByRole("button", { name }).getAttribute("aria-pressed"),
    );
    expect(pressed).toEqual(["false", "false", "false", "true"]);
    expect(
      within(found).getByText("In NZD, at each day's exchange rate. The latest two days are added once their prices are final."),
    ).toBeInTheDocument();
    const worth = screen.getByText("Your net worth").closest("[data-slot=card]")!;
    const byType = screen.getByRole("heading", { name: "By account type" });
    expect(worth.compareDocumentPosition(found) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(found.compareDocumentPosition(byType) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("shows the card once the first answer has come, so that no other period is chosen before it, then sends the from of each from its valuedThrough (C92, C96)", async () => {
    let answer: (value: Response) => void = () => {};
    const first = new Promise<Response>((resolve) => {
      answer = resolve;
    });
    const { fetchMock } = open((query) => (query === "" ? first : json(exampleCustomerPerformance(me.id))));

    expect(await screen.findByText("Your net worth")).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: title })).not.toBeInTheDocument();
    answer(json(exampleCustomerPerformance(me.id)));
    const found = await loaded();
    for (const name of ["90 days", "This year", "1 year"]) {
      fireEvent.click(within(found).getByRole("button", { name }));
      await waitFor(() => expect(within(found).getByRole("button", { name })).toHaveAttribute("aria-pressed", "true"));
    }

    await waitFor(() =>
      expect(urls(fetchMock).filter((url) => url.includes("/performance"))).toEqual([
        base,
        `${base}?from=2026-04-07`,
        `${base}?from=2026-01-01`,
        `${base}?from=2025-07-06`,
      ]),
    );
  });

  it("draws the chart from the days with the money in and out of a day, and dates that are text (C92)", async () => {
    open();

    const found = await loaded();
    const days = within(found).getAllByRole("button", { name: /^2026-/ });
    expect(days).toHaveLength(21);
    expect(days[7]).toHaveAttribute("aria-label", "2026-06-22: 63,957.00 NZD. Money in 3,460.00 NZD");
    expect(days[3]).toHaveAttribute("aria-label", "2026-06-18: 60,029.20 NZD");
    expect(days[14]).toHaveAttribute("aria-label", "2026-06-29: 38,470.00 NZD. Money out 5,000.00 NZD. Some holdings could not be valued on this day.");
    const table = within(found).getByRole("table", { name: title });
    expect(rowsOf(table)[0]).toEqual(["Date", "Total", "Money in", "Money out", "Note"]);
    expect(within(table).queryAllByRole("link")).toEqual([]);
  });

  it("shows Your return in the card under the chart, with no line about the currency of an account (C93)", async () => {
    open();

    const found = await loaded();
    const block = within(found).getByRole("heading", { name: "Your return" }).parentElement!;
    expect(block.querySelector("[data-slot=key-figure]")).toHaveTextContent("+2.47%");
    expect(within(block).getByText("2026-06-15 to 2026-07-05, 21 days")).toBeInTheDocument();
    expect(rowsOf(within(block).getByRole("table")).slice(1).map((row) => row.slice(1))).toEqual([
      ["+2.47%", "+2.51%"],
      ["+2.47%", "+2.51%"],
    ]);
    expect(within(block).getByText("Approximate: 2 days could not be fully valued. The time-weighted return across them is worked out in one step.")).toBeInTheDocument();
    expect(within(block).queryByText(/the currency of this account/)).not.toBeInTheDocument();
    expect(within(block).queryByText("Your return counts the accounts held on the platform only.")).not.toBeInTheDocument();
    const chart = within(found).getByRole("img", { name: title });
    expect(chart.compareDocumentPosition(block) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("says that Your return counts the accounts held on the platform only when the net worth has a part held elsewhere (C93)", async () => {
    open(undefined, workedExample.netWorth);

    const found = await loaded();
    expect(within(found).getByText("Your return counts the accounts held on the platform only.")).toBeInTheDocument();
  });

  it.each([
    ["with no account held on the platform", () => json({ customerId: me.id, currency: "NZD", status: "NoCustodialAccount", from: null, to: null, months: [], accounts: [], flows: [], days: [] })],
    ["with none valued yet", () => json({ customerId: me.id, currency: "NZD", status: "NotValued", from: null, to: null, months: [], accounts: [], flows: [], days: [] })],
    ["when the read fails", () => new Response("", { status: 500 })],
  ])("shows no card %s (C96)", async (_case, answer) => {
    const { fetchMock } = open(answer);

    expect(await screen.findByText("Your net worth")).toBeInTheDocument();
    await waitFor(() => expect(urls(fetchMock).filter((url) => url.includes("/performance"))).toHaveLength(1));
    await waitFor(() => expect(screen.queryByText(/^In NZD, at each day/)).not.toBeInTheDocument());
    expect(screen.queryByRole("heading", { name: title })).not.toBeInTheDocument();
  });

  it("shows Loading… in place of the chart and of Your return while a newly chosen period is read (C98)", async () => {
    open((query) => (query.includes("2026-01-01") ? new Promise<Response>(() => {}) : json(exampleCustomerPerformance(me.id))));

    const found = await loaded();
    fireEvent.click(within(found).getByRole("button", { name: "This year" }));

    expect(await within(found).findByText("Loading…")).toBeInTheDocument();
    expect(within(found).queryByRole("img", { name: title })).not.toBeInTheDocument();
    expect(within(found).queryByRole("heading", { name: "Your return" })).not.toBeInTheDocument();
  });
});

describe("Customer Portal performance, the account page (customer-portal-performance C89–C91, C94, C95, C97, C98)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: "/",
      search: "",
      href: "http://localhost:3000/",
      assign: vi.fn(),
    });
  });

  const base = "http://localhost:3000/api/accounts/account-1/performance";
  const reason = "Some holdings could not be valued on this day.";

  function performanceUrls(fetchMock: ReturnType<typeof vi.mocked<typeof fetch>>) {
    return urls(fetchMock).filter((url) => url.includes("/performance"));
  }

  function open(answer: (query: string) => Response | Promise<Response> = () => json(exampleAccountPerformance()), valuedThrough = "2026-05-05") {
    return renderAt("/accounts/account-1", me, [], "Custodial", { account: { valuedThrough }, accountPerformance: answer });
  }

  async function section() {
    return (await screen.findByRole("heading", { name: "Value and return" })).closest("section")!;
  }

  async function loaded() {
    const found = await section();
    await within(found).findAllByRole("button", { name: /^2026-/ });
    return found;
  }

  async function yourReturn() {
    const found = await loaded();
    return within(found).getByRole("heading", { name: "Your return" }).closest<HTMLElement>("[data-slot=card]")!;
  }

  function rowsOf(table: HTMLElement) {
    return within(table)
      .getAllByRole("row")
      .map((row) => [...row.children].map((cell) => cell.textContent));
  }

  it("shows the section with four periods, 90 days pressed, read from valuedThrough less 89 days, and no valuations read (C89)", async () => {
    const { fetchMock } = open(undefined, "2026-12-03");

    const found = await loaded();
    const pressed = ["90 days", "This year", "1 year", "Since the first day"].map((name) =>
      within(found).getByRole("button", { name }).getAttribute("aria-pressed"),
    );
    expect(pressed).toEqual(["true", "false", "false", "false"]);
    expect(performanceUrls(fetchMock)).toEqual([`${base}?from=2026-09-05`]);
    expect(urls(fetchMock).filter((url) => url.includes("/valuations"))).toEqual([]);
    expect(screen.queryByRole("heading", { name: /^Value over/ })).not.toBeInTheDocument();
  });

  it("sends the from of each period and never a to (C89)", async () => {
    const { fetchMock } = open(undefined, "2026-12-03");

    const found = await loaded();
    for (const name of ["This year", "1 year", "Since the first day"]) {
      fireEvent.click(within(found).getByRole("button", { name }));
      await waitFor(() => expect(within(found).getByRole("button", { name })).toHaveAttribute("aria-pressed", "true"));
    }

    await waitFor(() =>
      expect(performanceUrls(fetchMock)).toEqual([`${base}?from=2026-09-05`, `${base}?from=2026-01-01`, `${base}?from=2025-12-04`, base]),
    );
    expect(performanceUrls(fetchMock).some((url) => url.includes("to="))).toBe(false);
  });

  it("says when an account held on the platform is not valued yet, with no button and no read (C89)", async () => {
    const { fetchMock } = renderAt("/accounts/account-1", me, [], "Custodial", { account: { valuedThrough: null } });

    const found = await section();
    expect(within(found).getByText("Not valued yet. The first value appears two days after the account was opened.")).toBeInTheDocument();
    expect(within(found).queryByRole("button")).not.toBeInTheDocument();
    expect(performanceUrls(fetchMock)).toEqual([]);
  });

  it("draws the chart in its form from the days, with the money in and out of a day in its text and its figures (C90)", async () => {
    open();

    const found = await loaded();
    const days = within(found).getAllByRole("button", { name: /^2026-/ });
    expect(days).toHaveLength(33);
    expect(days[7]).toHaveAttribute("aria-label", "2026-04-10: 126,550.00 NZD. Money in 25,500.00 NZD");
    expect(days[17]).toHaveAttribute("aria-label", `2026-04-20: 92,250.00 NZD. Money out 10,000.00 NZD. ${reason}`);
    expect(days[29]).toHaveAttribute("aria-label", "2026-05-02: 119,866.80 NZD");
    expect(days[17]).toHaveAttribute("fill", "none");
    const table = within(found).getByRole("table", { name: "Value and return" });
    expect(rowsOf(table)[0]).toEqual(["Date", "Total", "Money in", "Money out", "Note"]);
    expect(rowsOf(table)[8]).toEqual(["2026-04-10", "126,550.00", "25,500.00", "", ""]);
    expect(within(table).getByRole("link", { name: "2026-04-10" })).toHaveAttribute("href", "/accounts/account-1/valuation?date=2026-04-10");
  });

  it("shows Your return under the chart: the key figure, the two returns with their sentences, the amounts and the notes (C91)", async () => {
    open();

    const card = await yourReturn();
    expect(within(card).getByText("Return after advisory fees")).toBeInTheDocument();
    expect(card.querySelector("[data-slot=key-figure]")).toHaveTextContent("+4.39%");
    expect(within(card).getByText("2026-04-03 to 2026-05-05, 33 days")).toBeInTheDocument();
    expect(rowsOf(within(card).getByRole("table"))).toEqual([
      ["", "After advisory fees", "Before advisory fees"],
      ["Time-weighted returnThe return of the investments, whatever was paid in or taken out.", "+4.39%", "+4.45%"],
      ["Money-weighted returnThe return your own money earned. It counts when each amount was paid in or taken out.", "+4.32%", "+4.38%"],
    ]);
    expect(
      within(card).getByText("Approximate: 3 days could not be fully valued. The time-weighted return across them is worked out in one step."),
    ).toBeInTheDocument();
    const amounts = [...card.querySelectorAll("[data-slot=amount]")].map((row) => [
      row.querySelector("dt")!.textContent,
      row.querySelector("dd")!.textContent,
    ]);
    expect(amounts).toEqual([
      ["Value at the start (2026-04-02)", "0.00 NZD"],
      ["Money in", "130,500.00 NZD"],
      ["Money out", "15,132.00 NZD"],
      ["Gain", "5,001.80 NZD"],
      ["Value at the end (2026-05-05)", "120,369.80 NZD"],
      ["Advisory fees", "66.20 NZD"],
    ]);
    expect(card.querySelectorAll("[data-slot=amounts]")).toHaveLength(2);
    for (const note of [
      "Both returns are after the costs of buying and selling, and before your own tax. Income counts when it is paid and an advisory fee when it is collected.",
      "Past returns are no guarantee of future returns.",
      "In NZD, the currency of this account.",
    ]) {
      expect(within(card).getByText(note)).toBeInTheDocument();
    }
    const chart = within(await section()).getByRole("img", { name: "Value and return" });
    expect(chart.compareDocumentPosition(card) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("lets the headers of the table of the returns wrap, so that both columns fit a narrow window (C91)", async () => {
    // In a browser at 390 px the column Before advisory fees was cut off.
    open();

    const card = await yourReturn();
    for (const header of [...within(within(card).getByRole("table")).getAllByRole("row")[0].children]) {
      expect(header).toHaveClass("whitespace-normal");
    }
  });

  it("names no day of the value at the start when the period starts on the first day, and writes 1 day (C91)", async () => {
    const body = exampleAccountPerformance();
    body.from = "2026-04-01";
    body.timeWeighted!.bridgedDays = 1;
    open(() => json(body));

    const card = await yourReturn();
    expect(card.querySelector("[data-slot=amount] dt")).toHaveTextContent(/^Value at the start$/);
    expect(within(card).getByText(/^Approximate: 1 day could not be fully valued\./)).toBeInTheDocument();
  });

  it("adds the row a year under each return of a period above 365 days, and none at 365 or fewer (C94)", async () => {
    const body = exampleAccountPerformance();
    body.dayCount = 366;
    body.timeWeighted!.net.annualisedPercent = 4.3821;
    body.timeWeighted!.gross.annualisedPercent = 4.4397;
    body.moneyWeighted!.net.annualisedPercent = 4.3083;
    body.moneyWeighted!.gross.annualisedPercent = 4.3656;
    open(() => json(body));

    const card = await yourReturn();
    // The name of each row, without the sentence under it.
    expect(rowsOf(within(card).getByRole("table")).map((row) => row[0]?.replace(/The return.*$/, ""))).toEqual([
      "",
      "Time-weighted return",
      "a year",
      "Money-weighted return",
      "a year",
    ]);
    expect(rowsOf(within(card).getByRole("table"))[2]).toEqual(["a year", "+4.38%", "+4.44%"]);
  });

  it("shows a period with no return: Not available, the sentence of its status once and what to do, and the chart (C95)", async () => {
    open(() => json(openingIncompletePerformance()));

    const found = await loaded();
    const card = within(found).getByRole("heading", { name: "Your return" }).closest<HTMLElement>("[data-slot=card]")!;
    expect(card.querySelector("[data-slot=key-figure]")).toHaveTextContent("Not available");
    expect(rowsOf(within(card).getByRole("table")).slice(1).map((row) => row.slice(1))).toEqual([
      ["Not available", "Not available"],
      ["Not available", "Not available"],
    ]);
    expect(
      within(card).getAllByText("No return can be shown for this period: the value of 2026-04-20, the day before it starts, is not complete."),
    ).toHaveLength(1);
    expect(within(card).getAllByText("Another period may have one. If it does not, contact your adviser.")).toHaveLength(1);
    expect(card.querySelector("[data-slot=amount]")).toHaveTextContent("Value at the start (2026-04-20)Not available");
    expect(within(found).getAllByRole("button", { name: /^2026-/ })).toHaveLength(15);
  });

  it.each([
    ["ClosingIncomplete", "No return can be shown for this period: the value of 2026-05-05, its last day, is not complete.", true],
    ["FlowNotValued", "No return can be shown for this period: a payment in or out could not be valued.", true],
    ["NoCapital", "No return can be shown for this period: nothing was invested in it.", false],
  ] as const)("gives the sentence of %s (C95)", async (status, sentence, another) => {
    const body = exampleAccountPerformance();
    const none = { returnPercent: null, annualisedPercent: null };
    body.timeWeighted = { ...body.timeWeighted!, status, net: none, gross: none };
    body.moneyWeighted = { net: { status, ...none }, gross: { status, ...none } };
    open(() => json(body));

    const card = await yourReturn();
    expect(within(card).getAllByText(sentence)).toHaveLength(1);
    expect(within(card).queryAllByText(/^Another period may have one/)).toHaveLength(another ? 1 : 0);
  });

  it("gives the sentence of a money-weighted return with no solution, and keeps the time-weighted figures (C95)", async () => {
    const body = exampleAccountPerformance();
    const none = { status: "NoSolution" as const, returnPercent: null, annualisedPercent: null };
    body.moneyWeighted = { net: none, gross: none };
    open(() => json(body));

    const card = await yourReturn();
    expect(within(card).getAllByText("No money-weighted return can be shown for this period.")).toHaveLength(1);
    expect(within(card).queryByText(/^Another period may have one/)).not.toBeInTheDocument();
    expect(card.querySelector("[data-slot=key-figure]")).toHaveTextContent("+4.39%");
  });

  it("shows Loading… in place of the chart and of Your return while a newly chosen period is read (C98)", async () => {
    open((query) => (query.includes("2026-01-01") ? new Promise<Response>(() => {}) : json(exampleAccountPerformance())));

    const found = await loaded();
    fireEvent.click(within(found).getByRole("button", { name: "This year" }));

    expect(await within(found).findByText("Loading…")).toBeInTheDocument();
    expect(within(found).queryByRole("img", { name: "Value and return" })).not.toBeInTheDocument();
    expect(within(found).queryByRole("heading", { name: "Your return" })).not.toBeInTheDocument();
  });

  it("says after the sentence of an account held elsewhere that it has no return, and sends no performance read (C97)", async () => {
    const { fetchMock } = renderAt("/accounts/account-1", me, [], "External", {
      account: { valuedThrough: "2026-03-31" },
      valuations: { items: [], page: 1, pageSize: 100, totalCount: 0 },
    });

    const found = (await screen.findByRole("heading", { name: "Value over the 90 days to 2026-03-31" })).closest("section")!;
    const sentences = [...found.querySelectorAll("p")].map((line) => line.textContent);
    expect(sentences.slice(0, 2)).toEqual([
      "Shown up to 2026-03-31. Later days are added when your adviser's firm closes its records for them.",
      "No return is shown for an account held elsewhere.",
    ]);
    expect(performanceUrls(fetchMock)).toEqual([]);
  });

  it("has no sentence about a return on an account held elsewhere with no stored day (C97)", async () => {
    renderAt("/accounts/account-1", me, [], "External", { account: { valuedThrough: null } });

    expect(await screen.findByRole("heading", { name: "Activity" })).toBeInTheDocument();
    expect(screen.queryByText("No return is shown for an account held elsewhere.")).not.toBeInTheDocument();
  });
});

describe("Customer Portal income on External accounts (external-income C48, C49)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: "/accounts/account-1",
      search: "",
      href: "http://localhost:3000/accounts/account-1",
      assign: vi.fn(),
    });
  });

  const externalNzd = { type: "Bank", currency: "NZD" };
  const leg = (role: string, amount: number, tax: unknown = null) =>
    ({ accountId: "account-1", customerId: me.id, role, amount, currency: "NZD", fee: null, tax });
  const base = {
    tenantId: "22222222-2222-2222-2222-222222222222",
    bookedAt: "2026-11-20T00:00:00Z",
    memo: null,
    reference: null,
    originalTransactionId: null,
    reversedByTransactionId: null,
    rowVersion: "AAAA",
    source: { kind: "Manual", id: null },
    corporateAction: null,
    security: [],
    bankReceipt: null,
    payment: null,
    interest: null,
  };
  const enteredDividend = {
    ...base,
    id: "77777777-7777-7777-7777-777777777777",
    type: "Dividend",
    dividend: {
      corporateActionId: null, instrument: { id: "i-1", symbol: "AIA", name: "Auckland Airport" }, quantity: 1000,
      amountPerShare: null, currency: "NZD", taxSource: "NewZealand", imputationCredit: 200,
      reinvestedQuantity: null, reinvestmentPrice: null, exDate: null, recordDate: null, paymentDate: null,
    },
    cash: [
      leg("Principal", 2000),
      leg("Tax", -526, { kind: "Rwt", ratePercent: 33, basisAmount: 2200, amount: 526, currency: "NZD" }),
    ],
  };
  const enteredInterest = {
    ...base,
    id: "78888888-8888-8888-8888-888888888888",
    type: "Interest",
    dividend: null,
    cash: [
      leg("Principal", 50),
      leg("Tax", -5, { kind: "ForeignWithholding", ratePercent: 10, basisAmount: 50, amount: 5, currency: "NZD" }),
      leg("Tax", -1.5, { kind: "Rwt", ratePercent: 3, basisAmount: 50, amount: 1.5, currency: "NZD" }),
    ],
  };

  it("shows a hand-entered dividend with its shares alone when there is no amount per share (C48)", async () => {
    renderAt("/accounts/account-1", me, [enteredDividend], "External", { account: externalNzd });

    const row = await screen.findByRole("row", { name: /Dividend AIA/ });
    expect(row).toHaveTextContent("1000 shares");
    expect(row).not.toHaveTextContent("shares ×");
    expect(row).toHaveTextContent("Gross 2,000.00 NZD");
    expect(row).toHaveTextContent("RWT 33 % 526.00 NZD");
    expect(row).toHaveTextContent("Imputation credit 200.00 NZD");
    expect(row).toHaveTextContent("1,474.00 NZD");
  });

  it("shows a hand Interest with tax: the gross, each tax with its label and rate, and the net, with no period (C49)", async () => {
    renderAt("/accounts/account-1", me, [enteredInterest], "External", { account: externalNzd });

    const row = await screen.findByRole("row", { name: /Interest/ });
    expect(row).toHaveTextContent("Gross 50.00 NZD");
    expect(row).toHaveTextContent("Tax withheld (Foreign tax 10 %) 5.00 NZD");
    expect(row).toHaveTextContent("Tax withheld (RWT 3 %) 1.50 NZD");
    expect(row).toHaveTextContent("43.50 NZD");
    expect(row).not.toHaveTextContent(" to ");
  });

  it("keeps today's row for a hand Interest without tax (C49)", async () => {
    renderAt("/accounts/account-1", me, [{ ...enteredInterest, cash: [leg("Principal", 12.34)] }], "External", {
      account: externalNzd,
    });

    const row = await screen.findByRole("row", { name: /Interest/ });
    expect(row).toHaveTextContent("12.34 NZD");
    expect(row).not.toHaveTextContent("Gross");
  });
});

describe("Customer Portal value on a day (C53)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-03-13T10:00:00Z"));
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: "/",
      search: "",
      href: "http://localhost:3000/",
      assign: vi.fn(),
    });
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it.each([
    ["an Open External account", "External", {}],
    ["an Open Custodial account", "Custodial", {}],
    ["a Closed External account", "External", { status: "Closed" }],
    ["a Closed Custodial account", "Custodial", { status: "Closed" }],
  ])("links the Holdings heading to the value of a day on %s", async (_case, custodyMode, account) => {
    renderAt("/accounts/account-1", me, [], custodyMode, { account: { valuedThrough: null, ...account } });

    const section = (await screen.findByRole("heading", { name: "Holdings" })).closest("section")!;
    expect(within(section).getByRole("link", { name: "Value on a day" })).toHaveAttribute(
      "href",
      "/accounts/account-1/valuation",
    );
  });

  it("links each date of the figures table of the chart of an account held elsewhere to that day", async () => {
    renderAt("/accounts/account-1", me, [], "External", {
      account: { valuedThrough: "2026-03-11" },
      valuations: {
        items: [
          { date: "2026-03-11", currency: "NZD", cash: 10, holdingsValue: 20, total: 30, complete: true, unvaluedCount: 0 },
          { date: "2026-03-10", currency: "NZD", cash: 10, holdingsValue: 10, total: 20, complete: true, unvaluedCount: 0 },
        ],
        page: 1,
        pageSize: 100,
        totalCount: 2,
      },
    });

    const section = (await screen.findByRole("heading", { name: "Value over the 90 days to 2026-03-11" })).closest("section")!;
    await within(section).findAllByRole("button", { name: /^2026-03-1/ });
    fireEvent.click(within(section).getByText("Show figures"));
    const figures = within(section).getByRole("table", { name: "Value over the 90 days to 2026-03-11" });

    expect(
      within(figures)
        .getAllByRole("link")
        .map((link) => [link.textContent, link.getAttribute("href")]),
    ).toEqual([
      ["2026-03-10", "/accounts/account-1/valuation?date=2026-03-10"],
      ["2026-03-11", "/accounts/account-1/valuation?date=2026-03-11"],
    ]);
  });

  it("opens the value of a day of an own account", async () => {
    renderAt("/accounts/account-1/valuation", me, [], "External");

    expect(await screen.findByRole("heading", { name: "Value on a day" })).toBeInTheDocument();
    expect(await screen.findByRole("link", { name: "Everyday" })).toHaveAttribute("href", "/accounts/account-1");
  });

  it("shows Not found for another Customer's account", async () => {
    renderAt("/accounts/missing/valuation");

    expect(await screen.findByText("Not found")).toBeInTheDocument();
  });
});

describe("Customer Portal outside date booking (C57, C58)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: "/accounts/account-1",
      search: "",
      href: "http://localhost:3000/accounts/account-1",
      assign: vi.fn(),
    });
  });

  const lastInstant = "2026-12-07T23:59:59.9999999Z";

  function activity(id: string, type: string, bookedAt: string, extra: Record<string, unknown> = {}) {
    return {
      id,
      tenantId: "22222222-2222-2222-2222-222222222222",
      type,
      bookedAt,
      memo: null,
      reference: null,
      originalTransactionId: null,
      reversedByTransactionId: null,
      rowVersion: "AAAA",
      source: null,
      cash: [{ accountId: "account-1", customerId: me.id, role: "Principal", amount: 100, currency: "NZD" }],
      security: [],
      bankReceipt: null,
      payment: null,
      execution: null,
      inKindTransfer: null,
      ...extra,
    };
  }

  const bankReceipt = { valueDate: "2026-12-07", reference: "DEP", payerName: "J Smith", payerAccount: "****8900" };
  const execution = {
    orderId: "o-1",
    price: 10,
    tradeDate: "2026-12-07",
    settlementDate: "2026-12-09",
    brokerReference: "CN-1",
    settledAt: null,
  };

  const rows = [
    activity("a1", "TransferIn", "2026-12-07T21:00:00Z", { bankReceipt }),
    activity("a2", "TransferIn", lastInstant, { bankReceipt }),
    activity("a3", "TransferOut", lastInstant, {
      payment: { valueDate: "2026-12-07", reference: "PAY", payeeName: "J Smith", payeeAccount: "****8900" },
    }),
    activity("a4", "Sell", lastInstant, { execution }),
    activity("a5", "StockIn", lastInstant, {
      cash: [],
      inKindTransfer: { transferId: "t-1", direction: "In", counterpartyName: "Old Broker", settlementDate: "2026-12-07" },
    }),
    activity("a6", "Reversal", lastInstant, { bankReceipt, originalTransactionId: "a2" }),
    activity("a7", "TransferIn", "2026-12-09T02:00:00Z", { bankReceipt }),
  ];

  async function bookedAtCells(count: number) {
    const table = (await screen.findByRole("columnheader", { name: "Booked at" })).closest("table") as HTMLElement;
    await waitFor(() => expect(within(table).getAllByRole("row")).toHaveLength(count + 1));
    return within(table).getAllByRole("row").slice(1).map((row) => within(row).getAllByRole("cell")[1]);
  }

  it("shows the outside date alone on a row booked on it, and bookedAt in local time on every other row, in the order of the server (C57)", async () => {
    renderAt("/accounts/account-1", me, rows, "Custodial", { account: { type: "Brokerage" } });

    const cells = await bookedAtCells(rows.length);
    expect(cells.map((cell) => cell.textContent)).toEqual([
      "2026-12-08 10:00",
      "2026-12-07",
      "2026-12-07",
      "2026-12-07",
      "2026-12-07",
      "2026-12-08 12:59",
      "2026-12-09 15:00",
    ]);
  });

  it("keeps the lines under the label of a row booked on its outside date (C57)", async () => {
    renderAt("/accounts/account-1", me, [rows[1], rows[3]], "Custodial", { account: { type: "Brokerage" } });

    await bookedAtCells(2);
    const table = screen.getByRole("columnheader", { name: "Booked at" }).closest("table") as HTMLElement;
    const [deposit, fill] = within(table).getAllByRole("row").slice(1);
    expect(within(deposit).getByText("Value date 2026-12-07")).toBeInTheDocument();
    expect(within(fill).getByText("Trade date 2026-12-07")).toBeInTheDocument();
    expect(table).not.toHaveTextContent("UTC");
  });

  it("says up to which day the interest earned so far is counted, under Paid after the end of the month (C58)", async () => {
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: { type: "Brokerage", accruedInterest: 2.4, interestAccruedThrough: "2026-12-07" },
      cash: { cashBalance: 5000, reservedCash: 0, availableCash: 5000 },
    });

    const paid = await screen.findByText("Paid after the end of the month.");
    const counted = screen.getByText("Counted up to 7 Dec. Each day is added two days later.");
    expect(paid.compareDocumentPosition(counted) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("shows no such line without accrued interest (C58)", async () => {
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: { type: "Brokerage", accruedInterest: 0, interestAccruedThrough: null },
      cash: { cashBalance: 5000, reservedCash: 0, availableCash: 5000 },
    });

    expect(await screen.findByText("Available to withdraw")).toBeInTheDocument();
    expect(screen.queryByText(/Counted up to/)).not.toBeInTheDocument();
  });
});

describe("Customer Portal closed tax year in the tax year form (C60)", () => {
  const closedLine =
    "Closed: your adviser's firm has closed its records for this tax year. While they stay closed, no transaction of this tax year can be added, changed or removed.";
  const openLine =
    "Not closed yet: your adviser's firm can still add or correct transactions of this tax year, so a report made later can differ.";

  beforeEach(() => {
    sessionStorage.clear();
    // 10 April 2026: tax year 2026 is the latest the form offers.
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-04-10T03:00:00Z"));
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: "/reports",
      search: "",
      href: "http://localhost:3000/reports",
      assign: vi.fn(),
    });
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  /** The tax year read of the Customer: only closedThrough is read (closed-tax-year R4). */
  const taxYearRead = (closedThrough: string | null) => () =>
    json({ customerId: me.id, taxYear: 2026, closed: closedThrough !== null && closedThrough >= "2026-03-31", closedThrough });

  function taxYearReads(fetchMock: ReturnType<typeof vi.mocked<typeof fetch>>) {
    return urls(fetchMock).filter((url) => url.includes("/tax-years/"));
  }

  async function taxYearOptions() {
    await openSelect("Tax year");
    const options = screen.getAllByRole("option").map((option) => option.textContent);
    fireEvent.keyDown(document.activeElement ?? document.body, { key: "Escape" });
    return options;
  }

  it("reads the tax year read of the latest tax year once, with the Customer's own id, after a tax year report is selected", async () => {
    const { fetchMock } = renderAt("/reports", me, [], "External", { taxYear: taxYearRead("2026-03-31") });
    await screen.findByLabelText("Report");
    expect(taxYearReads(fetchMock)).toEqual([]);

    await chooseOption("Report", "FIF Report");

    expect(await screen.findByText(closedLine)).toBeInTheDocument();
    expect(taxYearReads(fetchMock)).toEqual([`http://localhost:3000/api/users/customers/${me.id}/tax-years/2026`]);
  });

  it("marks every tax year closed by the close date 31 March 2026, and shows no date and no link", async () => {
    renderAt("/reports", me, [], "External", { taxYear: taxYearRead("2026-03-31") });
    await chooseOption("Report", "FIF Report");
    await screen.findByText(closedLine);

    const options = await taxYearOptions();
    expect(options[0]).toBe("2026 (1 April 2025 to 31 March 2026), closed");
    expect(options.every((option) => option!.endsWith(", closed"))).toBe(true);
    expect(screen.queryByText(/2026-03-31/)).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Period close" })).not.toBeInTheDocument();
  });

  it("says a tax year is not closed yet, and the line follows the selection", async () => {
    renderAt("/reports", me, [], "External", { taxYear: taxYearRead("2026-02-28") });
    await chooseOption("Report", "Tax Year Income Summary");

    expect(await screen.findByText(openLine)).toBeInTheDocument();
    const options = await taxYearOptions();
    expect(options[0]).toBe("2026 (1 April 2025 to 31 March 2026)");
    expect(options[1]).toBe("2025 (1 April 2024 to 31 March 2025), closed");

    await chooseOption("Tax year", "2025 (1 April 2024 to 31 March 2025), closed");
    expect(await screen.findByText(closedLine)).toBeInTheDocument();
    expect(screen.queryByText(openLine)).not.toBeInTheDocument();
  });

  it("asks no second time when the tax year or the report changes", async () => {
    const { fetchMock } = renderAt("/reports", me, [], "External", { taxYear: taxYearRead(null) });
    await chooseOption("Report", "FIF Report");
    await screen.findByText(openLine);

    await chooseOption("Tax year", "2024 (1 April 2023 to 31 March 2024)");
    await chooseOption("Report", "Customer Transactions");
    expect(screen.queryByText(openLine)).not.toBeInTheDocument();
    await chooseOption("Report", "Tax Year Income Summary");
    expect(await screen.findByText(openLine)).toBeInTheDocument();

    expect(taxYearReads(fetchMock)).toHaveLength(1);
  });

  it.each([
    ["failed", () => new Response("", { status: 500 })],
    ["pending", () => new Promise<Response>(() => {})],
  ])("shows no mark and no line when the read is %s, and Generate sends the body of C50", async (_case, answer) => {
    const { fetchMock } = renderAt("/reports", me, [], "External", { taxYear: answer });
    await chooseOption("Report", "FIF Report");
    await waitFor(() => expect(taxYearReads(fetchMock)).toHaveLength(1));
    await new Promise((resolve) => setTimeout(resolve, 50));

    expect(screen.queryByText(closedLine)).not.toBeInTheDocument();
    expect(screen.queryByText(openLine)).not.toBeInTheDocument();
    const options = await taxYearOptions();
    expect(options.some((option) => option!.endsWith(", closed"))).toBe(false);
    fireEvent.submit(screen.getByRole("button", { name: "Generate" }).closest("form")!);
    await waitFor(() =>
      expect(fetchMock.mock.calls.some(([input, init]) => callOf(input, init).url.endsWith("/reports/request"))).toBe(true),
    );
    const call = fetchMock.mock.calls.find(([input, init]) => callOf(input, init).url.endsWith("/reports/request"))!;
    const raw = call[0] instanceof Request ? await call[0].clone().text() : String(call[1]?.body);
    expect(JSON.parse(raw)).toEqual({ reportId: fifReportId, parameters: { customerId: me.id, taxYear: 2026 } });
  });
});

describe("Customer Portal advisory fees (customer-portal-advisory-fees C61–C67)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: "/accounts/account-1",
      search: "",
      href: "http://localhost:3000/accounts/account-1",
      assign: vi.fn(),
    });
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  const custodialNzd = { type: "Brokerage", currency: "NZD", depositReference: "K7M3Q9PXB" };
  const owedLine = "The advisory fee you owe is taken off first. It is paid from the next money that comes into this account.";

  it("shows the advisory fee owed after Reserved, with both sentences while nothing can be withdrawn, as A on 3 May (C61)", async () => {
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: { ...custodialNzd, unpaidAdvisoryFee: 195.89 },
      cash: { currency: "NZD", cashBalance: 0, reservedCash: 0, availableCash: -195.89, withdrawableCash: 0, unpaidAdvisoryFee: 195.89 },
    });

    expect(await screen.findByText("Advisory fee owed")).toBeInTheDocument();
    expect(screen.getByText("195.89 NZD")).toBeInTheDocument();
    const labels = [...document.querySelectorAll("dt")].map((item) => item.textContent);
    expect(labels.indexOf("Advisory fee owed")).toBeLessThan(labels.indexOf("Available to withdraw"));
    expect(screen.getByText(owedLine)).toBeInTheDocument();
    expect(screen.getByText("Until then nothing can be withdrawn.")).toBeInTheDocument();
  });

  it("keeps the first sentence alone once something can be withdrawn, after the deposit of A (C61)", async () => {
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: { ...custodialNzd, unpaidAdvisoryFee: 195.89 },
      cash: { currency: "NZD", cashBalance: 1000, reservedCash: 0, availableCash: 804.11, withdrawableCash: 804.11, unpaidAdvisoryFee: 195.89 },
    });

    expect(await screen.findByText(owedLine)).toBeInTheDocument();
    expect(screen.getByText("804.11 NZD")).toBeInTheDocument();
    expect(screen.queryByText("Until then nothing can be withdrawn.")).not.toBeInTheDocument();
  });

  it("shows neither the row nor the line when nothing is owed (C61)", async () => {
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: custodialNzd,
      cash: { currency: "NZD", cashBalance: 1000, reservedCash: 0, availableCash: 1000, withdrawableCash: 1000, unpaidAdvisoryFee: 0 },
    });

    expect(await screen.findByText("Available to withdraw")).toBeInTheDocument();
    expect(screen.queryByText("Advisory fee owed")).not.toBeInTheDocument();
    expect(screen.queryByText(owedLine)).not.toBeInTheDocument();
  });

  const schedule = {
    currency: "NZD",
    current: {
      id: "sch-current",
      effectiveFrom: "2027-01-18",
      bands: [
        { from: 0, ratePercent: 1 },
        { from: 500000, ratePercent: 0.75 },
        { from: 1000000, ratePercent: 0.5 },
      ],
    },
    upcoming: [{ id: "sch-later", effectiveFrom: "2028-02-08", bands: [{ from: 0, ratePercent: 0.9 }] }],
  };
  const opening =
    "Your adviser's firm charges this fee for its advice. It is worked out each day on the value of this account, cash included, and taken from the account's cash after the end of each month.";

  function urlsOf(fetchMock: ReturnType<typeof renderAt>["fetchMock"], part: string) {
    return fetchMock.mock.calls
      .map(([input]) => (typeof input === "string" ? input : input instanceof Request ? input.url : String(input)))
      .filter((url) => url.includes(part));
  }

  async function feeSection() {
    const heading = await screen.findByRole("heading", { name: "Advisory fee" });
    return within(heading.closest("section") as HTMLElement);
  }

  it("shows the opening sentence, the rates now as a table and a later schedule in one sentence, with no link (C62)", async () => {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2027-05-20T01:00:00Z"));
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: { ...custodialNzd, advisoryFeeAccruedThrough: "2027-05-18" },
      advisorySchedule: schedule,
    });

    const fee = await feeSection();
    expect(await fee.findByText(opening)).toBeInTheDocument();
    expect(fee.getByText("Rates now")).toBeInTheDocument();
    const table = fee.getByRole("table", { name: "Rates now" });
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
      "Part of the account's value",
      "Rate a year",
    ]);
    // C85: the rate is numeric; the band, which mixes figures with words, is not.
    expect(within(table).getAllByRole("columnheader")[0]).not.toHaveClass("text-right");
    expect(within(table).getAllByRole("columnheader")[1]).toHaveClass("text-right");
    expect(within(table).getAllByRole("row").slice(1).map((row) => row.textContent)).toEqual([
      "Up to 500,000.00 NZD1%",
      "From 500,000.00 to 1,000,000.00 NZD0.75%",
      "Above 1,000,000.00 NZD0.5%",
    ]);
    expect(fee.getByText("Each rate is charged only on its part of the value.")).toBeInTheDocument();
    expect(fee.getByText("From 8 Feb 2028 the rates are:")).toBeInTheDocument();
    expect(fee.getByText("0.9% a year of the account's value.")).toBeInTheDocument();
    expect(fee.queryByRole("link")).not.toBeInTheDocument();
  });

  it("says no fee is charged now above the later rates when no schedule applies today (C62)", async () => {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2027-05-20T01:00:00Z"));
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: custodialNzd,
      advisorySchedule: { ...schedule, current: null, upcoming: [{ id: "sch-later", effectiveFrom: "2027-06-01", bands: schedule.current.bands }] },
    });

    const fee = await feeSection();
    expect(await fee.findByText("No advisory fee is charged on this account now.")).toBeInTheDocument();
    expect(fee.getByText("From 1 Jun the rates are:")).toBeInTheDocument();
    expect(fee.getByRole("table", { name: "From 1 Jun" })).toBeInTheDocument();
  });

  it("shows the fee so far rounded to the minor unit, with the day it is counted up to (C63)", async () => {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2027-05-20T01:00:00Z"));
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: { ...custodialNzd, accruedAdvisoryFee: 98.5536, advisoryFeeAccruedThrough: "2027-05-18" },
      advisorySchedule: schedule,
    });

    const fee = await feeSection();
    expect(await fee.findByText("Fee so far, not charged yet: about 98.55 NZD")).toBeInTheDocument();
    expect(fee.getByText("Counted up to 18 May. Each day is added two days later.")).toBeInTheDocument();
  });

  it("rounds the fee so far half away from zero (C63)", async () => {
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: { ...custodialNzd, accruedAdvisoryFee: 43.835, advisoryFeeAccruedThrough: "2027-05-18" },
      advisorySchedule: schedule,
    });

    expect(await screen.findByText("Fee so far, not charged yet: about 43.84 NZD")).toBeInTheDocument();
  });

  it("shows no section and sends none of the three reads for an account held elsewhere (C67)", async () => {
    const { fetchMock } = renderAt("/accounts/account-1", me, [], "External", {
      account: { advisoryFeeAccruedThrough: "2027-05-18", closure: { id: "cl", status: "Completed", payoutAmount: 0, withdrawalId: null, requestedAt: "2027-05-01T00:00:00Z", completedAt: "2027-05-01T00:00:00Z" } },
      advisorySchedule: schedule,
    });

    expect(await screen.findByRole("heading", { name: "Activity" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Advisory fee" })).not.toBeInTheDocument();
    expect(urlsOf(fetchMock, "/advisory-fee")).toHaveLength(0);
    expect(urlsOf(fetchMock, "/closures/")).toHaveLength(0);
  });

  it("shows no section on an Open account with nothing to say (C67)", async () => {
    const { fetchMock } = renderAt("/accounts/account-1", me, [], "Custodial", {
      account: custodialNzd,
      advisorySchedule: { currency: "NZD", current: null, upcoming: [] },
    });

    await waitFor(() => expect(urlsOf(fetchMock, "/advisory-fee-schedule")).toHaveLength(1));
    expect(await screen.findByRole("heading", { name: "Activity" })).toBeInTheDocument();
    await new Promise((resolve) => setTimeout(resolve, 50));
    expect(screen.queryByRole("heading", { name: "Advisory fee" })).not.toBeInTheDocument();
    expect(urlsOf(fetchMock, "/advisory-fee-charges")).toHaveLength(0);
  });

  it("shows a Closed account's sentence and sends no schedule read (C67)", async () => {
    const { fetchMock } = renderAt("/accounts/account-1", me, [], "Custodial", {
      account: { ...custodialNzd, status: "Closed", advisoryFeeAccruedThrough: "2027-05-18" },
      advisorySchedule: schedule,
    });

    const fee = await feeSection();
    expect(fee.getByText("This account is closed and is no longer charged.")).toBeInTheDocument();
    expect(fee.queryByText(opening)).not.toBeInTheDocument();
    expect(urlsOf(fetchMock, "/advisory-fee-schedule")).toHaveLength(0);
  });

  it("shows a closing account's section without the rates and sends no schedule read (C67)", async () => {
    const { fetchMock } = renderAt("/accounts/account-1", me, [], "Custodial", {
      account: {
        ...custodialNzd,
        advisoryFeeAccruedThrough: "2027-05-18",
        closure: { id: "cl", status: "InProgress", payoutAmount: 100, withdrawalId: null, requestedAt: "2027-05-20T00:00:00Z", completedAt: null },
      },
      advisorySchedule: schedule,
    });

    const fee = await feeSection();
    expect(fee.queryByText(opening)).not.toBeInTheDocument();
    expect(fee.queryByText("Rates now")).not.toBeInTheDocument();
    expect(urlsOf(fetchMock, "/advisory-fee-schedule")).toHaveLength(0);
  });

  function charge(overrides: Record<string, unknown> = {}) {
    return {
      id: "chg-a1",
      accountId: "account-1",
      currency: "NZD",
      periodFrom: "2027-04-01",
      periodTo: "2027-04-30",
      days: 30,
      averageValue: 800000,
      accruedAmount: 595.890411,
      amount: 595.89,
      collectedAmount: 400,
      waivedAmount: 0,
      unpaidAmount: 195.89,
      chargedAt: "2027-05-02T13:30:02Z",
      runId: "run",
      waiver: null,
      rowVersion: "c1",
      ...overrides,
    };
  }

  it("lists the charges with what was paid and is still owed, a waived charge with its sentence and no note (C64)", async () => {
    const { fetchMock } = renderAt("/accounts/account-1", me, [], "Custodial", {
      account: { ...custodialNzd, advisoryFeeAccruedThrough: "2027-05-18" },
      advisorySchedule: schedule,
      advisoryCharges: () => ({
        items: [
          charge(),
          charge({
            id: "chg-b1",
            periodFrom: "2027-03-01",
            periodTo: "2027-03-31",
            days: 31,
            amount: 64.38,
            collectedAmount: 0,
            waivedAmount: 64.38,
            unpaidAmount: 0,
            waiver: { amount: 64.38, note: null, waivedBy: null, waivedAt: "2027-05-04T02:10:00Z" },
          }),
        ],
        page: 1,
        pageSize: 12,
        totalCount: 2,
      }),
    });

    const fee = await feeSection();
    expect(await fee.findByText("Fees charged")).toBeInTheDocument();
    const table = await fee.findByRole("table", { name: "Fees charged" });
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
      "Period",
      "Days",
      "Average value",
      "Fee",
      "Paid",
      "Still owed",
    ]);
    // C85: every column of figures is numeric, the period is not.
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.classList.contains("text-right")))
      .toEqual([false, true, true, true, true, true]);
    const april = within(within(table).getByText("2027-04-01 to 2027-04-30").closest("tr") as HTMLElement);
    expect(april.getByText("800,000.00 NZD")).toBeInTheDocument();
    expect(april.getByText("595.89 NZD")).toBeInTheDocument();
    expect(april.getByText("400.00 NZD")).toBeInTheDocument();
    expect(april.getByText("195.89 NZD")).toBeInTheDocument();
    const march = within(within(table).getByText("2027-03-01 to 2027-03-31").closest("tr") as HTMLElement);
    expect(march.getByText("64.38 NZD of this fee was waived by your adviser's firm.")).toBeInTheDocument();
    expect(march.getByText("—")).toBeInTheDocument();
    expect(
      fee.getByText(
        "The fee of a period is the daily fees of its days added up. The average value is the average of the account's value over those days.",
      ),
    ).toBeInTheDocument();
    expect(fee.queryByRole("button", { name: "Show earlier" })).not.toBeInTheDocument();
    const [read] = urlsOf(fetchMock, "/advisory-fee-charges");
    expect(new URL(read, "http://localhost").searchParams.get("pageSize")).toBe("12");
  });

  it("adds the next 12 with Show earlier (C64)", async () => {
    const pageOf = (n: number) =>
      Array.from({ length: n === 1 ? 12 : 1 }, (_, index) =>
        charge({ id: `chg-${n}-${index}`, periodFrom: `20${n === 1 ? 27 : 25}-01-${String(index + 1).padStart(2, "0")}`, periodTo: `20${n === 1 ? 27 : 25}-01-${String(index + 1).padStart(2, "0")}` }),
      );
    const { fetchMock } = renderAt("/accounts/account-1", me, [], "Custodial", {
      account: { ...custodialNzd, advisoryFeeAccruedThrough: "2027-05-18" },
      advisorySchedule: schedule,
      advisoryCharges: (params) => {
        const page = Number(params.get("page"));
        return { items: pageOf(page), page, pageSize: 12, totalCount: 13 };
      },
    });

    const fee = await feeSection();
    fireEvent.click(await fee.findByRole("button", { name: "Show earlier" }));
    expect(await fee.findByText("2025-01-01 to 2025-01-01")).toBeInTheDocument();
    expect(within(fee.getByRole("table", { name: "Fees charged" })).getAllByRole("row")).toHaveLength(14);
    expect(urlsOf(fetchMock, "/advisory-fee-charges").map((url) => new URL(url, "http://localhost").searchParams.get("page"))).toContain("2");
    expect(fee.queryByRole("button", { name: "Show earlier" })).not.toBeInTheDocument();
  });

  it("says no fee has been charged yet on an account accrued and not charged, and shows the charges of a closing account (C64, C67)", async () => {
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: {
        ...custodialNzd,
        advisoryFeeAccruedThrough: "2027-05-18",
        closure: { id: "cl", status: "InProgress", payoutAmount: 100, withdrawalId: null, requestedAt: "2027-05-20T00:00:00Z", completedAt: null },
      },
    });

    const fee = await feeSection();
    expect(await fee.findByText("No fee has been charged yet.")).toBeInTheDocument();
  });

  function feeRow(id: string, amount: number, advisoryFee: Record<string, unknown> | null) {
    return {
      id,
      type: "Fee",
      bookedAt: "2027-05-02T13:30:02Z",
      memo: "Advisory fee",
      source: { kind: "AdvisoryFeeRun", id: "run" },
      cash: [{ accountId: "account-1", role: "Fee", amount, currency: "NZD" }],
      security: [],
      advisoryFee,
    };
  }

  it("labels an advisory fee with its period, and a part of a fee with the fee it is part of (C65)", async () => {
    const april = { chargeId: "chg-a1", periodFrom: "2027-04-01", periodTo: "2027-04-30", days: 30, chargeAmount: 595.89 };
    renderAt(
      "/accounts/account-1",
      me,
      [
        feeRow("fee-2", -195.89, april),
        feeRow("fee-1", -400, april),
        feeRow("fee-3", -615.96, { chargeId: "chg-a2", periodFrom: "2027-05-01", periodTo: "2027-05-31", days: 31, chargeAmount: 615.96 }),
        feeRow("fee-4", -10, null),
      ],
      "Custodial",
      { account: custodialNzd },
    );

    const part = within((await screen.findByText("-400.00 NZD")).closest("tr") as HTMLElement);
    expect(part.getByText("Advisory fee")).toBeInTheDocument();
    expect(part.getByText("For 2027-04-01 to 2027-04-30")).toBeInTheDocument();
    expect(part.getByText("Part of a fee of 595.89 NZD.")).toBeInTheDocument();
    const rest = within(screen.getByText("-195.89 NZD").closest("tr") as HTMLElement);
    expect(rest.getByText("For 2027-04-01 to 2027-04-30")).toBeInTheDocument();
    const whole = within(screen.getByText("-615.96 NZD").closest("tr") as HTMLElement);
    expect(whole.getByText("Advisory fee")).toBeInTheDocument();
    expect(whole.getByText("For 2027-05-01 to 2027-05-31")).toBeInTheDocument();
    expect(whole.queryByText(/Part of a fee/)).not.toBeInTheDocument();
    const other = within(screen.getByText("-10.00 NZD").closest("tr") as HTMLElement);
    expect(other.getByText("Fee")).toBeInTheDocument();
    expect(other.queryByText(/^For /)).not.toBeInTheDocument();
  });

  const closingG = { id: "cl-g", status: "InProgress", payoutAmount: 199737.07, withdrawalId: null, requestedAt: "2027-05-20T01:10:00Z", completedAt: null };
  const closedH = { id: "cl-h", status: "Completed", payoutAmount: 0, withdrawalId: null, requestedAt: "2027-05-21T01:10:00Z", completedAt: "2027-05-21T01:10:00Z" };

  it("adds the fee a closure took first to the note of a closing account (C66)", async () => {
    const { fetchMock } = renderAt("/accounts/account-1", me, [], "Custodial", {
      account: { ...custodialNzd, closure: closingG },
      closureItem: { id: "cl-g", status: "InProgress", advisoryFeeCollected: 98.55, advisoryFeeWaived: 0 },
    });

    expect(await screen.findByText("An advisory fee of 98.55 NZD was taken first.")).toBeInTheDocument();
    expect(screen.getByText(/This account is being closed\./)).toBeInTheDocument();
    expect(urlsOf(fetchMock, "/closures/cl-g")).toHaveLength(1);
  });

  it("adds the fee taken and the fee waived to the note of an account closed by a closure, as H (C66)", async () => {
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: { ...custodialNzd, status: "Closed", closure: closedH },
      closureItem: { id: "cl-h", status: "Completed", advisoryFeeCollected: 3, advisoryFeeWaived: 40.84 },
    });

    expect(await screen.findByText("An advisory fee of 3.00 NZD was taken before the account was closed.")).toBeInTheDocument();
    expect(screen.getByText("40.84 NZD of advisory fee was waived by your adviser's firm.")).toBeInTheDocument();
    expect(screen.getByText("Closed on 2027-05-21.")).toBeInTheDocument();
  });

  it("keeps the note as before with both amounts 0, or when the read fails (C66)", async () => {
    renderAt("/accounts/account-1", me, [], "Custodial", {
      account: { ...custodialNzd, status: "Closed", closure: closedH },
    });

    expect(await screen.findByText("Closed on 2027-05-21.")).toBeInTheDocument();
    await new Promise((resolve) => setTimeout(resolve, 50));
    expect(screen.queryByText(/advisory fee/i)).not.toBeInTheDocument();
  });
});

describe("Customer Portal due diligence (customer-portal-due-diligence C101–C107)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: "/profile",
      search: "",
      href: "http://localhost:3000/profile",
      assign: vi.fn(),
    });
  });

  const party = (overrides: Record<string, unknown> = {}) => ({
    kind: "Person",
    role: "Customer",
    person: {
      firstName: "Cee",
      middleNames: "Mere",
      familyName: "Customer",
      dateOfBirth: "1984-03-17",
      address: { lines: ["1 Queen Street", "Auckland 1010"], country: "NZ", countryName: "New Zealand" },
    },
    unverified: [],
    documents: [
      { type: "Passport", recordedAt: "2026-12-16T02:00:00Z" },
      { type: "DriverLicence", recordedAt: "2026-12-17T02:00:00Z" },
    ],
    ...overrides,
  });
  const mine = (overrides: Record<string, unknown> = {}) => ({
    status: "Approved",
    holderKind: "Individual",
    parties: [party()],
    missing: [],
    updatedAt: "2026-12-16T02:10:00Z",
    ...overrides,
  });
  const stillNeeded = "Your adviser still needs:";

  async function section() {
    const heading = await screen.findByRole("heading", { name: "Your details" });
    const card = heading.closest("[data-slot=card]") as HTMLElement;
    await within(card).findByText("To change these details, contact your adviser.");
    return card;
  }

  function lines(card: HTMLElement) {
    const list = within(card).queryByText(stillNeeded)?.parentElement?.querySelector("ul");
    return list ? [...list.querySelectorAll("li")].map((item) => item.textContent) : [];
  }

  it("shows the section after Password and before Tax details and Bank accounts, read only, from the Customer's own read (C101)", async () => {
    const { fetchMock } = renderAt("/profile", me, [], "External", { dueDiligence: mine() });

    const card = await section();
    const headings = [...document.querySelectorAll("[data-slot=card-title], h2")].map((item) => item.textContent);
    expect(headings.indexOf("Your details")).toBeGreaterThan(headings.indexOf("Password"));
    expect(headings.indexOf("Your details")).toBeLessThan(headings.indexOf("Tax details"));
    expect(headings.indexOf("Your details")).toBeLessThan(headings.indexOf("Bank accounts"));
    expect(within(card).getByText("Cee Mere Customer")).toBeInTheDocument();
    expect(within(card).getByText("1984-03-17")).toBeInTheDocument();
    expect(within(card).getByText("1 Queen Street")).toBeInTheDocument();
    expect(within(card).getByText("Auckland 1010")).toBeInTheDocument();
    expect(within(card).getByText("New Zealand")).toBeInTheDocument();
    expect(within(card).getByText("Last updated 2026-12-16")).toBeInTheDocument();
    expect(within(card).queryByRole("button")).not.toBeInTheDocument();
    expect(card.querySelector("form, input, textarea, a")).toBeNull();
    expect(urls(fetchMock).filter((url) => url.endsWith("/users/me/due-diligence"))).toHaveLength(1);
  });

  it.each([
    ["Approved with nothing still needed", mine(), "Approved", "done", "Your firm has approved your details."],
    ["in progress with something still needed", mine({ status: "InProgress", missing: ["Purpose"] }), "In progress", "progress", "Your firm is still collecting your details."],
    ["in progress with nothing still needed", mine({ status: "InProgress" }), "In progress", "progress", "Your firm has your details and is looking at them."],
  ])("shows the status of a record %s in its words and tone (C102)", async (_case, read, word, tone, sentence) => {
    renderAt("/profile", me, [], "External", { dueDiligence: read });

    const card = await section();
    expect(within(card).getByText(word)).toHaveAttribute("data-tone", tone);
    expect(within(card).getByText(sentence)).toBeInTheDocument();
  });

  it("lists what the adviser still needs in its words and order, a missing particular not also as unverified (C103)", async () => {
    renderAt("/profile", me, [], "External", {
      dueDiligence: mine({
        status: "InProgress",
        missing: ["DateOfBirth", "Purpose"],
        parties: [party({ person: { ...party().person, dateOfBirth: null }, unverified: ["Name", "DateOfBirth"] })],
      }),
    });

    const card = await section();
    expect(within(card).getByText(stillNeeded)).toBeInTheDocument();
    expect(lines(card)).toEqual(["Your date of birth", "Why you are investing with your firm", "An identity document that shows your name"]);
    expect(within(card).getByText("Your adviser will ask you for these. You cannot send them here.")).toBeInTheDocument();
  });

  it("makes the two document lines one when both particulars are unverified, also beside Approved (C103)", async () => {
    renderAt("/profile", me, [], "External", { dueDiligence: mine({ parties: [party({ unverified: ["Name", "DateOfBirth"] })] }) });

    const card = await section();
    expect(within(card).getByText("Approved")).toBeInTheDocument();
    expect(lines(card)).toEqual(["An identity document that shows your name and your date of birth"]);
  });

  it("shows no list when nothing is still needed (C103)", async () => {
    renderAt("/profile", me, [], "External", { dueDiligence: mine() });

    const card = await section();
    expect(within(card).queryByText(stillNeeded)).not.toBeInTheDocument();
  });

  it("lists the documents oldest first by type and day, with no number or link (C104)", async () => {
    renderAt("/profile", me, [], "External", {
      dueDiligence: mine({ parties: [party({ documents: [...party().documents, { type: "Other", recordedAt: "2026-12-18T02:00:00Z" }] })] }),
    });

    const card = await section();
    const documents = [...card.querySelectorAll("[data-slot=identity-documents] li")].map((item) => item.textContent);
    expect(documents).toEqual(["Passport, recorded 2026-12-16", "Driver licence, recorded 2026-12-17", "Other document, recorded 2026-12-18"]);
  });

  it("shows a Customer with no record what is not provided yet and the four lines (C105)", async () => {
    renderAt("/profile", me, [], "External", { dueDiligence: myNoRecord });

    const card = await section();
    expect(within(card).getByText("In progress")).toHaveAttribute("data-tone", "progress");
    expect(within(card).getAllByText("Not provided yet")).toHaveLength(3);
    expect(lines(card)).toEqual(["Your full legal name", "Your date of birth", "Your home address", "Why you are investing with your firm"]);
    expect(within(card).getByText("None recorded yet.")).toBeInTheDocument();
    expect(within(card).queryByText(/^Last updated/)).not.toBeInTheDocument();
  });

  it("says when the details could not be read", async () => {
    renderAt("/profile", me, [], "External", { dueDiligence: () => new Response("", { status: 500 }) });

    expect(await screen.findByText("Your details could not be read.")).toBeInTheDocument();
  });

  it("says no word of what the firm thinks, of a decline or of a check, in any state, and sends no write (C107)", async () => {
    const states = [
      mine(),
      myNoRecord,
      mine({ status: "InProgress", missing: ["Address"], parties: [party({ unverified: ["Name"] })] }),
    ];
    for (const read of states) {
      const { fetchMock } = renderAt("/profile", me, [], "External", { dueDiligence: read });
      const text = (await section()).textContent ?? "";
      expect(text).not.toMatch(/due diligence|\brecord\b|submission|verif|complian|\bcheck|review|risk|declin|rating|\blevel\b|restrict/i);
      expect(
        fetchMock.mock.calls.map(([input, init]) => callOf(input, init)).filter((call) => call.url.includes("/due-diligence") && call.method !== "GET"),
      ).toEqual([]);
      cleanup();
    }
  });

  describe("the line of the Dashboard (C106)", () => {
    const line = "Your firm is still setting up your details. See what it holds on your Profile.";

    function accountsCalls(fetchMock: ReturnType<typeof vi.mocked<typeof fetch>>) {
      return urls(fetchMock).filter((url) => /\/accounts\?/.test(url));
    }

    it("shows a Customer with no account and a record in progress the line with a link to the Profile", async () => {
      const { fetchMock } = renderAt("/dashboard", me, [], "External", { accounts: [], dueDiligence: myNoRecord });

      const shown = await screen.findByText(/^Your firm is still setting up your details\./);
      expect(shown.closest("p")).toHaveTextContent(line);
      expect(within(shown.closest("p")!).getByRole("link", { name: "Profile" })).toHaveAttribute("href", "/profile");
      const accounts = accountsCalls(fetchMock).map((url) => new URL(url, "http://localhost").searchParams);
      expect(accounts.some((params) => params.get("page") === "1" && params.get("pageSize") === "1" && !params.has("custodyMode"))).toBe(true);
      expect(urls(fetchMock).filter((url) => url.endsWith("/users/me/due-diligence"))).toHaveLength(1);
    });

    it("shows no line once the record is approved", async () => {
      const { fetchMock } = renderAt("/dashboard", me, [], "External", { accounts: [], dueDiligence: mine() });

      await screen.findByRole("heading", { name: "Dashboard" });
      await waitFor(() => expect(urls(fetchMock).filter((url) => url.endsWith("/users/me/due-diligence"))).toHaveLength(1));
      expect(screen.queryByText(/^Your firm is still setting up your details/)).not.toBeInTheDocument();
    });

    it("sends no due diligence read and shows no line for a Customer with an account", async () => {
      const { fetchMock } = renderAt("/dashboard", me, [], "External", { dueDiligence: myNoRecord });

      await screen.findByRole("heading", { name: "Dashboard" });
      await waitFor(() => expect(accountsCalls(fetchMock).length).toBeGreaterThan(0));
      expect(urls(fetchMock).filter((url) => url.endsWith("/users/me/due-diligence"))).toHaveLength(0);
      expect(screen.queryByText(/^Your firm is still setting up your details/)).not.toBeInTheDocument();
    });

    it("shows no line when the read fails", async () => {
      const { fetchMock } = renderAt("/dashboard", me, [], "External", {
        accounts: [],
        dueDiligence: () => new Response("", { status: 500 }),
      });

      await screen.findByRole("heading", { name: "Dashboard" });
      await waitFor(() => expect(urls(fetchMock).filter((url) => url.endsWith("/users/me/due-diligence"))).toHaveLength(1));
      expect(screen.queryByText(/^Your firm is still setting up your details/)).not.toBeInTheDocument();
    });
  });
});

