import { configureStore } from "@reduxjs/toolkit";
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { Provider } from "react-redux";
import { createMemoryRouter, RouterProvider } from "react-router";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { CreateTransactionPage } from "@/features/transactions/CreateTransactionPage";
import { sessionSlice, setCurrentUser, type CurrentUser } from "@/features/session/sessionSlice";
import { api } from "@/shared/api/api";
import { chooseOption, openSelect, pickOption } from "@/test/chooseOption";
import { bookedAtExamples, handEntryAtDayEnd, reversalOfDepositOnOutsideDate } from "@/test/outsideDate";
import { numericColumns, numericOnly } from "@/test/numeric";
import { fieldRows } from "@/test/fieldWidths";
import { accountPageRoute, openAccountTab } from "@/test/accountPage";
import { dayTexts, markerKind } from "@/test/chart";
import { exampleAccountPerformance, openingIncompletePerformance } from "@/test/performance";

const accountId = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";
const customerId = "cccccccccccccccc-cccc-cccc-cccc-cccccccccccc";

const account = {
  id: accountId,
  tenantId: "22222222-2222-2222-2222-222222222222",
  customerId,
  name: "Everyday spending",
  type: "Brokerage",
  custodyMode: "External",
  currency: "NZD",
  status: "Open",
  isActive: true,
  cashBalance: 1250.5,
  rowVersion: "AAAA",
};

// P13: portfolios are assigned to Custodial accounts only (custody-modes R14).
const custodialAccount = { ...account, custodyMode: "Custodial" };

const holding = {
  id: "hhhhhhhh-hhhh-hhhh-hhhh-hhhhhhhhhhhh",
  accountId,
  instrumentId: "dddddddd-dddd-dddd-dddd-dddddddddddd",
  symbol: "DEMO",
  name: "Demo Fund",
  quantity: 100,
  cost: 5000,
  costCurrency: "NZD",
};

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/json" },
  });
}

function user(overrides: Partial<CurrentUser> = {}): CurrentUser {
  return {
    id: "11111111-1111-1111-1111-111111111111",
    name: "Pat Admin",
    email: "pat@north.example",
    role: "tenantAdmin",
    status: "active",
    tenantId: account.tenantId,
    tenantCode: "north-advisory",
    adviserId: null,
    rowVersion: "AAAA",
    ...overrides,
  };
}

const currencyCatalog = [
  { code: "NZD", name: "New Zealand dollar", decimalPlaces: 2, isActive: true },
  { code: "USD", name: "US dollar", decimalPlaces: 2, isActive: true },
];

/** The action links of the account page that are on the screen, in their order (page structure "Actions"). */
function actionLinks() {
  const actions = [
    "Place order",
    "Transfer securities",
    "Transfer",
    "Convert",
    "Withdraw",
    "Cash in or out",
    "Adjust",
    "New transaction",
    "TransferIn",
    "TransferOut",
    "Buy",
    "Sell",
    "StockIn",
    "StockOut",
    "Split",
    "Bonus",
    "Scrip",
    "CloseOut",
  ];
  return screen
    .queryAllByRole("link")
    .map((link) => link.textContent ?? "")
    .filter((text) => actions.includes(text));
}

/** The URLs of every request sent. */
function urlsOf(fetchMock: ReturnType<typeof vi.mocked<typeof fetch>>) {
  return fetchMock.mock.calls.map(([input]) =>
    typeof input === "string" ? input : input instanceof Request ? input.url : String(input),
  );
}

function renderDetail(
  fetchImpl: (url: string, method: string, body?: string) => Response,
  me: CurrentUser = user(),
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
    if (url.includes("/currencies") && method === "GET") {
      return new Response(JSON.stringify(currencyCatalog), { status: 200, headers: { "Content-Type": "application/json" } });
    }
    return fetchImpl(url, method, body);
  });

  const router = createMemoryRouter(
    [
      { path: "/accounts", element: <p>accounts list</p> },
      accountPageRoute,
      { path: "/rebalances/:id", element: <p>rebalance page</p> },
    ],
    { initialEntries: [`/accounts/${accountId}`] },
  );

  render(
    <Provider store={store}>
      <RouterProvider router={router} />
    </Provider>,
  );

  return { fetchMock, router };
}

