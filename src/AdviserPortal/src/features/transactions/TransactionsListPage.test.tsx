import { configureStore } from "@reduxjs/toolkit";
import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { Provider } from "react-redux";
import { createMemoryRouter, RouterProvider } from "react-router";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { sessionSlice, setCurrentUser, type CurrentUser } from "@/features/session/sessionSlice";
import { TransactionsListPage } from "@/features/transactions/TransactionsListPage";
import { api } from "@/shared/api/api";
import {
  bookedAtExamples,
  depositOnOutsideDate,
  handEntryAtDayEnd,
  payoutOnOutsideDate,
  reversalOfDepositOnOutsideDate,
} from "@/test/outsideDate";
import { filterBar } from "@/test/fieldWidths";

const transactionId = "dddddddd-dddd-dddd-dddd-dddddddddddd";
const accountId = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";
const customerId = "cccccccccccccccc-cccc-cccc-cccc-cccccccccccc";

const transaction = {
  id: transactionId,
  tenantId: "22222222-2222-2222-2222-222222222222",
  type: "Buy",
  source: { kind: "Manual", id: null },
  cash: [{ accountId, accountName: "Ned brokerage", customerId, customerName: "Ned North", amount: -1250, currency: "NZD" }],
  bookedAt: "2026-10-10T21:00:00Z",
  memo: "Parcel",
  reference: null,
  originalTransactionId: null,
  reversedByTransactionId: null,
  rowVersion: "AAAA",
  security: [
    {
      accountId,
      accountName: "Ned brokerage",
      customerId,
      customerName: "Ned North",
      instrumentId: "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee",
      symbol: "BBB",
      instrumentName: "BBB Holdings",
      quantity: 50,
      cost: 750,
      costCurrency: "USD",
    },
  ],
};

function user(overrides: Partial<CurrentUser> = {}): CurrentUser {
  return {
    id: "11111111-1111-1111-1111-111111111111",
    name: "Pat Admin",
    email: "pat@north.example",
    role: "tenantAdmin",
    status: "active",
    tenantId: transaction.tenantId,
    tenantCode: "north-advisory",
    adviserId: null,
    rowVersion: "AAAA",
    ...overrides,
  };
}

function requestedUrls(fetchMock: ReturnType<typeof vi.mocked<typeof fetch>>) {
  return fetchMock.mock.calls.map(([input]) => {
    if (typeof input === "string") {
      return input;
    }
    if (input instanceof Request) {
      return input.url;
    }
    return String(input);
  });
}

const currencyCatalog = [
  { code: "NZD", name: "New Zealand dollar", decimalPlaces: 2, isActive: true },
  { code: "USD", name: "US dollar", decimalPlaces: 2, isActive: true },
];

function currenciesAnswer(input: RequestInfo | URL) {
  const url = typeof input === "string" ? input : input instanceof Request ? input.url : String(input);
  return url.includes("/currencies")
    ? new Response(JSON.stringify(currencyCatalog), { status: 200, headers: { "Content-Type": "application/json" } })
    : undefined;
}

function renderList(me: CurrentUser, path = "/transactions", status = 200, items: unknown[] = [transaction]) {
  const store = configureStore({
    reducer: {
      session: sessionSlice.reducer,
      [api.reducerPath]: api.reducer,
    },
    middleware: (getDefault) => getDefault().concat(api.middleware),
  });
  store.dispatch(setCurrentUser(me));

  const fetchMock = vi.mocked(fetch);
  fetchMock.mockImplementation(async (input) =>
    currenciesAnswer(input) ??
    new Response(
      status === 200
        ? JSON.stringify({ items, page: 1, pageSize: 20, totalCount: items.length })
        : "",
      {
        status,
        headers: status === 200 ? { "Content-Type": "application/json" } : undefined,
      },
    ),
  );

  const router = createMemoryRouter(
    [
      { path: "/transactions", element: <TransactionsListPage /> },
      { path: "/forbidden", element: <h1>Forbidden</h1> },
    ],
    { initialEntries: [path] },
  );

  render(
    <Provider store={store}>
      <RouterProvider router={router} />
    </Provider>,
  );

  return { fetchMock, router };
}