describe("AccountDetailPage", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: `/accounts/${accountId}`,
      search: "",
      href: `http://localhost:3000/accounts/${accountId}`,
      assign: vi.fn(),
    });
  });

  it("shows the status as a status badge with its tone (adviser-portal-page-pass PP2)", async () => {
    renderDetail((url, method) => {
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json({ ...account, status: "Closed", isActive: false });
      }
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByText("Closed")).toHaveAttribute("data-tone", "neutral");
  });

  it("has numeric cells in the columns of figures of the holdings and the activity (adviser-portal-page-pass PP4)", async () => {
    renderDetail((url, method) => {
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [holding] });
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({
          items: [
            {
              id: "74444444-4444-4444-4444-444444444444",
              tenantId: account.tenantId,
              type: "Deposit",
              bookedAt: "2026-11-09T20:00:00Z",
              memo: null,
              reference: null,
              originalTransactionId: null,
              reversedByTransactionId: null,
              rowVersion: "AAAA",
              security: [],
              cash: [{ accountId, customerId, role: "Principal", amount: 800, currency: "NZD", fee: null }],
            },
          ],
          page: 1,
          pageSize: 20,
          totalCount: 1,
        });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json(account);
      }
      return new Response("", { status: 404 });
    });

    await openAccountTab("Holdings");
    expect(numericColumns(await screen.findByRole("table", { name: "Holdings" }))).toEqual(numericOnly(["Quantity", "Cost"]));
    await openAccountTab("Activity");
    const activity = await screen.findByRole("table", { name: "Activity" });
    expect(numericColumns(activity)).toEqual(numericOnly(["Amount"]));
  });

  it.each([["Custodial", true], ["External", false]])(
    "shows the custody mode %s with the custody tag only when Custodial (adviser-portal-page-pass PP7)",
    async (custodyMode, tagged) => {
      renderDetail((url, method) => {
        if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
          return json({ ...account, custodyMode });
        }
        if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
          return json({ items: [] });
        }
        return new Response("", { status: 404 });
      });

      await screen.findByRole("heading", { name: "Everyday spending" });
      // adviser-portal-page-structure PS10: the custody is in the line of the header.
      const line = screen.getByRole("heading", { level: 1, name: "Everyday spending" }).nextElementSibling as HTMLElement;
      expect(within(line).getByText(custodyMode)).toBeInTheDocument();
      expect(line.querySelector('[data-slot="custody-tag"]') !== null).toBe(tagged);
    },
  );

  it("shows cash balance and holdings for the account", async () => {
    const { fetchMock } = renderDetail((url, method) => {
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [holding] });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json(account);
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByRole("heading", { name: "Everyday spending" })).toBeInTheDocument();
    expect(await screen.findByText("1,250.50 NZD")).toBeInTheDocument();
    expect(screen.getByText("Brokerage")).toBeInTheDocument();
    expect(screen.getByText("External")).toBeInTheDocument();
    expect(screen.queryByText("Forbidden")).not.toBeInTheDocument();
    expect(document.querySelector('input[type="password"]')).toBeNull();

    await openAccountTab("Holdings");
    const holdings = await screen.findByRole("table", { name: "Holdings" });
    expect(within(holdings).getByText("DEMO")).toBeInTheDocument();
    expect(within(holdings).getByText("Demo Fund")).toBeInTheDocument();
    expect(within(holdings).getByText("100")).toBeInTheDocument();
    expect(within(holdings).getByText("5,000.00")).toBeInTheDocument();
    expect(within(holdings).getByText("NZD")).toBeInTheDocument();

    const requests = fetchMock.mock.calls.map(([input]) => input).filter((input): input is Request => input instanceof Request);
    const accountRequest = requests.find((request) => request.url.endsWith(`/accounts/${accountId}`));
    const holdingsRequest = requests.find((request) => request.url.endsWith(`/accounts/${accountId}/holdings`));
    expect(accountRequest?.url).toBe(`http://localhost:3000/api/accounts/${accountId}`);
    expect(holdingsRequest?.url).toBe(`http://localhost:3000/api/accounts/${accountId}/holdings`);
    for (const request of [accountRequest, holdingsRequest]) {
      expect(request?.method).toBe("GET");
      expect(request?.headers.get("Authorization")).toBeNull();
      expect(request?.credentials).toBe("include");
      expect(new URL(request?.url ?? "").searchParams.has("tenantId")).toBe(false);
    }
  });

  it("posts a Buy and shows the updated cash, quantity, and new row", async () => {
    const instrumentId = holding.instrumentId;
    const createdId = "99999999-9999-9999-9999-999999999999";
    const postedBuy = {
      id: createdId,
      tenantId: account.tenantId,
      type: "Buy",
      cash: [{ accountId, customerId, amount: -1250, currency: "NZD" }],
      bookedAt: "2026-10-10T21:00:00Z",
      memo: null,
      reference: null,
      originalTransactionId: null,
      reversedByTransactionId: null,
      rowVersion: "BBBB",
      security: [{ accountId, customerId, instrumentId, quantity: 50, cost: 750, costCurrency: "USD" }],
    };
    let posted = false;

    const store = configureStore({
      reducer: {
        session: sessionSlice.reducer,
        [api.reducerPath]: api.reducer,
      },
      middleware: (getDefault) => getDefault().concat(api.middleware),
    });
    store.dispatch(setCurrentUser(user({ role: "adviser", name: "Sam Reed" })));

    vi.mocked(fetch).mockImplementation(async (input, init) => {
      const url = typeof input === "string" ? input : input instanceof Request ? input.url : String(input);
      const method = init?.method ?? (input instanceof Request ? input.method : "GET");
      if (url.includes("/instruments") && method === "GET") {
        return json({
          items: [{
            id: instrumentId,
            tenantId: account.tenantId,
            symbol: "DEMO",
            name: "Demo Fund",
            quoteCurrency: "NZD",
            isActive: true,
            rowVersion: "AAAA",
          }],
          page: 1,
          pageSize: 100,
          totalCount: 1,
        });
      }
      if (url.endsWith("/transactions/buy") && method === "POST") {
        posted = true;
        return json({ id: createdId }, 201);
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({
          items: posted ? [postedBuy] : [],
          page: 1,
          pageSize: 20,
          totalCount: posted ? 1 : 0,
        });
      }
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [{ ...holding, quantity: posted ? 150 : 100 }] });
      }
      if (url.includes("/currencies") && method === "GET") {
        return json(currencyCatalog);
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json({ ...account, cashBalance: posted ? 0.5 : 1250.5 });
      }
      return new Response("", { status: 404 });
    });

    const router = createMemoryRouter(
      [
        accountPageRoute,
        { path: "/accounts/:id/transactions/new", element: <CreateTransactionPage /> },
      ],
      { initialEntries: [`/accounts/${accountId}`] },
    );

    render(
      <Provider store={store}>
        <RouterProvider router={router} />
      </Provider>,
    );

    expect(await screen.findByText("1,250.50 NZD")).toBeInTheDocument();
    await openAccountTab("Holdings");
    expect(await screen.findByText("100")).toBeInTheDocument();
    // Page structure "Actions": New transaction on Holdings opens the form on Buy.
    const buy = await screen.findByRole("link", { name: "New transaction" });
    expect(buy).toHaveAttribute("href", `/accounts/${accountId}/transactions/new?type=Buy`);
    fireEvent.click(buy);

    await chooseOption("Instrument", "DEMO Demo Fund");
    fireEvent.change(screen.getByLabelText("Quantity"), { target: { value: "50" } });
    fireEvent.change(screen.getByLabelText("Price per unit (NZD)"), { target: { value: "25" } });
    fireEvent.change(screen.getByLabelText("Booked at"), {
      target: { value: "2026-10-11T10:00" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Post transaction" }));

    expect(await screen.findByRole("heading", { name: "Everyday spending" })).toBeInTheDocument();
    expect(await screen.findByText("0.50 NZD")).toBeInTheDocument();
    expect(screen.queryByText("1,250.50 NZD")).not.toBeInTheDocument();
    expect(router.state.location.pathname).toBe(`/accounts/${accountId}`);
    await openAccountTab("Holdings");
    expect(await screen.findByText("150")).toBeInTheDocument();
    expect(screen.queryByText("100")).not.toBeInTheDocument();
    await openAccountTab("Activity");
    expect(await screen.findByRole("link", { name: "Buy" })).toHaveAttribute(
      "href",
      `/transactions/${createdId}`,
    );
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("posts a Sell and shows higher cash and lower quantity", async () => {
    const instrumentId = holding.instrumentId;
    const createdId = "99999999-9999-9999-9999-999999999999";
    let posted = false;

    const store = configureStore({
      reducer: {
        session: sessionSlice.reducer,
        [api.reducerPath]: api.reducer,
      },
      middleware: (getDefault) => getDefault().concat(api.middleware),
    });
    store.dispatch(setCurrentUser(user({ role: "adviser", name: "Sam Reed" })));

    const fetchMock = vi.mocked(fetch);
    fetchMock.mockImplementation(async (input, init) => {
      const url = typeof input === "string" ? input : input instanceof Request ? input.url : String(input);
      const method = init?.method ?? (input instanceof Request ? input.method : "GET");
      if (url.includes("/instruments") && method === "GET") {
        return json({
          items: [{
            id: instrumentId,
            tenantId: account.tenantId,
            symbol: "DEMO",
            name: "Demo Fund",
            quoteCurrency: "NZD",
            isActive: true,
            rowVersion: "AAAA",
          }],
          page: 1,
          pageSize: 100,
          totalCount: 1,
        });
      }
      if (url.endsWith("/transactions/sell") && method === "POST") {
        posted = true;
        return json({ id: createdId }, 201);
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({
          items: posted
            ? [{
              id: createdId,
              tenantId: account.tenantId,
              type: "Sell",
              cash: [{ accountId, customerId, amount: 1250, currency: "NZD" }],
              bookedAt: "2026-10-10T22:00:00Z",
              memo: null,
              reference: null,
              originalTransactionId: null,
              reversedByTransactionId: null,
              rowVersion: "BBBB",
              security: [{ accountId, customerId, instrumentId, quantity: -40, cost: 2000, costCurrency: "NZD" }],
            }]
            : [],
          page: 1,
          pageSize: 20,
          totalCount: posted ? 1 : 0,
        });
      }
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [{ ...holding, quantity: posted ? 60 : 100, cost: posted ? 3000 : 5000 }] });
      }
      if (url.includes("/currencies") && method === "GET") {
        return json(currencyCatalog);
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json({ ...account, cashBalance: posted ? 2500.5 : 1250.5 });
      }
      return new Response("", { status: 404 });
    });

    const router = createMemoryRouter(
      [
        accountPageRoute,
        { path: "/accounts/:id/transactions/new", element: <CreateTransactionPage /> },
      ],
      { initialEntries: [`/accounts/${accountId}`] },
    );

    render(
      <Provider store={store}>
        <RouterProvider router={router} />
      </Provider>,
    );

    expect(await screen.findByText("1,250.50 NZD")).toBeInTheDocument();
    await openAccountTab("Holdings");
    expect(await screen.findByText("100")).toBeInTheDocument();
    // Page structure "Actions": the type is chosen on the form that New transaction opens.
    fireEvent.click(await screen.findByRole("link", { name: "New transaction" }));
    await chooseOption("Type", "Sell");

    await chooseOption("Instrument", "DEMO Demo Fund");
    fireEvent.change(screen.getByLabelText("Quantity"), { target: { value: "40" } });
    fireEvent.change(screen.getByLabelText("Price per unit (NZD)"), { target: { value: "31.25" } });
    fireEvent.change(screen.getByLabelText("Booked at"), {
      target: { value: "2026-10-11T11:00" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Post transaction" }));

    expect(await screen.findByRole("heading", { name: "Everyday spending" })).toBeInTheDocument();
    expect(await screen.findByText("2,500.50 NZD")).toBeInTheDocument();
    expect(screen.queryByText("1,250.50 NZD")).not.toBeInTheDocument();
    expect(router.state.location.pathname).toBe(`/accounts/${accountId}`);
    await openAccountTab("Holdings");
    expect(await screen.findByText("60")).toBeInTheDocument();
    expect(screen.getByText("3,000.00")).toBeInTheDocument();
    expect(screen.queryByText("100")).not.toBeInTheDocument();

    const post = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.method === "POST");
    expect(post!.url).toBe("http://localhost:3000/api/transactions/sell");
    const body = JSON.parse(await post!.clone().text()) as Record<string, unknown>;
    expect(body).toEqual(expect.objectContaining({ instrumentId, quantity: 40, price: 31.25 }));
    expect(body).not.toHaveProperty("type");
    expect(body).not.toHaveProperty("security");
    expect(body).not.toHaveProperty("cost");
    expect(body).not.toHaveProperty("tenantId");
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it.each([
    ["Bank", "Open"],
    ["Cash", "Open"],
    ["Brokerage", "Closed"],
  ] as const)("hides security actions when the account is %s and %s", async (type, status) => {
    renderDetail((url, method) => {
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json({ ...account, type, status });
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByRole("heading", { name: "Everyday spending" })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Buy" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Split" })).not.toBeInTheDocument();
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("shows no holdings when the projection is empty", async () => {
    renderDetail((url, method) => {
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json(account);
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByText("1,250.50 NZD")).toBeInTheDocument();
    await openAccountTab("Holdings");
    expect(await screen.findByText("No holdings.")).toBeInTheDocument();
  });

  it.each(["Bank", "Cash", "Brokerage", "Other"] as const)(
    "links an open %s account to Cash in or out, Transfer and Convert, and to New transaction where it holds securities",
    async (type) => {
      renderDetail((url, method) => {
        if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
          return json({ items: [] });
        }
        if (url.includes("/transactions") && method === "GET") {
          return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
        }
        if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
          return json({ ...account, type, status: "Open" });
        }
        return new Response("", { status: 404 });
      });

      expect(await screen.findByRole("heading", { name: "Everyday spending" })).toBeInTheDocument();
      // Page structure "Actions": TransferIn and TransferOut are chosen on the form that "Cash in or out" opens.
      expect(await screen.findByRole("link", { name: "Cash in or out" })).toHaveAttribute(
        "href",
        `/accounts/${accountId}/transactions/new?type=TransferIn`,
      );
      expect(screen.queryByRole("link", { name: "TransferIn" })).not.toBeInTheDocument();
      expect(screen.queryByRole("link", { name: "TransferOut" })).not.toBeInTheDocument();
      expect(screen.getByRole("link", { name: "Transfer" })).toHaveAttribute(
        "href",
        `/accounts/${accountId}/transfer`,
      );
      expect(screen.getByRole("link", { name: "Convert" })).toHaveAttribute(
        "href",
        `/accounts/${accountId}/convert`,
      );
      await openAccountTab("Holdings");
      await screen.findByRole("heading", { name: "Holdings" });
      expect(screen.queryByRole("link", { name: "New transaction" }) !== null).toBe(type === "Brokerage" || type === "Other");
      expect(screen.queryByRole("link", { name: "Buy" })).not.toBeInTheDocument();
      expect(document.querySelector('input[type="password"]')).toBeNull();
    },
  );

  it("posts a TransferIn from an open Bank account and shows it in activity", async () => {
    const createdId = "99999999-9999-9999-9999-999999999999";
    let posted = false;

    const store = configureStore({
      reducer: {
        session: sessionSlice.reducer,
        [api.reducerPath]: api.reducer,
      },
      middleware: (getDefault) => getDefault().concat(api.middleware),
    });
    store.dispatch(setCurrentUser(user({ role: "adviser", name: "Sam Reed" })));

    const fetchMock = vi.mocked(fetch);
    fetchMock.mockImplementation(async (input, init) => {
      const url = typeof input === "string" ? input : input instanceof Request ? input.url : String(input);
      const method = init?.method ?? (input instanceof Request ? input.method : "GET");
      if (url.endsWith("/transactions/transfer-in") && method === "POST") {
        posted = true;
        return json({ id: createdId }, 201);
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({
          items: posted
            ? [{
              id: createdId,
              tenantId: account.tenantId,
              accountId,
              customerId,
              type: "TransferIn",
              cash: [{ accountId, customerId, amount: 80, currency: "NZD" }],
              bookedAt: "2026-10-11T20:00:00Z",
              memo: "Salary",
              reference: null,
              originalTransactionId: null,
              reversedByTransactionId: null,
              rowVersion: "BBBB",
            }]
            : [],
          page: 1,
          pageSize: 20,
          totalCount: posted ? 1 : 0,
        });
      }
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.includes("/currencies") && method === "GET") {
        return json(currencyCatalog);
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json({ ...account, type: "Bank", cashBalance: posted ? 1330.5 : 1250.5 });
      }
      if (url.includes("/instruments") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 100, totalCount: 0 });
      }
      return new Response("", { status: 404 });
    });

    const router = createMemoryRouter(
      [
        accountPageRoute,
        { path: "/accounts/:id/transactions/new", element: <CreateTransactionPage /> },
      ],
      { initialEntries: [`/accounts/${accountId}`] },
    );

    render(
      <Provider store={store}>
        <RouterProvider router={router} />
      </Provider>,
    );

    fireEvent.click(await screen.findByRole("link", { name: "Cash in or out" }));
    fireEvent.change(await screen.findByLabelText("Amount (NZD)"), { target: { value: "80" } });
    fireEvent.change(screen.getByLabelText("Memo"), { target: { value: "Salary" } });
    fireEvent.change(screen.getByLabelText("Booked at"), {
      target: { value: "2026-10-12T09:00" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Post transaction" }));

    expect(await screen.findByRole("heading", { name: "Everyday spending" })).toBeInTheDocument();
    expect(await screen.findByText("1,330.50 NZD")).toBeInTheDocument();
    expect(router.state.location.pathname).toBe(`/accounts/${accountId}`);
    await openAccountTab("Activity");
    expect(await screen.findByRole("link", { name: "TransferIn" })).toHaveAttribute(
      "href",
      `/transactions/${createdId}`,
    );

    const post = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.method === "POST");
    const body = JSON.parse(await post!.clone().text()) as Record<string, unknown>;
    expect(post?.url).toBe("http://localhost:3000/api/transactions/transfer-in");
    expect(body).toEqual({
      accountId,
      amount: 80,
      bookedAt: "2026-10-11T20:00:00.000Z",
      memo: "Salary",
    });
    expect(post?.headers.get("Idempotency-Key")).toMatch(
      /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i,
    );
    expect(body).not.toHaveProperty("security");
    expect(body).not.toHaveProperty("tenantId");
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it.each([
    // D39: deposits to a Custodial account come from the bank statement. D44 (withdrawals R45): money leaves it as a
    // withdrawal, not a hand TransferOut. D69 (orders R48): a trade on it is an order. In-kind-transfers D86 (R48):
    // securities move in or out by an in-kind transfer. Page structure "Actions": each action is on the tab of what it
    // changes, and an External account enters a hand type from "Cash in or out" and "New transaction" (PS32).
    ["Custodial", ["Transfer", "Convert", "Withdraw", "Adjust"], ["Place order", "Transfer securities"]],
    ["External", ["Transfer", "Convert", "Cash in or out"], ["New transaction"]],
  ])("offers the manual entry matrix actions on a %s Brokerage account, each on its tab (D18)", async (custodyMode, overview, holdings) => {
    renderDetail((url, method) => {
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json({ ...account, custodyMode });
      }
      return new Response("", { status: 404 });
    });

    await screen.findByRole("link", { name: "Transfer" });
    expect(actionLinks()).toEqual(overview);
    await openAccountTab("Holdings");
    await screen.findByRole("heading", { name: "Holdings" });
    expect(actionLinks()).toEqual(holdings);
  });

  it("hides transfer actions when the account is closed", async () => {
    renderDetail((url, method) => {
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json({ ...account, type: "Bank", status: "Closed" });
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByRole("heading", { name: "Everyday spending" })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "TransferIn" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "TransferOut" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Transfer" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Convert" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Buy" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Close" })).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Reopen" })).toBeInTheDocument();
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("shows the cash leg on this account in activity, negative on the source of a transfer", async () => {
    const otherAccountId = "b2222222-2222-2222-2222-222222222222";
    renderDetail((url, method) => {
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({
          items: [
            {
              id: "71111111-1111-1111-1111-111111111111",
              tenantId: account.tenantId,
              type: "InternalTransfer",
              bookedAt: "2026-11-09T20:00:00Z",
              memo: null,
              reference: null,
              originalTransactionId: null,
              reversedByTransactionId: null,
              rowVersion: "AAAA",
              cash: [
                { accountId: otherAccountId, customerId, amount: 500, currency: "NZD" },
                { accountId, customerId, amount: -500, currency: "NZD" },
              ],
              security: [],
            },
          ],
          page: 1,
          pageSize: 20,
          totalCount: 1,
        });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json({ ...account, type: "Bank", status: "Open" });
      }
      return new Response("", { status: 404 });
    });

    await openAccountTab("Activity");
    const activity = await screen.findByRole("table", { name: "Activity" });
    expect(within(activity).getByRole("columnheader", { name: "Amount" })).toBeInTheDocument();
    const row = within(activity).getByRole("row", { name: /InternalTransfer/ });
    expect(row).toHaveTextContent("-500.00 NZD");
    expect(row).not.toHaveTextContent(/(^|[^-])500 NZD/);
  });

  it("shows the sum of this account's cash legs and the fee included (adviser-portal-fees F13)", async () => {
    const fee = { kind: "Brokerage", scheduleId: "abababab-abab-abab-abab-abababababab", basisAmount: 1250, amount: 10, currency: "NZD" };
    renderDetail((url, method) => {
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.includes("/transactions") && method === "GET") {
        const base = {
          tenantId: account.tenantId,
          bookedAt: "2026-11-09T20:00:00Z",
          memo: null,
          reference: null,
          originalTransactionId: null,
          reversedByTransactionId: null,
          rowVersion: "AAAA",
          security: [],
        };
        return json({
          items: [
            {
              ...base,
              id: "73333333-3333-3333-3333-333333333333",
              type: "Buy",
              cash: [
                { accountId, customerId, role: "Principal", amount: -1250, currency: "NZD", fee: null },
                { accountId, customerId, role: "Fee", amount: -10, currency: "NZD", fee },
              ],
            },
            {
              ...base,
              id: "74444444-4444-4444-4444-444444444444",
              type: "Sell",
              cash: [{ accountId, customerId, role: "Principal", amount: 800, currency: "NZD", fee: null }],
            },
          ],
          page: 1,
          pageSize: 20,
          totalCount: 2,
        });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json({ ...account, type: "Brokerage", status: "Open" });
      }
      return new Response("", { status: 404 });
    });

    await openAccountTab("Activity");
    const activity = await screen.findByRole("table", { name: "Activity" });
    const buy = within(activity).getByRole("row", { name: /Buy/ });
    expect(buy).toHaveTextContent("-1,260.00 NZD");
    expect(buy).not.toHaveTextContent("-1,250.00 NZD");
    expect(within(buy).getByText("incl. fee 10.00 NZD")).toBeInTheDocument();
    const sell = within(activity).getByRole("row", { name: /Sell/ });
    expect(sell).toHaveTextContent("800.00 NZD");
    expect(sell).not.toHaveTextContent("incl. fee");
  });

  it("shows the leg on this account and the rate line for an FX conversion", async () => {
    const usdAccountId = "b3333333-3333-3333-3333-333333333333";
    renderDetail((url, method) => {
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({
          items: [
            {
              id: "72222222-2222-2222-2222-222222222222",
              tenantId: account.tenantId,
              type: "FxConversion",
              bookedAt: "2026-11-09T20:00:00Z",
              memo: null,
              reference: null,
              originalTransactionId: null,
              reversedByTransactionId: null,
              rowVersion: "AAAA",
              cash: [
                { accountId, customerId, amount: -845.74, currency: "NZD" },
                { accountId: usdAccountId, customerId, amount: 500, currency: "USD" },
              ],
              security: [],
              fx: { baseCurrency: "NZD", quoteCurrency: "USD", rate: 0.5912, rateAsOfDate: "2026-11-09" },
            },
          ],
          page: 1,
          pageSize: 20,
          totalCount: 1,
        });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json({ ...account, type: "Bank", status: "Open" });
      }
      return new Response("", { status: 404 });
    });

    await openAccountTab("Activity");
    const activity = await screen.findByRole("table", { name: "Activity" });
    const row = within(activity).getByRole("row", { name: /FxConversion/ });
    expect(row).toHaveTextContent("-845.74 NZD");
    expect(row).not.toHaveTextContent("500 USD");
    expect(row).toHaveTextContent("1 NZD = 0.5912 USD (as of 2026-11-09)");
    expect(row).toHaveTextContent("2026-11-10 09:00");
  });

  it("closes an open account with the current rowVersion and shows Closed", async () => {
    const posted: string[] = [];
    let closed = false;
    vi.spyOn(window, "confirm").mockReturnValue(true);
    const { fetchMock } = renderDetail((url, method, body) => {
      if (url.endsWith(`/accounts/${accountId}/close`) && method === "POST") {
        posted.push(body ?? "");
        closed = true;
        return new Response(null, { status: 204 });
      }
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json({
          ...account,
          status: closed ? "Closed" : "Open",
          isActive: !closed,
        });
      }
      return new Response("", { status: 404 });
    });

    fireEvent.click(await screen.findByRole("button", { name: "Close" }));

    expect(await screen.findByText("Closed")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Close" })).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Reopen" })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "TransferIn" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Buy" })).not.toBeInTheDocument();
    expect(posted).toEqual([JSON.stringify({ rowVersion: "AAAA" })]);
    expect(window.confirm).toHaveBeenCalledWith("Close this account?");

    const post = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.method === "POST");
    expect(post?.url).toBe(`http://localhost:3000/api/accounts/${accountId}/close`);
    expect(post?.credentials).toBe("include");
    expect(post?.headers.get("Authorization")).toBeNull();
    expect(post?.headers.get("X-MyWealth-Request")).toBe("1");
    expect(new URL(post?.url ?? "").searchParams.has("tenantId")).toBe(false);
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("does not close the account when confirm is dismissed", async () => {
    vi.spyOn(window, "confirm").mockReturnValue(false);
    const { fetchMock } = renderDetail((url, method) => {
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json(account);
      }
      return new Response("", { status: 404 });
    });

    fireEvent.click(await screen.findByRole("button", { name: "Close" }));

    expect(screen.getByText("Open")).toBeInTheDocument();
    const posts = fetchMock.mock.calls
      .map(([input]) => input)
      .filter((input): input is Request => input instanceof Request && input.method === "POST");
    expect(posts).toEqual([]);
  });

  it("stays on the page and shows a close rejection", async () => {
    const problem = "Cannot close an account while the cash balance is not zero.";
    vi.spyOn(window, "confirm").mockReturnValue(true);
    renderDetail((url, method) => {
      if (url.endsWith(`/accounts/${accountId}/close`) && method === "POST") {
        return json({
          title: "One or more validation errors occurred.",
          status: 400,
          errors: { "": [problem] },
        }, 400);
      }
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [holding] });
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json(account);
      }
      return new Response("", { status: 404 });
    });

    fireEvent.click(await screen.findByRole("button", { name: "Close" }));

    expect(await screen.findByText(problem)).toBeInTheDocument();
    expect(screen.getByText("Open")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Close" })).toBeInTheDocument();
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("asks the user to reload on 409 and does not replay the stale rowVersion", async () => {
    const posted: string[] = [];
    let gets = 0;
    vi.spyOn(window, "confirm").mockReturnValue(true);
    renderDetail((url, method, body) => {
      if (url.endsWith(`/accounts/${accountId}/close`) && method === "POST") {
        posted.push(body ?? "");
        return new Response("", { status: 409 });
      }
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        gets += 1;
        return json({ ...account, rowVersion: gets === 1 ? "AAAA" : "BBBB" });
      }
      return new Response("", { status: 404 });
    });

    fireEvent.click(await screen.findByRole("button", { name: "Close" }));

    expect(await screen.findByText("This row changed. Reload and try again.")).toBeInTheDocument();
    await waitFor(() => {
      expect(gets).toBeGreaterThan(1);
    });
    expect(posted).toEqual([JSON.stringify({ rowVersion: "AAAA" })]);
    expect(screen.getByText("Open")).toBeInTheDocument();
  });

  it("reopens a closed account with the current rowVersion and shows Open", async () => {
    const posted: string[] = [];
    let opened = false;
    vi.spyOn(window, "confirm").mockReturnValue(true);
    const { fetchMock } = renderDetail((url, method, body) => {
      if (url.endsWith(`/accounts/${accountId}/reopen`) && method === "POST") {
        posted.push(body ?? "");
        opened = true;
        return new Response(null, { status: 204 });
      }
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json({
          ...account,
          status: opened ? "Open" : "Closed",
          isActive: opened,
        });
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByRole("button", { name: "Reopen" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Close" })).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Reopen" }));

    expect(await screen.findByText("Open")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Reopen" })).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Close" })).toBeInTheDocument();
    expect(await screen.findByRole("link", { name: "Cash in or out" })).toBeInTheDocument();
    expect(posted).toEqual([JSON.stringify({ rowVersion: "AAAA" })]);
    expect(window.confirm).toHaveBeenCalledWith("Reopen this account?");

    const post = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.method === "POST");
    expect(post?.url).toBe(`http://localhost:3000/api/accounts/${accountId}/reopen`);
    expect(post?.credentials).toBe("include");
    expect(post?.headers.get("Authorization")).toBeNull();
    expect(post?.headers.get("X-MyWealth-Request")).toBe("1");
    expect(new URL(post?.url ?? "").searchParams.has("tenantId")).toBe(false);
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("does not reopen the account when confirm is dismissed", async () => {
    vi.spyOn(window, "confirm").mockReturnValue(false);
    const { fetchMock } = renderDetail((url, method) => {
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json({ ...account, status: "Closed", isActive: false });
      }
      return new Response("", { status: 404 });
    });

    fireEvent.click(await screen.findByRole("button", { name: "Reopen" }));

    expect(screen.getByText("Closed")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Close" })).not.toBeInTheDocument();
    const posts = fetchMock.mock.calls
      .map(([input]) => input)
      .filter((input): input is Request => input instanceof Request && input.method === "POST");
    expect(posts).toEqual([]);
  });

  it("stays closed and shows a reopen rejection", async () => {
    const problem = "Cannot reopen an account while the customer is disabled. Enable the customer first.";
    vi.spyOn(window, "confirm").mockReturnValue(true);
    renderDetail((url, method) => {
      if (url.endsWith(`/accounts/${accountId}/reopen`) && method === "POST") {
        return json({
          status: 400,
          title: "User is disabled",
          detail: problem,
          code: "disabled",
          target: "user",
        }, 400);
      }
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json({ ...account, status: "Closed", isActive: false });
      }
      return new Response("", { status: 404 });
    });

    fireEvent.click(await screen.findByRole("button", { name: "Reopen" }));

    expect(await screen.findByText(problem)).toBeInTheDocument();
    expect(screen.getByText("Closed")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Reopen" })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "TransferIn" })).not.toBeInTheDocument();
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("asks the user to reload when reopen hits a stale rowVersion", async () => {
    const posted: string[] = [];
    let gets = 0;
    vi.spyOn(window, "confirm").mockReturnValue(true);
    renderDetail((url, method, body) => {
      if (url.endsWith(`/accounts/${accountId}/reopen`) && method === "POST") {
        posted.push(body ?? "");
        return new Response("", { status: 409 });
      }
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        gets += 1;
        return json({
          ...account,
          status: "Closed",
          isActive: false,
          rowVersion: gets === 1 ? "AAAA" : "BBBB",
        });
      }
      return new Response("", { status: 404 });
    });

    fireEvent.click(await screen.findByRole("button", { name: "Reopen" }));

    expect(await screen.findByText("This row changed. Reload and try again.")).toBeInTheDocument();
    await waitFor(() => {
      expect(gets).toBeGreaterThan(1);
    });
    expect(posted).toEqual([JSON.stringify({ rowVersion: "AAAA" })]);
    expect(screen.getByText("Closed")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Reopen" })).toBeInTheDocument();
  });

  it("stays on the URL and shows Not found for a missing account", async () => {
    const { router } = renderDetail(() => new Response("", { status: 404 }));

    expect(await screen.findByText("Not found")).toBeInTheDocument();
    expect(screen.queryByText("accounts list")).not.toBeInTheDocument();
    expect(screen.queryByText("Forbidden")).not.toBeInTheDocument();
    expect(router.state.location.pathname).toBe(`/accounts/${accountId}`);
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("assigns an active portfolio and opens its proposal (P14)", async () => {
    const portfolioId = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa";
    const posted: string[] = [];
    const { fetchMock } = renderDetail((url, method, body) => {
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json(custodialAccount);
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.includes("/api/portfolios?") && method === "GET") {
        return json({
          items: [
            { id: portfolioId, name: "Balanced Growth", baseCurrency: "NZD", isActive: true, lines: [], rowVersion: "AAAA", tenantId: account.tenantId, driftAbsolute: 1, driftRelative: 5, minimumTrade: 100, cashResidualPercent: 1 },
            { id: "ffffffff-ffff-ffff-ffff-ffffffffffff", name: "Retired", baseCurrency: "NZD", isActive: false, lines: [], rowVersion: "AAAA", tenantId: account.tenantId, driftAbsolute: 1, driftRelative: 5, minimumTrade: 100, cashResidualPercent: 1 },
          ],
          page: 1,
          pageSize: 100,
          totalCount: 2,
        });
      }
      if (url.endsWith(`/accounts/${accountId}/portfolio`) && method === "POST") {
        posted.push(body ?? "");
        return json({ status: "Proposed", rebalanceId: "12121212-0000-0000-0000-000000000001" });
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByRole("heading", { name: "Everyday spending" })).toBeInTheDocument();
    await openAccountTab("Settings");
    await openSelect("Portfolio");
    expect(screen.getByRole("option", { name: "Balanced Growth" })).toBeInTheDocument();
    expect(screen.queryByRole("option", { name: "Retired" })).not.toBeInTheDocument();
    await pickOption("Balanced Growth");
    fireEvent.click(screen.getByRole("button", { name: "Assign" }));

    expect(await screen.findByText("rebalance page")).toBeInTheDocument();
    expect(posted).toEqual([JSON.stringify({ portfolioId })]);
    const request = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.method === "POST" && input.url.includes("/portfolio"));
    expect(new URL(request!.url).pathname).toBe(`/api/accounts/${accountId}/portfolio`);
    expect(request?.headers.get("X-MyWealth-Request")).toBe("1");
    expect(request?.headers.get("Authorization")).toBeNull();
    expect(new URL(request!.url).searchParams.has("tenantId")).toBe(false);
  });

  it("puts the portfolio, a long field, in a row with Assign (adviser-portal-control-widths CW2, CW4)", async () => {
    renderDetail((url, method) => {
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json(custodialAccount);
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.includes("/api/portfolios?") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 100, totalCount: 0 });
      }
      return new Response("", { status: 404 });
    });

    await openAccountTab("Settings");
    const field = (await screen.findByLabelText("Portfolio")).closest("[data-slot=field]") as HTMLElement;
    expect(field).toHaveAttribute("data-width", "long");
    expect(fieldRows(document.body)).toContainEqual(["Portfolio", "Assign"]);
  });
  it("hides the portfolio dropdown and Assign until Unassign", async () => {
    const portfolioId = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa";
    let assigned = false;
    renderDetail((url, method) => {
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json(custodialAccount);
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.includes("/api/portfolios?") && method === "GET") {
        return json({
          items: [
            {
              id: portfolioId,
              name: "Balanced Growth",
              baseCurrency: "NZD",
              isActive: true,
              lines: [],
              rowVersion: "AAAA",
              tenantId: account.tenantId,
              driftAbsolute: 1,
              driftRelative: 5,
              minimumTrade: 100,
              cashResidualPercent: 1,
            },
          ],
          page: 1,
          pageSize: 100,
          totalCount: 1,
        });
      }
      if (url.endsWith(`/accounts/${accountId}/portfolio`) && method === "POST") {
        assigned = true;
        return json({ status: "NoChange", rebalanceId: "12121212-0000-0000-0000-000000000001" });
      }
      if (url.endsWith(`/accounts/${accountId}/portfolio`) && method === "DELETE") {
        assigned = false;
        return new Response(null, { status: 204 });
      }
      if (url.endsWith(`/accounts/${accountId}/portfolio`) && method === "GET") {
        return assigned
          ? json({
              accountId,
              portfolioId,
              status: "Active",
              rebalance: null,
            })
          : new Response("", { status: 404 });
      }
      return new Response("", { status: 404 });
    });

    await openAccountTab("Settings");
    await chooseOption("Portfolio", "Balanced Growth");
    fireEvent.click(screen.getByRole("button", { name: "Assign" }));
    await waitFor(() => {
      expect(screen.queryByLabelText("Portfolio")).not.toBeInTheDocument();
      expect(screen.queryByRole("button", { name: "Assign" })).not.toBeInTheDocument();
    });
    expect(screen.getByRole("button", { name: "Unassign" })).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Unassign" }));
    expect(await screen.findByLabelText("Portfolio")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Assign" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Unassign" })).not.toBeInTheDocument();
  });

  it("says there is nothing to trade when assign proposes no trade (P14)", async () => {
    const portfolioId = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa";
    renderDetail((url, method) => {
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json(custodialAccount);
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.includes("/api/portfolios?") && method === "GET") {
        return json({
          items: [{ id: portfolioId, name: "Balanced Growth", baseCurrency: "NZD", isActive: true, lines: [], rowVersion: "AAAA", tenantId: account.tenantId, driftAbsolute: 1, driftRelative: 5, minimumTrade: 100, cashResidualPercent: 1 }],
          page: 1,
          pageSize: 100,
          totalCount: 1,
        });
      }
      if (url.endsWith(`/accounts/${accountId}/portfolio`) && method === "POST") {
        return json({ status: "NoChange", rebalanceId: "12121212-0000-0000-0000-000000000001" });
      }
      return new Response("", { status: 404 });
    });

    await openAccountTab("Settings");
    expect(await screen.findByLabelText("Portfolio")).toBeInTheDocument();
    await chooseOption("Portfolio", "Balanced Growth");
    fireEvent.click(screen.getByRole("button", { name: "Assign" }));
    expect(await screen.findByText("Nothing to trade. The account is in line with its portfolio.")).toBeInTheDocument();
  });

  it("does not offer assign on External or Closed accounts (P13)", async () => {
    for (const next of [
      { ...account, type: "Bank" },
      { ...account, type: "Cash" },
      { ...account, type: "Brokerage" },
      { ...account, type: "Other" },
      { ...custodialAccount, status: "Closed" },
    ]) {
      cleanup();
      renderDetail((url, method) => {
        if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
          return json({ items: [] });
        }
        if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
          return json(next);
        }
        if (url.includes("/transactions") && method === "GET") {
          return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
        }
        return new Response("", { status: 404 });
      });

      expect(await screen.findByRole("heading", { name: "Everyday spending" })).toBeInTheDocument();
      expect(screen.queryByLabelText("Portfolio")).not.toBeInTheDocument();
      expect(screen.queryByRole("button", { name: "Assign" })).not.toBeInTheDocument();
    }
  });

  it("shows the server message when assign is rejected", async () => {
    const portfolioId = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa";
    renderDetail((url, method) => {
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json(custodialAccount);
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.includes("/api/portfolios?") && method === "GET") {
        return json({
          items: [{ id: portfolioId, name: "Balanced Growth", baseCurrency: "NZD", isActive: true, lines: [], rowVersion: "AAAA", tenantId: account.tenantId, driftAbsolute: 1, driftRelative: 5, minimumTrade: 100, cashResidualPercent: 1 }],
          page: 1,
          pageSize: 100,
          totalCount: 1,
        });
      }
      if (url.endsWith(`/accounts/${accountId}/portfolio`) && method === "POST") {
        return json({ detail: "Missing price for VTI." }, 400);
      }
      return new Response("", { status: 404 });
    });

    await openAccountTab("Settings");
    await chooseOption("Portfolio", "Balanced Growth");
    fireEvent.click(screen.getByRole("button", { name: "Assign" }));
    expect(await screen.findByText("Missing price for VTI.")).toBeInTheDocument();
  });

  it("unassigns an active portfolio and restores security actions", async () => {
    let assigned = true;
    const deleted: string[] = [];
    renderDetail((url, method) => {
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [holding] });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json(custodialAccount);
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.endsWith(`/accounts/${accountId}/portfolio`) && method === "DELETE") {
        deleted.push(url);
        assigned = false;
        return new Response(null, { status: 204 });
      }
      if (url.endsWith(`/accounts/${accountId}/portfolio`) && method === "GET") {
        return assigned
          ? json({
              accountId,
              portfolioId: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
              status: "Active",
              rebalance: null,
            })
          : new Response("", { status: 404 });
      }
      return new Response("", { status: 404 });
    });

    // D44 (withdrawals R45): cash leaves a Custodial account as a withdrawal, also while a portfolio is assigned.
    expect(await screen.findByRole("link", { name: "Withdraw" })).toBeInTheDocument();
    await openAccountTab("Holdings");
    // D69: an assigned account follows its portfolio, so no order can be placed.
    expect(await screen.findByRole("button", { name: "Place order" })).toBeDisabled();
    expect(screen.queryByRole("link", { name: "Place order" })).not.toBeInTheDocument();
    // In-kind-transfers D86: Transfer securities is disabled with the same sentence.
    expect(screen.getAllByText("This account follows a portfolio.")).toHaveLength(2);
    expect(screen.getByRole("button", { name: "Transfer securities" })).toBeDisabled();
    await openAccountTab("Settings");
    fireEvent.click(await screen.findByRole("button", { name: "Unassign" }));
    await waitFor(() => expect(screen.queryByRole("button", { name: "Unassign" })).not.toBeInTheDocument());
    expect(deleted.some((url) => url.includes(`/api/accounts/${accountId}/portfolio`))).toBe(true);
    await openAccountTab("Holdings");
    expect(await screen.findByRole("link", { name: "Place order" })).toHaveAttribute("href", `/accounts/${accountId}/order`);
  });

  it("shows a failed rebalance with its message and proposes again (P14, P17)", async () => {
    const posted: string[] = [];
    renderDetail((url, method) => {
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json(custodialAccount);
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.endsWith(`/accounts/${accountId}/rebalance`) && method === "POST") {
        posted.push(url);
        return json({ status: "Proposed", rebalanceId: "12121212-0000-0000-0000-000000000002" });
      }
      if (url.endsWith(`/accounts/${accountId}/portfolio`) && method === "GET") {
        return json({
          accountId,
          portfolioId: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
          status: "Active",
          rebalance: {
            id: "12121212-0000-0000-0000-000000000001",
            status: "Failed",
            failure: { code: "missing_price", message: "Missing price for VTI." },
            proposedAt: "2026-11-02T00:00:00+00:00",
            endedAt: "2026-11-02T00:00:00+00:00",
          },
        });
      }
      return new Response("", { status: 404 });
    });

    await openAccountTab("Settings");
    expect(await screen.findByText("Missing price for VTI.", { exact: false })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Could not be planned" })).toHaveAttribute(
      "href", "/rebalances/12121212-0000-0000-0000-000000000001");
    fireEvent.click(screen.getByRole("button", { name: "Rebalance" }));
    expect(await screen.findByText("rebalance page")).toBeInTheDocument();
    expect(posted.some((url) => url.includes(`/api/accounts/${accountId}/rebalance`))).toBe(true);
  });

  it("says when no rebalance has run", async () => {
    renderDetail((url, method) => {
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json(custodialAccount);
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.endsWith(`/accounts/${accountId}/portfolio`) && method === "GET") {
        return json({
          accountId,
          portfolioId: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
          status: "Active",
          rebalance: null,
        });
      }
      return new Response("", { status: 404 });
    });

    await openAccountTab("Settings");
    expect(await screen.findByText("No rebalance yet.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Retry" })).not.toBeInTheDocument();
  });

  it("proposes a rebalance of an assigned account after cash moves", async () => {
    const { fetchMock } = renderDetail((url, method) => {
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json(custodialAccount);
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.endsWith(`/accounts/${accountId}/rebalance`) && method === "POST") {
        return json({ status: "NoChange", rebalanceId: "12121212-0000-0000-0000-000000000001" });
      }
      if (url.endsWith(`/accounts/${accountId}/portfolio`) && method === "GET") {
        return json({
          accountId,
          portfolioId: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
          status: "Active",
          rebalance: null,
        });
      }
      return new Response("", { status: 404 });
    });

    await openAccountTab("Settings");
    expect(await screen.findByRole("button", { name: "Unassign" })).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Rebalance" }));

    const request = await vi.waitFor(() => {
      const found = fetchMock.mock.calls
        .map(([input]) => input)
        .find((input): input is Request => input instanceof Request && input.method === "POST" && input.url.includes("/rebalance"));
      expect(found).toBeDefined();
      return found!;
    });
    expect(new URL(request.url).pathname).toBe(`/api/accounts/${accountId}/rebalance`);
    expect(request.headers.get("X-MyWealth-Request")).toBe("1");
    expect(request.headers.get("Authorization")).toBeNull();
    expect(await screen.findByText("Nothing to trade. The account is in line with its portfolio.")).toBeInTheDocument();
  });

  it("shows current quantity beside the target weight", async () => {
    const portfolioId = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa";
    const otherId = "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee";
    renderDetail((url, method) => {
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [holding] });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json(custodialAccount);
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.includes("/instruments") && method === "GET") {
        return json({
          items: [
            // names-not-ids B7: FPH is disabled and not in the catalog read; the line names it.
            { id: holding.instrumentId, symbol: "DEMO", name: "Demo Fund", quoteCurrency: "NZD", isActive: true, tenantId: account.tenantId, rowVersion: "AAAA" },
          ],
          page: 1,
          pageSize: 100,
          totalCount: 1,
        });
      }
      if (url.endsWith(`/portfolios/${portfolioId}`) && method === "GET") {
        return json({
          id: portfolioId,
          name: "Balanced Growth",
          baseCurrency: "NZD",
          isActive: true,
          tenantId: account.tenantId,
          rowVersion: "AAAA",
          driftAbsolute: 1,
          driftRelative: 5,
          minimumTrade: 100,
          cashResidualPercent: 1,
          lines: [
            { instrumentId: holding.instrumentId, symbol: "DEMO", name: "Demo Fund", targetWeight: 60, sortOrder: 0 },
            { instrumentId: otherId, symbol: "FPH", name: "Fisher & Paykel Healthcare", targetWeight: 40, sortOrder: 1 },
          ],
        });
      }
      if (url.endsWith(`/accounts/${accountId}/portfolio`) && method === "GET") {
        return json({
          accountId,
          portfolioId,
          status: "Active",
          rebalance: null,
        });
      }
      return new Response("", { status: 404 });
    });

    await openAccountTab("Holdings");
    const table = await screen.findByRole("table", { name: "Holdings" });
    expect(await within(table).findByRole("columnheader", { name: "Target" })).toBeInTheDocument();
    const demo = within(table).getByText("DEMO").closest("tr");
    expect(demo).toHaveTextContent("100");
    await waitFor(() => expect(demo).toHaveTextContent("60"));
    const fisher = within(table).getByText("FPH").closest("tr");
    expect(fisher).toHaveTextContent("Fisher & Paykel Healthcare");
    expect(fisher).toHaveTextContent("—");
    expect(fisher).toHaveTextContent("40");
    // adviser-portal-page-pass PP4: the target weight is a percentage.
    expect(numericColumns(table)).toEqual(numericOnly(["Quantity", "Cost", "Target"]));
  });
});

describe("AccountDetailPage activity Reverse (adviser-portal-dashboard D27)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: `/accounts/${accountId}`,
      search: "",
      href: `http://localhost:3000/accounts/${accountId}`,
      assign: vi.fn(),
    });
  });

  function item(id: string, memo: string, source: { kind: string; id: string | null }, extra: object = {}) {
    return {
      id,
      tenantId: account.tenantId,
      type: "TransferIn",
      source,
      bookedAt: "2026-11-09T20:00:00Z",
      memo,
      reference: null,
      originalTransactionId: null,
      reversedByTransactionId: null,
      rowVersion: "AAAA",
      cash: [{ accountId, customerId, amount: 100, currency: "NZD" }],
      security: [],
      ...extra,
    };
  }

  const manualId = "71111111-1111-1111-1111-111111111111";
  const rebalanceId = "72222222-2222-2222-2222-222222222222";
  const seedId = "73333333-3333-3333-3333-333333333333";
  const reversedId = "74444444-4444-4444-4444-444444444444";
  const reversalId = "75555555-5555-5555-5555-555555555555";

  function serve(onReverse: (url: string) => Response = () => new Response("", { status: 404 })) {
    renderDetail((url, method) => {
      if (method === "POST" && url.endsWith("/reverse")) {
        return onReverse(url);
      }
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({
          items: [
            item(manualId, "manual-row", { kind: "Manual", id: null }),
            item(rebalanceId, "rebalance-row", { kind: "Rebalance", id: "12121212-1212-1212-1212-121212121212" }, {
              type: "Buy",
            }),
            item(seedId, "seed-row", { kind: "Seed", id: null }),
            item(reversedId, "reversed-row", { kind: "Manual", id: null }, { reversedByTransactionId: reversalId }),
            item(reversalId, "reversal-row", { kind: "Manual", id: null }, {
              type: "Reversal",
              originalTransactionId: reversedId,
            }),
          ],
          page: 1,
          pageSize: 20,
          totalCount: 5,
        });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json(custodialAccount);
      }
      return new Response("", { status: 404 });
    });
  }

  /** The rows of the table Activity, in the order served: the table shows no id to find a row by. */
  function row(id: string) {
    const order = [manualId, rebalanceId, seedId, reversedId, reversalId];
    const rows = within(screen.getByRole("table", { name: "Activity" })).getAllByRole("row").slice(1);
    return within(rows[order.indexOf(id)]);
  }

  it("offers Reverse on Manual rows only, never on a Rebalance, Seed, reversed or Reversal row (D27, rebalances R28)", async () => {
    serve();

    await openAccountTab("Activity");
    const table = await screen.findByRole("table", { name: "Activity" });
    expect(within(table).getAllByRole("button", { name: "Reverse" })).toHaveLength(1);
    expect(row(manualId).getByRole("button", { name: "Reverse" })).toBeInTheDocument();
    expect(row(rebalanceId).queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
    expect(row(seedId).queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
    expect(row(reversedId).queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
    expect(row(reversalId).queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
  });

  it("reverses from the activity row and shows the sentence of a 400", async () => {
    const sentence = "This transaction was written by the platform and cannot be reversed by hand.";
    const reversed: string[] = [];
    serve((url) => {
      reversed.push(url);
      return json({ status: 400, errors: { "": [sentence] } }, 400);
    });

    await openAccountTab("Activity");
    await screen.findByRole("table", { name: "Activity" });
    fireEvent.click(row(manualId).getByRole("button", { name: "Reverse" }));

    expect(await screen.findByText(sentence)).toBeInTheDocument();
    expect(reversed).toEqual([`http://localhost:3000/api/transactions/${manualId}/reverse`]);
  });

  it("links each Transaction by its type and has no column Transaction (names-not-ids B6)", async () => {
    serve();

    await openAccountTab("Activity");
    const table = await screen.findByRole("table", { name: "Activity" });
    expect(within(table).queryByRole("columnheader", { name: "Transaction" })).not.toBeInTheDocument();
    expect(row(manualId).getByRole("link", { name: "TransferIn" })).toHaveAttribute("href", `/transactions/${manualId}`);
    expect(row(rebalanceId).getByRole("link", { name: "Buy" })).toHaveAttribute("href", `/transactions/${rebalanceId}`);
    expect(row(reversalId).getByRole("link", { name: "Reversal" })).toHaveAttribute("href", `/transactions/${reversalId}`);
    for (const cell of within(table).getAllByRole("cell")) {
      expect(cell.textContent).not.toMatch(/[0-9a-f]{8}-[0-9a-f]{4}-/i);
    }
  });

  it("says Reversed. with a link to the reversal after a reverse, and writes no id (names-not-ids B6)", async () => {
    const newReversalId = "76666666-6666-6666-6666-666666666666";
    serve(() => json({ id: newReversalId }, 201));

    await openAccountTab("Activity");
    await screen.findByRole("table", { name: "Activity" });
    fireEvent.click(row(manualId).getByRole("button", { name: "Reverse" }));

    expect(await screen.findByText("Reversed.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "View the reversal" })).toHaveAttribute("href", `/transactions/${newReversalId}`);
    expect(row(manualId).queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
    expect(screen.queryByText(newReversalId)).not.toBeInTheDocument();
  });
  describe("Adjust action (D28)", () => {
    function serveAccount(served: object) {
      return (url: string, method: string) => {
        if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
          return json({ items: [] });
        }
        if (url.includes("/transactions") && method === "GET") {
          return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
        }
        if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
          return json(served);
        }
        return new Response("", { status: 404 });
      };
    }

    it("offers Adjust to a TenantAdmin on an Open Custodial account", async () => {
      renderDetail(serveAccount(custodialAccount));

      expect(await screen.findByRole("link", { name: "Adjust" })).toHaveAttribute(
        "href",
        `/accounts/${accountId}/adjust`,
      );
    });

    it.each([
      ["an Adviser on an Open Custodial account", custodialAccount, user({ role: "adviser", name: "Sam Reed" })],
      ["a TenantAdmin on an External account", account, user()],
    ])("does not offer Adjust to %s", async (_case, served, me) => {
      renderDetail(serveAccount(served), me);

      await screen.findByRole("link", { name: "Transfer" });
      expect(screen.queryByRole("link", { name: "Adjust" })).not.toBeInTheDocument();
    });

    it("does not offer Adjust on a Closed Custodial account", async () => {
      renderDetail(serveAccount({ ...custodialAccount, status: "Closed" }));

      expect(await screen.findByRole("button", { name: "Reopen" })).toBeInTheDocument();
      expect(screen.queryByRole("link", { name: "Adjust" })).not.toBeInTheDocument();
    });
  });

  describe("No Reverse on an adjustment row (adjustment-review D106)", () => {
    const adjustmentId = "76666666-6666-6666-6666-666666666666";

    function serveAdjustment(me: CurrentUser) {
      renderDetail((url, method) => {
        if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
          return json({ items: [] });
        }
        if (url.includes("/transactions") && method === "GET") {
          return json({
            items: [
              {
                id: adjustmentId,
                tenantId: account.tenantId,
                type: "Adjustment",
                source: { kind: "Manual", id: null },
                adjustment: { reason: "EntryError" },
                bookedAt: "2026-11-19T03:00:00Z",
                memo: "Fill price was wrong",
                reference: null,
                originalTransactionId: null,
                reversedByTransactionId: null,
                rowVersion: "AAAA",
                cash: [{ accountId, customerId, amount: -0.6, currency: "NZD" }],
                security: [],
              },
            ],
            page: 1,
            pageSize: 20,
            totalCount: 1,
          });
        }
        if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
          return json(custodialAccount);
        }
        return new Response("", { status: 404 });
      }, me);
    }

    it("never offers Reverse on an adjustment to a TenantAdmin", async () => {
      serveAdjustment(user());

      await openAccountTab("Activity");
      const table = await screen.findByRole("table", { name: "Activity" });
      expect(within(table).getByRole("link", { name: "Adjustment" })).toHaveAttribute("href", `/transactions/${adjustmentId}`);
      expect(within(table).queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
    });

    it("hides Reverse on an adjustment from an Adviser", async () => {
      serveAdjustment(user({ role: "adviser", name: "Sam Reed" }));

      await openAccountTab("Activity");
      const table = await screen.findByRole("table", { name: "Activity" });
      expect(within(table).getByRole("link", { name: "Adjustment" })).toHaveAttribute("href", `/transactions/${adjustmentId}`);
      expect(within(table).queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
    });
  });
});

// client-money-accounts D32: deposit reference and deposit instructions on a Custodial account.
describe("AccountDetailPage deposit instructions (client-money-accounts D32)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: `/accounts/${accountId}`,
      search: "",
      href: `http://localhost:3000/accounts/${accountId}`,
      assign: vi.fn(),
    });
  });

  const reference = "K7M3Q9PXB";
  const instructions = {
    accountId,
    currency: "USD",
    reference,
    bankName: "Simulator Bank",
    accountName: "North Advisory Ltd Client Funds Trust Account",
    accountNumber: "02-0100-0123456-00",
  };

  function detailValue(label: string) {
    const term = screen.getByText(label, { selector: "dt" });
    return term.nextElementSibling?.textContent;
  }

  function serve(item: unknown, instructionsResponse: () => Response) {
    return renderDetail((url, method) => {
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.endsWith(`/accounts/${accountId}/deposit-instructions`) && method === "GET") {
        return instructionsResponse();
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json(item);
      }
      return new Response("", { status: 404 });
    });
  }

  function instructionCalls(fetchMock: ReturnType<typeof vi.mocked<typeof fetch>>) {
    return fetchMock.mock.calls.filter(([input]) => {
      const url = typeof input === "string" ? input : input instanceof Request ? input.url : String(input);
      return url.includes("/deposit-instructions");
    });
  }

  it("shows the reference and the instructions panel on an Open Custodial account", async () => {
    serve({ ...custodialAccount, currency: "USD", depositReference: reference }, () => json(instructions));

    await screen.findByText("Deposit reference");
    expect(detailValue("Deposit reference")).toBe(reference);
    await openAccountTab("Settings");
    const panel = (await screen.findByRole("heading", { name: "Deposit instructions" })).closest("section")!;
    expect(await within(panel).findByText("Simulator Bank")).toBeInTheDocument();
    expect(within(panel).getByText("North Advisory Ltd Client Funds Trust Account")).toBeInTheDocument();
    expect(within(panel).getByText("02-0100-0123456-00")).toBeInTheDocument();
    expect(within(panel).getByText(reference)).toBeInTheDocument();
    expect(within(panel).getByText("USD")).toBeInTheDocument();
    expect(
      within(panel).getByText("Deposits are credited from the bank statement when the customer pays in with this reference."),
    ).toBeInTheDocument();
  });

  it("shows the reference but no panel and calls no route on a Closed Custodial account", async () => {
    const { fetchMock } = serve(
      { ...custodialAccount, currency: "USD", status: "Closed", isActive: false, depositReference: reference },
      () => json(instructions),
    );

    expect(await screen.findByRole("heading", { name: "Everyday spending" })).toBeInTheDocument();
    await screen.findByText("Deposit reference");
    expect(detailValue("Deposit reference")).toBe(reference);
    expect(screen.queryByRole("heading", { name: "Deposit instructions" })).not.toBeInTheDocument();
    expect(instructionCalls(fetchMock)).toHaveLength(0);
  });

  it("says to ask the platform operator when the instructions route returns 404", async () => {
    serve({ ...custodialAccount, currency: "USD", depositReference: reference }, () => new Response("", { status: 404 }));

    await openAccountTab("Settings");
    const panel = (await screen.findByRole("heading", { name: "Deposit instructions" })).closest("section")!;
    expect(
      await within(panel).findByText("No client money account in USD. Ask the platform operator to add one."),
    ).toBeInTheDocument();
  });

  it("shows neither the reference nor the panel on an External account", async () => {
    const { fetchMock } = serve({ ...account, depositReference: null }, () => json(instructions));

    expect(await screen.findByRole("heading", { name: "Everyday spending" })).toBeInTheDocument();
    await screen.findByText("Cash balance");
    expect(screen.queryByText("Deposit reference")).not.toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Deposit instructions" })).not.toBeInTheDocument();
    expect(instructionCalls(fetchMock)).toHaveLength(0);
  });
});