describe("TransactionsListPage", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: "/transactions",
      search: "",
      href: "http://localhost:3000/transactions",
      assign: vi.fn(),
    });
  });

  it("lists activity from GET /transactions without tenantId", async () => {
    const { fetchMock } = renderList(user());

    expect(await screen.findByText("Buy")).toBeInTheDocument();
    expect(screen.getByText("2026-10-11 10:00")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Ned brokerage" })).toHaveAttribute("href", `/accounts/${accountId}`);
    expect(screen.getByRole("link", { name: "Ned North" })).toHaveAttribute("href", `/customers/${customerId}`);
    expect(await screen.findByText("-1,250.00 NZD")).toBeInTheDocument();
    expect(screen.getByText("BBB 50 750.00 USD")).toBeInTheDocument();
    expect(screen.getByText("Parcel")).toBeInTheDocument();
    expect(screen.getByText("1 / 1")).toBeInTheDocument();
    expect(document.querySelector('input[type="password"]')).toBeNull();

    const request = fetchMock.mock.calls[0][0] as Request;
    const url = new URL(request.url);
    expect(url.origin + url.pathname).toBe("http://localhost:3000/api/transactions");
    expect(url.searchParams.get("page")).toBe("1");
    expect(url.searchParams.get("pageSize")).toBe("20");
    expect(url.searchParams.has("tenantId")).toBe(false);
    expect(url.searchParams.has("accountId")).toBe(false);
    expect(url.searchParams.has("customerId")).toBe(false);
    expect(request.method).toBe("GET");
    expect(request.headers.get("Authorization")).toBeNull();
    expect(request.credentials).toBe("include");
    expect(requestedUrls(fetchMock).some((item) => item.includes("/connect/"))).toBe(false);
  });

  it("names every visible leg account and its Customer on a transaction with two legs, and writes no id (names-not-ids B4)", async () => {
    const otherAccountId = "abababab-abab-abab-abab-abababababab";
    const otherCustomerId = "cdcdcdcd-cdcd-cdcd-cdcd-cdcdcdcdcdcd";
    const store = configureStore({
      reducer: {
        session: sessionSlice.reducer,
        [api.reducerPath]: api.reducer,
      },
      middleware: (getDefault) => getDefault().concat(api.middleware),
    });
    store.dispatch(setCurrentUser(user()));
    vi.mocked(fetch).mockImplementation(async (input) =>
      currenciesAnswer(input) ??
      new Response(
        JSON.stringify({
          items: [
            {
              ...transaction,
              type: "TransferOut",
              cash: [
                { accountId, accountName: "Ned brokerage", customerId, customerName: "Ned North", amount: -50, currency: "NZD" },
                {
                  accountId: otherAccountId,
                  accountName: "Nora savings",
                  customerId: otherCustomerId,
                  customerName: "Nora North",
                  amount: 50,
                  currency: "NZD",
                },
              ],
              security: [],
            },
          ],
          page: 1,
          pageSize: 20,
          totalCount: 1,
        }),
        { status: 200, headers: { "Content-Type": "application/json" } },
      ),
    );
    const router = createMemoryRouter(
      [{ path: "/transactions", element: <TransactionsListPage /> }],
      { initialEntries: ["/transactions"] },
    );
    render(
      <Provider store={store}>
        <RouterProvider router={router} />
      </Provider>,
    );

    expect(await screen.findByText("TransferOut")).toBeInTheDocument();
    const row = within(screen.getByText("TransferOut").closest("tr") as HTMLElement);
    expect(row.getByRole("link", { name: "Ned brokerage" })).toHaveAttribute("href", `/accounts/${accountId}`);
    expect(row.getByRole("link", { name: "Nora savings" })).toHaveAttribute("href", `/accounts/${otherAccountId}`);
    expect(row.getByRole("link", { name: "Ned North" })).toHaveAttribute("href", `/customers/${customerId}`);
    expect(row.getByRole("link", { name: "Nora North" })).toHaveAttribute("href", `/customers/${otherCustomerId}`);
    expect(await screen.findByText("-50.00 NZD, 50.00 NZD")).toBeInTheDocument();
    for (const cell of screen.getAllByRole("cell")) {
      expect(cell.textContent).not.toMatch(/[0-9a-f]{8}-[0-9a-f]{4}-/i);
    }
  });

  it("has Account and Customer, which take an id, long in the filter bar (adviser-portal-control-widths CW3)", async () => {
    renderList(user());

    await screen.findByLabelText("Account");
    expect(filterBar(document.body)).toEqual({ wrapped: [], notStandard: { Account: "long", Customer: "long" } });
  });
  it("uses the same unscoped list for an Adviser", async () => {
    const { fetchMock } = renderList(user({ role: "adviser", name: "Sam Reed" }));

    expect(await screen.findByText("Buy")).toBeInTheDocument();
    const url = new URL((fetchMock.mock.calls[0][0] as Request).url);
    expect(url.pathname).toBe("/api/transactions");
    expect(url.searchParams.has("tenantId")).toBe(false);
  });

  it("forwards accountId and customerId from the URL and resets page when a filter changes", async () => {
    const { fetchMock, router } = renderList(
      user(),
      `/transactions?accountId=${accountId}&customerId=${customerId}&page=2`,
    );

    expect(await screen.findByText("Buy")).toBeInTheDocument();
    expect(screen.getByLabelText("Account")).toHaveValue(accountId);
    expect(screen.getByLabelText("Customer")).toHaveValue(customerId);

    const first = new URL((fetchMock.mock.calls[0][0] as Request).url);
    expect(first.pathname).toBe("/api/transactions");
    expect(first.searchParams.get("accountId")).toBe(accountId);
    expect(first.searchParams.get("customerId")).toBe(customerId);
    expect(first.searchParams.get("page")).toBe("2");
    expect(first.searchParams.get("pageSize")).toBe("20");
    expect(first.searchParams.has("tenantId")).toBe(false);

    const nextAccount = "ffffffff-ffff-ffff-ffff-ffffffffffff";
    fireEvent.change(screen.getByLabelText("Account"), { target: { value: nextAccount } });

    await waitFor(() => {
      expect(router.state.location.pathname).toBe("/transactions");
      expect(router.state.location.search).toContain(`accountId=${nextAccount}`);
      expect(router.state.location.search).toContain("page=1");
      expect(router.state.location.search).toContain(`customerId=${customerId}`);
    });

    const refetched = requestedUrls(fetchMock)
      .map((item) => new URL(item))
      .find((url) => url.searchParams.get("accountId") === nextAccount);
    expect(refetched?.pathname).toBe("/api/transactions");
    expect(refetched?.searchParams.get("page")).toBe("1");
    expect(refetched?.searchParams.get("customerId")).toBe(customerId);
    expect(refetched?.searchParams.has("tenantId")).toBe(false);
  });

  it("offers Reverse on a posted Buy and not on a reversal", async () => {
    const reversalId = "99999999-9999-9999-9999-999999999999";
    const store = configureStore({
      reducer: {
        session: sessionSlice.reducer,
        [api.reducerPath]: api.reducer,
      },
      middleware: (getDefault) => getDefault().concat(api.middleware),
    });
    store.dispatch(setCurrentUser(user()));
    vi.mocked(fetch).mockImplementation(async (input) =>
      currenciesAnswer(input) ??
      new Response(
        JSON.stringify({
          items: [
            transaction,
            {
              ...transaction,
              id: reversalId,
              type: "Reversal",
              originalTransactionId: transactionId,
              reversedByTransactionId: null,
            },
            {
              ...transaction,
              id: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
              type: "Buy",
              originalTransactionId: null,
              reversedByTransactionId: reversalId,
            },
          ],
          page: 1,
          pageSize: 20,
          totalCount: 3,
        }),
        { status: 200, headers: { "Content-Type": "application/json" } },
      ),
    );

    const router = createMemoryRouter(
      [{ path: "/transactions", element: <TransactionsListPage /> }],
      { initialEntries: ["/transactions"] },
    );
    render(
      <Provider store={store}>
        <RouterProvider router={router} />
      </Provider>,
    );

    expect(await screen.findByRole("button", { name: "Reverse" })).toBeInTheDocument();
    expect(screen.getAllByRole("button", { name: "Reverse" })).toHaveLength(1);
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("offers Reverse only on a hand-reversible source (D27)", async () => {
    renderList(user(), "/transactions", 200, [
      { ...transaction, id: "a1111111-1111-1111-1111-111111111111", memo: "manual-row" },
      {
        ...transaction,
        id: "a2222222-2222-2222-2222-222222222222",
        memo: "rebalance-row",
        source: { kind: "Rebalance", id: "12121212-1212-1212-1212-121212121212" },
      },
      {
        ...transaction,
        id: "a3333333-3333-3333-3333-333333333333",
        memo: "seed-row",
        source: { kind: "Seed", id: null },
      },
    ]);

    const row = async (memo: string) => within((await screen.findByText(memo)).closest("tr") as HTMLElement);
    expect((await row("manual-row")).getByRole("button", { name: "Reverse" })).toBeInTheDocument();
    // Rebalances R28: Manual is the only hand-reversible source.
    expect((await row("rebalance-row")).queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
    expect((await row("seed-row")).queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
  });

  it.each([
    ["tenantAdmin", false],
    ["adviser", false],
  ])("shows an adjustment as Adjustment and never offers its Reverse, to a %s: %s (D30, adjustment-review D106)", async (role, offered) => {
    renderList(user({ role }), "/transactions", 200, [
      {
        ...transaction,
        type: "Adjustment",
        memo: "adjustment-row",
        security: [],
        adjustment: { reason: "EntryError" },
      },
    ]);

    const row = within((await screen.findByText("adjustment-row")).closest("tr") as HTMLElement);
    expect(row.getByRole("link", { name: "Adjustment" })).toBeInTheDocument();
    if (offered) {
      expect(row.getByRole("button", { name: "Reverse" })).toBeInTheDocument();
    } else {
      expect(row.queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
    }
  });

  it("stays on /transactions when the filtered list is not found", async () => {
    const { router } = renderList(user(), `/transactions?accountId=${accountId}`, 404);

    expect(await screen.findByText("Not found")).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Transactions" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
    expect(router.state.location.pathname).toBe("/transactions");
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("labels a Fee leg in the Cash column (adviser-portal-fees F13)", async () => {
    renderList(user(), "/transactions", 200, [
      {
        ...transaction,
        cash: [
          { accountId, customerId, role: "Principal", amount: -1250, currency: "NZD", fee: null },
          {
            accountId,
            customerId,
            role: "Fee",
            amount: -10,
            currency: "NZD",
            fee: { kind: "Brokerage", scheduleId: transactionId, basisAmount: 1250, amount: 10, currency: "NZD" },
          },
        ],
      },
    ]);

    expect(await screen.findByText("-1,250.00 NZD, fee -10.00 NZD")).toBeInTheDocument();
  });
});

describe("TransactionsListPage Booked at (adviser-portal-outside-date OD1–OD3)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: "/transactions",
      search: "",
      href: "http://localhost:3000/transactions",
      assign: vi.fn(),
    });
  });

  /** The "Booked at" cell of each body row, in the order shown. */
  async function bookedAtCells(count: number) {
    await waitFor(() => expect(screen.getAllByRole("row")).toHaveLength(count + 1));
    return screen.getAllByRole("row").slice(1).map((row) => within(row).getAllByRole("cell")[1]);
  }

  function lines(cell: HTMLElement) {
    return Array.from(cell.querySelectorAll("p, span")).map((node) => node.textContent);
  }

  it("shows the outside date with UTC and the end of that day in local time, in the order of the server (OD1, OD3)", async () => {
    renderList(user(), "/transactions", 200, bookedAtExamples);

    const cells = await bookedAtCells(bookedAtExamples.length);
    expect(cells.map((cell) => cell.textContent)).toEqual([
      "2026-12-08 10:00",
      "2026-12-08 12:50",
      "2026-12-07 UTCEnd of the value date, 2026-12-08 13:00",
      "2026-12-07 UTCEnd of the trade date, 2026-12-08 13:00",
      "2026-12-07 UTCEnd of the settlement date, 2026-12-08 13:00",
      "2026-12-08 13:05",
      "2026-12-09 15:00",
    ]);
    expect(lines(cells[2])).toEqual(["2026-12-07 UTC", "End of the value date, 2026-12-08 13:00"]);
    expect(within(cells[2]).getByText("End of the value date, 2026-12-08 13:00")).toHaveClass("text-muted-foreground", "text-xs");
  });

  it("shows a payout booked on its value date with the value date (OD1)", async () => {
    renderList(user(), "/transactions", 200, [payoutOnOutsideDate]);

    const [cell] = await bookedAtCells(1);
    expect(lines(cell)).toEqual(["2026-12-07 UTC", "End of the value date, 2026-12-08 13:00"]);
  });

  it("shows bookedAt in local time for a Reversal and a Transaction with none of the four details, and keeps Reverse (OD2, OD3)", async () => {
    renderList(user(), "/transactions", 200, [
      { ...depositOnOutsideDate, reversedByTransactionId: reversalOfDepositOnOutsideDate.id },
      reversalOfDepositOnOutsideDate,
      handEntryAtDayEnd,
    ]);

    const cells = await bookedAtCells(3);
    expect(cells.map((cell) => cell.textContent)).toEqual([
      "2026-12-07 UTCEnd of the value date, 2026-12-08 13:00",
      "2026-12-08 12:59",
      "2026-12-08 12:59",
    ]);
    const rows = screen.getAllByRole("row").slice(1);
    expect(within(rows[2]).getByRole("button", { name: "Reverse" })).toBeInTheDocument();
    expect(within(rows[1]).queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
  });
});