// withdrawals D44: cash, reserved cash, available cash, Withdraw and the open withdrawals on a Custodial account.
describe("AccountDetailPage withdrawals (withdrawals D44)", () => {
  beforeEach(() => {
    vi.stubGlobal("fetch", vi.fn());
  });

  function serve(override: Record<string, unknown>, withdrawals: unknown[] = []) {
    return (url: string, method: string) => {
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.includes("/withdrawals") && method === "GET") {
        return json({ items: withdrawals, page: 1, pageSize: 20, totalCount: withdrawals.length });
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json({ ...custodialAccount, currency: "USD", ...override });
      }
      return new Response("", { status: 404 });
    };
  }

  it("shows Cash, Reserved and Available, links Withdraw and lists the open withdrawals", async () => {
    renderDetail(serve({ cashBalance: 1000, reservedCash: 300, availableCash: 700 }, [{
      id: "77777777-0000-0000-0000-000000000001",
      accountId,
      customerId,
      nominatedBankAccount: { id: "b", bankName: "ANZ", accountName: "J Smith", accountNumber: "****8900" },
      amount: 300,
      currency: "USD",
      reference: "REF",
      memo: null,
      status: "Requested",
      requestedBy: { id: "e", name: "Ann Adviser" },
      requestedAt: "2026-11-20T04:00:00Z",
      decision: null,
      payment: null,
      payoutTransactionId: null,
      returnTransactionId: null,
      failureReason: null,
      returnReason: null,
      rowVersion: "AAAA",
    }]));

    expect(await screen.findByText("Reserved")).toBeInTheDocument();
    expect(screen.getByText("Available")).toBeInTheDocument();
    expect(screen.getByText("Available to withdraw")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Withdraw" })).toHaveAttribute("href", `/accounts/${accountId}/withdraw`);
    expect(await screen.findByText("Waiting for approval")).toBeInTheDocument();
    expect(screen.getByText("ANZ ****8900")).toBeInTheDocument();
  });

  it("hides Reserved when nothing is reserved", async () => {
    renderDetail(serve({ cashBalance: 1000, reservedCash: 0, availableCash: 1000 }));

    expect(await screen.findByText("Available")).toBeInTheDocument();
    expect(screen.queryByText("Reserved")).not.toBeInTheDocument();
    expect(screen.queryByText("Not settled")).not.toBeInTheDocument();
  });
});

describe("AccountDetailPage value over time (D109)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: `/accounts/${accountId}`,
      search: "",
      href: `http://localhost:3000/accounts/${accountId}`,
      assign: vi.fn(),
    });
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
    return urlsOf(fetchMock).filter((url) => url.includes("/valuations"));
  }

  function serve(item: unknown, days: unknown = valuations) {
    return (url: string, method: string) => {
      if (url.includes(`/accounts/${accountId}/valuations`) && method === "GET") {
        return json(days);
      }
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json(item);
      }
      return new Response("", { status: 404 });
    };
  }

  it("charts the stored valuations of the 90 days up to the valued-through date of an External account, oldest first", async () => {
    const { fetchMock } = renderDetail(serve({ ...account, valuedThrough: "2026-03-11" }));

    const section = (await screen.findByRole("heading", { name: "Value over the 90 days to 2026-03-11" })).closest("section")!;
    await waitFor(() =>
      expect(valuationUrls(fetchMock)).toEqual([
        `http://localhost:3000/api/accounts/${accountId}/valuations?from=2025-12-12&to=2026-03-11&pageSize=100`,
      ]),
    );
    const slider = await within(section).findByRole("slider");
    expect(dayTexts(slider)).toEqual([
      "2026-03-10: 42,930.09 NZD",
      "2026-03-11: 34,750.72 NZD. Some holdings were not valued on this day.",
    ]);
    expect(markerKind(section, "2026-03-11")).toBe("incomplete");
  });

  it("shows the value of the last day and the change since the first in a card, with the legend of an incomplete day (chart look CH8, CH9, CH12)", async () => {
    const complete = { ...valuations, items: valuations.items.map((item) => ({ ...item, complete: true, unvaluedCount: 0 })) };
    renderDetail(serve({ ...account, valuedThrough: "2026-03-11" }, complete));

    const section = (await screen.findByRole("heading", { name: "Value over the 90 days to 2026-03-11" })).closest("section")!;
    const card = (await within(section).findByRole("slider")).closest("[data-slot=card]")!;
    expect(card).not.toBeNull();
    expect(within(card as HTMLElement).getByText("Value on 2026-03-11")).toBeInTheDocument();
    expect(within(card as HTMLElement).getByText("34,750.72 NZD")).toBeInTheDocument();
    expect(card.querySelector("[data-slot=change-line]")).toHaveTextContent("▼ -8,179.37 NZD since 2026-03-10");
    expect(card.querySelector("[data-slot=chart-legend]")).toBeNull();
  });

  it("says that no change is shown when the last day is incomplete, and names an incomplete day in the legend (chart look CH9, CH12)", async () => {
    renderDetail(serve({ ...account, valuedThrough: "2026-03-11" }));

    const section = (await screen.findByRole("heading", { name: "Value over the 90 days to 2026-03-11" })).closest("section")!;
    await within(section).findByRole("slider");
    expect(within(section).getByText("34,750.72 NZD")).toBeInTheDocument();
    expect(section.querySelector("[data-slot=change-line]")).toHaveTextContent("No change shown: 2026-03-11 is incomplete.");
    expect(section.querySelector("[data-slot=chart-legend]")).toHaveTextContent("Some holdings were not valued on this day");
  });

  it("links each date of the figures table to the value of that day (valuation of a day VD14)", async () => {
    renderDetail(serve({ ...account, valuedThrough: "2026-03-11" }));

    const section = (await screen.findByRole("heading", { name: "Value over the 90 days to 2026-03-11" })).closest("section")!;
    await within(section).findByRole("slider");
    fireEvent.click(within(section).getByText("Show figures"));
    const figures = within(section).getByRole("table", { name: "Value over the 90 days to 2026-03-11" });

    expect(
      within(figures)
        .getAllByRole("link")
        .map((link) => [link.textContent, link.getAttribute("href")]),
    ).toEqual([
      ["2026-03-10", `/accounts/${accountId}/valuation?date=2026-03-10`],
      ["2026-03-11", `/accounts/${accountId}/valuation?date=2026-03-11`],
    ]);
  });

  it("shows no chart and sends no valuations request on an External account with no stored day (stored days SD3)", async () => {
    const { fetchMock } = renderDetail(serve({ ...account, valuedThrough: null }));

    expect(await screen.findByRole("heading", { name: "Everyday spending" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: /^Value over the/ })).not.toBeInTheDocument();
    expect(screen.queryByText(/Stored for days in the closed period/)).not.toBeInTheDocument();
    expect(valuationUrls(fetchMock)).toEqual([]);
  });

  it("charts the stored days of an External account up to its valued-through date, titled with that day (stored days SD1)", async () => {
    const { fetchMock } = renderDetail(serve({ ...account, valuedThrough: "2026-03-31" }));

    const section = (await screen.findByRole("heading", { name: "Value over the 90 days to 2026-03-31" })).closest(
      "section",
    )!;
    await waitFor(() =>
      expect(valuationUrls(fetchMock)).toEqual([
        `http://localhost:3000/api/accounts/${accountId}/valuations?from=2026-01-01&to=2026-03-31&pageSize=100`,
      ]),
    );
    expect(section).toHaveTextContent(
      "Stored for days in the closed period only, through 2026-03-31 UTC. For a later day, open Value on a day.",
    );
    expect(within(section).getByRole("link", { name: "Value on a day" })).toHaveAttribute(
      "href",
      `/accounts/${accountId}/valuation`,
    );
    const slider = await within(section).findByRole("slider");
    expect(dayTexts(slider)).toEqual([
      "2026-03-10: 42,930.09 NZD",
      "2026-03-11: 34,750.72 NZD. Some holdings were not valued on this day.",
    ]);
  });

  it("marks an incomplete stored day of an External account and links each date of its figures (stored days SD2)", async () => {
    renderDetail(serve({ ...account, valuedThrough: "2026-03-31" }));

    const section = (await screen.findByRole("heading", { name: "Value over the 90 days to 2026-03-31" })).closest(
      "section",
    )!;
    await within(section).findByRole("slider");
    expect(markerKind(section, "2026-03-11")).toBe("incomplete");
    fireEvent.click(within(section).getByText("Show figures"));
    const figures = within(section).getByRole("table", { name: "Value over the 90 days to 2026-03-31" });
    expect(
      within(figures)
        .getAllByRole("link")
        .map((link) => [link.textContent, link.getAttribute("href")]),
    ).toEqual([
      ["2026-03-10", `/accounts/${accountId}/valuation?date=2026-03-10`],
      ["2026-03-11", `/accounts/${accountId}/valuation?date=2026-03-11`],
    ]);
  });

  it("says under the sentence of an External account that it has no return, and sends no performance read (adviser-portal-performance RT18)", async () => {
    const { fetchMock } = renderDetail(serve({ ...account, valuedThrough: "2026-03-31" }));

    const section = (await screen.findByRole("heading", { name: "Value over the 90 days to 2026-03-31" })).closest(
      "section",
    )!;
    await within(section).findByRole("slider");
    const sentences = [...section.querySelectorAll("p")].map((line) => line.textContent);
    const stored = sentences.findIndex((line) => line?.startsWith("Stored for days"));
    expect(sentences[stored + 1]).toBe("No return is shown: a return is worked out for Custodial accounts only.");
    expect(urlsOf(fetchMock).filter((url) => url.includes("/performance"))).toEqual([]);
  });

  it("has no sentence about a return on an External account with no stored day (adviser-portal-performance RT18)", async () => {
    renderDetail(serve({ ...account, valuedThrough: null }));

    expect(await screen.findByRole("heading", { name: "Everyday spending" })).toBeInTheDocument();
    expect(screen.queryByText(/No return is shown/)).not.toBeInTheDocument();
  });
});

describe("AccountDetailPage value and return (adviser-portal-performance RT1–RT13)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: `/accounts/${accountId}`,
      search: "",
      href: `http://localhost:3000/accounts/${accountId}`,
      assign: vi.fn(),
    });
  });

  const reason = "Some holdings were not valued on this day.";
  const valued = { ...custodialAccount, valuedThrough: "2026-05-05" };

  /** Answers the account, its reads, and the performance read by `answer`, given the query string sent. */
  function serve(item: unknown, answer: (query: string) => Response | Promise<Response> = () => json(exampleAccountPerformance())) {
    return ((url: string, method: string) => {
      if (url.includes(`/accounts/${accountId}/performance`) && method === "GET") {
        return answer(url.split("/performance")[1]);
      }
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json(item);
      }
      return new Response("", { status: 404 });
    }) as (url: string, method: string) => Response;
  }

  function performanceUrls(fetchMock: ReturnType<typeof vi.mocked<typeof fetch>>) {
    return urlsOf(fetchMock).filter((url) => url.includes("/performance"));
  }

  async function section() {
    return (await screen.findByRole("heading", { name: "Value and return" })).closest("section")!;
  }

  async function loaded() {
    const found = await section();
    await within(found).findByRole("slider");
    return found;
  }

  const base = `http://localhost:3000/api/accounts/${accountId}/performance`;

  it("shows the section with four periods, 90 days pressed, read from valuedThrough less 89 days, and no valuations read (RT1)", async () => {
    const { fetchMock } = renderDetail(serve({ ...custodialAccount, valuedThrough: "2026-12-03" }));

    const found = await loaded();
    const buttons = ["90 days", "This year", "1 year", "Since the first day"].map((name) =>
      within(found).getByRole("button", { name }),
    );
    expect(buttons.map((button) => button.getAttribute("aria-pressed"))).toEqual(["true", "false", "false", "false"]);
    expect(performanceUrls(fetchMock)).toEqual([`${base}?from=2026-09-05`]);
    expect(urlsOf(fetchMock).filter((url) => url.includes("/valuations"))).toEqual([]);
    expect(screen.queryByRole("heading", { name: /^Value over/ })).not.toBeInTheDocument();
  });

  it("sends the from of each period and never a to (RT1)", async () => {
    const { fetchMock } = renderDetail(serve({ ...custodialAccount, valuedThrough: "2026-12-03" }));

    const found = await loaded();
    for (const name of ["This year", "1 year", "Since the first day"]) {
      fireEvent.click(within(found).getByRole("button", { name }));
      await waitFor(() => expect(within(found).getByRole("button", { name })).toHaveAttribute("aria-pressed", "true"));
    }

    await waitFor(() =>
      expect(performanceUrls(fetchMock)).toEqual([
        `${base}?from=2026-09-05`,
        `${base}?from=2026-01-01`,
        `${base}?from=2025-12-04`,
        base,
      ]),
    );
    expect(performanceUrls(fetchMock).some((url) => url.includes("to="))).toBe(false);
  });

  it("says when a Custodial account is not valued yet, with no button and no read (RT2)", async () => {
    const { fetchMock } = renderDetail(serve({ ...custodialAccount, valuedThrough: null }));

    const found = await section();
    expect(
      within(found).getByText("Not valued yet. The first value appears two days after the account was opened."),
    ).toBeInTheDocument();
    expect(within(found).queryByRole("button")).not.toBeInTheDocument();
    expect(performanceUrls(fetchMock)).toEqual([]);
  });

  it("shows Loading… in place of the two cards while a newly chosen period is read (RT2)", async () => {
    renderDetail(
      serve(valued, (query) =>
        query.includes("2026-01-01") ? new Promise<Response>(() => {}) : json(exampleAccountPerformance()),
      ),
    );

    const found = await loaded();
    fireEvent.click(within(found).getByRole("button", { name: "This year" }));

    expect(await within(found).findByText("Loading…")).toBeInTheDocument();
    expect(within(found).queryByRole("slider")).not.toBeInTheDocument();
    expect(within(found).queryByRole("heading", { name: "Return" })).not.toBeInTheDocument();
  });

  it("says when the read failed (RT2)", async () => {
    renderDetail(serve(valued, () => new Response("", { status: 500 })));

    const found = await section();
    expect(await within(found).findByText("The value and the return could not be read.")).toBeInTheDocument();
  });

  it("shows the message of a 400 under the buttons (RT2)", async () => {
    renderDetail(
      serve(valued, (query) =>
        query === ""
          ? json(
              {
                title: "One or more validation errors occurred.",
                status: 400,
                errors: { From: ["A period covers at most 3,660 days."] },
              },
              400,
            )
          : json(exampleAccountPerformance()),
      ),
    );

    const found = await loaded();
    fireEvent.click(within(found).getByRole("button", { name: "Since the first day" }));

    expect(await within(found).findByText("A period covers at most 3,660 days.")).toBeInTheDocument();
    expect(within(found).getByRole("button", { name: "90 days" })).toBeInTheDocument();
  });

  it("has a key figure of the last day and no change line (RT3)", async () => {
    renderDetail(serve(valued));

    const found = await loaded();
    const card = within(found).getByRole("slider").closest<HTMLElement>("[data-slot=card]")!;
    expect(within(card).getByText("Value on 2026-05-05")).toBeInTheDocument();
    expect(within(card).getByText("120,369.80 NZD")).toBeInTheDocument();
    expect(card.querySelector("[data-slot=change-line]")).toBeNull();
    expect(within(card).queryByText(/is incomplete\.$/)).not.toBeInTheDocument();
  });

  it("notes under the key figure that an incomplete last day is incomplete (RT3)", async () => {
    const body = exampleAccountPerformance();
    body.days[body.days.length - 1] = { ...body.days[body.days.length - 1], complete: false, status: "Incomplete" };
    renderDetail(serve(valued, () => json(body)));

    const found = await loaded();
    expect(within(found).getByText("The value of 2026-05-05 is incomplete.")).toBeInTheDocument();
  });

  it("draws the value of each day, its incomplete days, the contributed value and its ticks (RT4)", async () => {
    renderDetail(serve(valued));

    const found = await loaded();
    expect(markerKind(found, "2026-04-18")).toBe("incomplete");
    expect(markerKind(found, "2026-04-20")).toBe("incomplete");
    expect(markerKind(found, "2026-04-19")).toBeNull();
    expect(found.querySelector("[data-slot=reference]")).not.toBeNull();
    expect([...found.querySelectorAll("[data-slot=value-label]")].map((label) => label.textContent)).toEqual([
      "100K",
      "110K",
      "120K",
      "130K",
    ]);
  });

  it("marks the days with an item of effect Flow, by the sign of its amount, and none for tax or an advisory fee (RT5)", async () => {
    renderDetail(serve(valued));

    const found = await loaded();
    const marks = [...found.querySelectorAll("[data-slot=flow-mark]")].map((mark) => [
      mark.getAttribute("data-date"),
      mark.getAttribute("data-direction"),
    ]);
    expect(marks).toEqual([
      ["2026-04-03", "in"],
      ["2026-04-08", "in"],
      ["2026-04-09", "out"],
      ["2026-04-10", "in"],
      ["2026-04-20", "out"],
    ]);
  });

  it("marks a flow with no amount by the sign of its quantity (RT5)", async () => {
    const body = exampleAccountPerformance();
    body.flows = [{ ...body.flows[3], date: "2026-04-14", amount: null, quantity: -40 }];
    renderDetail(serve(valued, () => json(body)));

    const found = await loaded();
    const marks = [...found.querySelectorAll("[data-slot=flow-mark]")].map((mark) => [
      mark.getAttribute("data-date"),
      mark.getAttribute("data-direction"),
    ]);
    expect(marks).toEqual([["2026-04-14", "out"]]);
  });

  it("switches between the views Value and Return, Value on open and after a change of the period (RT6)", async () => {
    renderDetail(serve(valued));

    const found = await loaded();
    const view = within(found).getByRole("radiogroup", { name: "View" });
    expect(within(view).getByRole("radio", { name: "Value" })).toHaveAttribute("aria-checked", "true");

    fireEvent.click(within(view).getByRole("radio", { name: "Return" }));
    expect(within(found).getByRole("slider", { name: "Value and return, return" })).toBeInTheDocument();

    fireEvent.click(within(found).getByRole("button", { name: "1 year" }));
    await waitFor(() =>
      expect(within(found).getByRole("radio", { name: "Value" })).toHaveAttribute("aria-checked", "true"),
    );
    expect(await within(found).findByRole("slider", { name: "Value and return, value" })).toBeInTheDocument();
  });

  it("draws the return to date of each day with an index on the view Return, with its key figure (RT7)", async () => {
    renderDetail(serve(valued));

    const found = await loaded();
    fireEvent.click(within(found).getByRole("radio", { name: "Return" }));

    const card = within(found).getByRole("slider").closest<HTMLElement>("[data-slot=card]")!;
    expect(within(card).getByText("Return since 2026-04-03, after advisory fees")).toBeInTheDocument();
    expect(within(card).getByText("+4.39%")).toBeInTheDocument();
    expect([...found.querySelectorAll("[data-slot=value-label]")].map((label) => label.textContent)).toEqual([
      "0%",
      "+2%",
      "+4%",
      "+6%",
    ]);
    expect(found.querySelectorAll("[data-slot=flow-mark]")).toHaveLength(0);
    expect(found.querySelector("[data-slot=reference]")).toBeNull();
    expect(within(found).getByRole("slider")).toHaveAttribute("aria-valuemax", "29");
  });

  it("reads a day of the view Value with the contributed value, its money and the reason (RT8)", async () => {
    renderDetail(serve(valued));

    const found = await loaded();
    const texts = dayTexts(within(found).getByRole("slider", { name: "Value and return, value" }));
    expect(texts[0]).toBe("2026-04-03: 100,000.00 NZD. Money in 100,000.00 NZD");
    expect(texts[17]).toBe(`2026-04-20: 92,250.00 NZD. Money out 10,000.00 NZD. ${reason}`);
    expect(texts[20]).toBe("2026-04-23: 117,890.00 NZD. Money out 132.00 NZD");
    expect(texts[29]).toBe("2026-05-02: 119,866.80 NZD. Advisory fee 66.20 NZD");
    expect(texts[30]).toBe("2026-05-03: 119,866.80 NZD");

    const slider = within(found).getByRole("slider");
    fireEvent.keyDown(slider, { key: "Home" });
    for (let day = 0; day < 17; day++) {
      fireEvent.keyDown(slider, { key: "ArrowRight" });
    }
    expect([...found.querySelector("[data-slot=tooltip]")!.children].map((line) => line.textContent)).toEqual([
      "92,250.00 NZD",
      "2026-04-20",
      "Start value plus net money in 115,500.00 NZD",
      "Money out 10,000.00 NZD",
      reason,
    ]);
  });

  it("reads the money of a day whose flow could not be valued as not available (RT8)", async () => {
    const body = exampleAccountPerformance();
    body.days[5] = { ...body.days[5], moneyIn: null };
    renderDetail(serve(valued, () => json(body)));

    const found = await loaded();
    const texts = dayTexts(within(found).getByRole("slider"));
    expect(texts[5]).toBe("2026-04-08: 105,450.00 NZD. Money in or out: not available");
  });

  it("reads a day of the view Return after and before advisory fees (RT8)", async () => {
    renderDetail(serve(valued));

    const found = await loaded();
    fireEvent.click(within(found).getByRole("radio", { name: "Return" }));
    const slider = within(found).getByRole("slider", { name: "Value and return, return" });
    fireEvent.focus(slider);
    for (let day = 0; day < 3; day++) {
      fireEvent.keyDown(slider, { key: "ArrowLeft" });
    }

    expect(slider).toHaveAttribute("aria-valuetext", "2026-05-02: +3.96% after advisory fees, +4.02% before advisory fees");
    expect([...found.querySelector("[data-slot=tooltip]")!.children].map((line) => line.textContent)).toEqual([
      "+3.96%",
      "2026-05-02",
      "Before advisory fees +4.02%",
    ]);
  });

  it("shows one figures table for both views, each date a link to its day (RT9)", async () => {
    renderDetail(serve(valued));

    const found = await loaded();
    fireEvent.click(within(found).getByRole("button", { name: "Show figures" }));
    const table = within(found).getByRole("table", { name: "Value and return" });
    const rows = within(table).getAllByRole("row");
    expect([...rows[0].children].map((cell) => cell.textContent)).toEqual([
      "Date",
      "Value",
      "Start value plus net money in",
      "Money in",
      "Money out",
      "Advisory fee",
      "Return to date",
      "Note",
    ]);
    const cells = (date: string) =>
      [...rows.find((row) => row.textContent?.startsWith(date))!.children].map((cell) => cell.textContent);
    expect(cells("2026-04-10")).toEqual(["2026-04-10", "126,550.00", "125,500.00", "25,500.00", "", "", "+1.04%", ""]);
    expect(cells("2026-04-20")).toEqual(["2026-04-20", "92,250.00", "115,500.00", "", "10,000.00", "", "—", reason]);
    expect(cells("2026-04-21")).toEqual(["2026-04-21", "117,478.00", "115,500.00", "", "", "", "+1.77%", "Across 4 days"]);
    expect(cells("2026-05-02")).toEqual(["2026-05-02", "119,866.80", "115,368.00", "", "", "66.20", "+3.96%", ""]);
    expect(within(table).getByRole("link", { name: "2026-04-10" })).toHaveAttribute(
      "href",
      `/accounts/${accountId}/valuation?date=2026-04-10`,
    );
    expect(numericColumns(table)).toEqual(
      numericOnly(["Value", "Start value plus net money in", "Money in", "Money out", "Advisory fee", "Return to date"]),
    );
  });

  it("names the value, the reference line, the flow marks and an incomplete day in the legend (RT9)", async () => {
    renderDetail(serve(valued));

    const found = await loaded();
    expect([...found.querySelectorAll("[data-slot=legend-item]")].map((item) => item.textContent)).toEqual([
      "Value",
      "Start value plus net money in",
      "Money in",
      "Money out",
      "Incomplete day",
    ]);
  });

  /** The Return card: its heading's card. */
  async function returnCard() {
    const found = await loaded();
    return within(found).getByRole("heading", { name: "Return" }).closest<HTMLElement>("[data-slot=card]")!;
  }

  it("shows the period and the four returns after and before advisory fees, with no row a year (RT10)", async () => {
    renderDetail(serve(valued));

    const card = await returnCard();
    expect(within(card).getByText("2026-04-03 to 2026-05-05, 33 days")).toBeInTheDocument();
    const rows = within(within(card).getByRole("table")).getAllByRole("row");
    expect(rows.map((row) => [...row.children].map((cell) => cell.textContent))).toEqual([
      ["", "After advisory fees", "Before advisory fees"],
      ["Time-weighted return", "+4.39%", "+4.45%"],
      ["Money-weighted return", "+4.32%", "+4.38%"],
    ]);
  });

  it("lets the headers and the names of the returns table wrap, so that both columns fit the card (RT10)", async () => {
    // In a browser at 1,440 px the card is a third of the section, and the column Before advisory fees was cut off.
    renderDetail(serve(valued));

    const card = await returnCard();
    const rows = within(within(card).getByRole("table")).getAllByRole("row");
    for (const header of [...rows[0].children]) {
      expect(header).toHaveClass("whitespace-normal");
    }
    for (const row of rows.slice(1)) {
      expect(row.children[0]).toHaveClass("whitespace-normal");
    }
  });

  it("adds the row a year under each return of a period above 365 days (RT10)", async () => {
    const body = exampleAccountPerformance();
    body.dayCount = 400;
    body.timeWeighted!.net.annualisedPercent = 3.9876;
    body.timeWeighted!.gross.annualisedPercent = 4.1;
    body.moneyWeighted!.net.annualisedPercent = 3.5;
    body.moneyWeighted!.gross.annualisedPercent = -0.405;
    renderDetail(serve(valued, () => json(body)));

    const card = await returnCard();
    const rows = within(within(card).getByRole("table")).getAllByRole("row");
    expect(rows.map((row) => [...row.children].map((cell) => cell.textContent))).toEqual([
      ["", "After advisory fees", "Before advisory fees"],
      ["Time-weighted return", "+4.39%", "+4.45%"],
      ["a year", "+3.99%", "+4.10%"],
      ["Money-weighted return", "+4.32%", "+4.38%"],
      ["a year", "+3.50%", "-0.41%"],
    ]);
  });

  it("lists the amounts in two groups, then the notes with the currency of the account (RT11)", async () => {
    renderDetail(serve(valued));

    const card = await returnCard();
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
      ["Gain before advisory fees", "5,068.00 NZD"],
    ]);
    expect(card.querySelectorAll("[data-slot=amounts]")).toHaveLength(2);
    expect(within(card).getByText("In NZD, the currency of the account.")).toBeInTheDocument();
    expect(
      within(card).getByText(
        "After the costs of buying and selling, and before the Customer's own tax. Income counts when it is paid and an advisory fee when it is collected.",
      ),
    ).toBeInTheDocument();
    expect(within(card).queryByText(/was earned on days on which nothing was invested/)).not.toBeInTheDocument();
  });

  it("names no day of the value at the start when the period starts on the first day, and says what was earned with nothing invested (RT11)", async () => {
    const body = exampleAccountPerformance();
    body.from = "2026-04-01";
    body.timeWeighted!.unlinkedGain = 12.4;
    renderDetail(serve(valued, () => json(body)));

    const card = await returnCard();
    expect(card.querySelector("[data-slot=amount] dt")).toHaveTextContent(/^Value at the start$/);
    expect(
      within(card).getByText("12.40 NZD was earned on days on which nothing was invested. It is in the gain and in no time-weighted return."),
    ).toBeInTheDocument();
  });

  it("says that the return is approximate, with the days it bridged (RT12)", async () => {
    renderDetail(serve(valued));

    const card = await returnCard();
    expect(
      within(card).getByText(
        "Approximate: 3 days could not be used as a value. The time-weighted return across them is worked out in one step.",
      ),
    ).toBeInTheDocument();
  });

  it("writes one bridged day as 1 day (RT12)", async () => {
    const body = exampleAccountPerformance();
    body.timeWeighted!.bridgedDays = 1;
    renderDetail(serve(valued, () => json(body)));

    const card = await returnCard();
    expect(within(card).getByText(/^Approximate: 1 day could not be used as a value\./)).toBeInTheDocument();
  });

  it("shows a period with no return: Not available, the sentence of its status once, and the view Value with no reference line (RT12)", async () => {
    renderDetail(serve(valued, () => json(openingIncompletePerformance())));

    const found = await loaded();
    const card = within(found).getByRole("heading", { name: "Return" }).closest<HTMLElement>("[data-slot=card]")!;
    const rows = within(within(card).getByRole("table")).getAllByRole("row");
    expect(rows.slice(1).map((row) => [...row.children].map((cell) => cell.textContent))).toEqual([
      ["Time-weighted return", "Not available", "Not available"],
      ["Money-weighted return", "Not available", "Not available"],
    ]);
    expect(
      within(card).getAllByText("No return is given: the value of 2026-04-20, the day before the period, is incomplete."),
    ).toHaveLength(1);
    expect(card.querySelector("[data-slot=amount]")).toHaveTextContent("Value at the start (2026-04-20)Not available");
    expect(within(found).queryByRole("radiogroup", { name: "View" })).not.toBeInTheDocument();
    expect(found.querySelector("[data-slot=reference]")).toBeNull();
    expect(within(found).getByRole("slider", { name: "Value and return, value" })).toBeInTheDocument();
  });

  it.each([
    ["ClosingIncomplete", "No return is given: the value of 2026-05-05, the last day of the period, is incomplete."],
    ["FlowNotValued", "No return is given: a payment in or out could not be valued. The figures of the chart show its day as not available."],
    ["NoCapital", "No return is given: nothing was invested in this period."],
  ] as const)("gives the sentence of %s (RT12)", async (status, sentence) => {
    const body = exampleAccountPerformance();
    const none = { returnPercent: null, annualisedPercent: null };
    body.timeWeighted = { ...body.timeWeighted!, status, net: none, gross: none };
    body.moneyWeighted = { net: { status, ...none }, gross: { status, ...none } };
    renderDetail(serve(valued, () => json(body)));

    const card = await returnCard();
    expect(within(card).getAllByText(sentence)).toHaveLength(1);
  });

  it("gives the sentence of a money-weighted return with no solution, and keeps the time-weighted figures (RT12)", async () => {
    const body = exampleAccountPerformance();
    const none = { status: "NoSolution" as const, returnPercent: null, annualisedPercent: null };
    body.moneyWeighted = { net: none, gross: none };
    renderDetail(serve(valued, () => json(body)));

    const card = await returnCard();
    expect(within(card).getAllByText("No money-weighted return is given: no rate fits the payments of this period.")).toHaveLength(1);
    const rows = within(within(card).getByRole("table")).getAllByRole("row");
    expect(rows.slice(1).map((row) => [...row.children].map((cell) => cell.textContent))).toEqual([
      ["Time-weighted return", "+4.39%", "+4.45%"],
      ["Money-weighted return", "Not available", "Not available"],
    ]);
    expect(within(await section()).getByRole("radiogroup", { name: "View" })).toBeInTheDocument();
  });
});

describe("AccountDetailPage tab Valuation (valuation of a day VD1; page structure PS9, PS14)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: `/accounts/${accountId}`,
      search: "",
      href: `http://localhost:3000/accounts/${accountId}`,
      assign: vi.fn(),
    });
  });

  function serve(item: unknown) {
    return (url: string, method: string) => {
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [holding] });
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json(item);
      }
      return new Response("", { status: 404 });
    };
  }

  const closure = {
    id: "ffffffff-ffff-ffff-ffff-ffffffffffff",
    status: "InProgress",
    payoutAmount: 0,
    withdrawalId: null,
    requestedAt: "2026-03-10T01:00:00Z",
    completedAt: null,
  };

  it.each([
    ["an Open External account", { ...account }],
    ["an Open Custodial account", { ...custodialAccount, valuedThrough: null }],
    ["a closing account", { ...custodialAccount, valuedThrough: null, closure }],
    ["a Closed account", { ...account, status: "Closed", isActive: false }],
  ])("has the tab Valuation on %s", async (_case, item) => {
    renderDetail(serve(item));

    const tabs = await screen.findByRole("navigation", { name: "Account pages" });
    expect(within(tabs).getByRole("link", { name: "Valuation" })).toHaveAttribute("href", `/accounts/${accountId}/valuation`);
  });

  it("shows the tab to an Adviser", async () => {
    renderDetail(serve({ ...account }), user({ role: "adviser", name: "Sam Reed" }));

    const tabs = await screen.findByRole("navigation", { name: "Account pages" });
    expect(within(tabs).getByRole("link", { name: "Valuation" })).toBeInTheDocument();
  });
});

describe("AccountDetailPage activity Booked at (adviser-portal-outside-date OD1–OD3)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  function serve(items: unknown[]) {
    renderDetail((url, method) => {
      if (url.endsWith(`/accounts/${accountId}/holdings`) && method === "GET") {
        return json({ items: [] });
      }
      if (url.includes("/transactions") && method === "GET") {
        return json({ items, page: 1, pageSize: 20, totalCount: items.length });
      }
      if (url.endsWith(`/accounts/${accountId}`) && method === "GET") {
        return json(custodialAccount);
      }
      return new Response("", { status: 404 });
    });
  }

  async function bookedAtCells() {
    const table = await screen.findByRole("table", { name: "Activity" });
    return within(table).getAllByRole("row").slice(1).map((row) => within(row).getAllByRole("cell")[1]);
  }

  it("shows the outside date with UTC and the end of that day in local time, in the order of the server (OD1, OD3)", async () => {
    serve(bookedAtExamples);

    await openAccountTab("Activity");
    const cells = await bookedAtCells();
    expect(cells.map((cell) => cell.textContent)).toEqual([
      "2026-12-08 10:00",
      "2026-12-08 12:50",
      "2026-12-07 UTCEnd of the value date, 2026-12-08 13:00",
      "2026-12-07 UTCEnd of the trade date, 2026-12-08 13:00",
      "2026-12-07 UTCEnd of the settlement date, 2026-12-08 13:00",
      "2026-12-08 13:05",
      "2026-12-09 15:00",
    ]);
    expect(within(cells[3]).getByText("End of the trade date, 2026-12-08 13:00")).toHaveClass("text-muted-foreground", "text-xs");
  });

  it("shows bookedAt in local time for a Reversal and a Transaction with none of the four details, and keeps Reverse (OD2, OD3)", async () => {
    serve([reversalOfDepositOnOutsideDate, handEntryAtDayEnd]);

    await openAccountTab("Activity");
    const cells = await bookedAtCells();
    expect(cells.map((cell) => cell.textContent)).toEqual(["2026-12-08 12:59", "2026-12-08 12:59"]);
    const row = within(within(screen.getByRole("table", { name: "Activity" })).getAllByRole("row")[2]);
    expect(row.getByRole("button", { name: "Reverse" })).toBeInTheDocument();
  });
});
