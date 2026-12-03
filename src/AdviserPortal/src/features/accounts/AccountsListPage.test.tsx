import { configureStore } from "@reduxjs/toolkit";
import { act, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { Provider } from "react-redux";
import { createMemoryRouter, RouterProvider } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { AccountsListPage } from "@/features/accounts/AccountsListPage";
import { sessionSlice, setCurrentUser, type CurrentUser } from "@/features/session/sessionSlice";
import { api } from "@/shared/api/api";
import { chooseOption, openSelect, pickOption } from "@/test/chooseOption";
import { adviser, currencies, feeUser, json, renderFees, requestsTo, stubBrowser, type Handler } from "@/test/fees";
import { filterBar } from "@/test/fieldWidths";

const accountId = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";
const customerId = "cccccccccccccccc-cccc-cccc-cccc-cccccccccccc";

const account = {
  id: accountId,
  tenantId: "22222222-2222-2222-2222-222222222222",
  customerId,
  customerName: "Jack Harris",
  name: "Everyday spending",
  type: "Bank",
  custodyMode: "External",
  currency: "NZD",
  status: "Open",
  isActive: true,
  cashBalance: 1250.5,
  rowVersion: "AAAA",
};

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

function renderList(me: CurrentUser) {
  const store = configureStore({
    reducer: {
      session: sessionSlice.reducer,
      [api.reducerPath]: api.reducer,
    },
    middleware: (getDefault) => getDefault().concat(api.middleware),
  });
  store.dispatch(setCurrentUser(me));

  const fetchMock = vi.mocked(fetch);
  fetchMock.mockImplementation(async (input) => {
    const url = input instanceof Request ? input.url : String(input);
    return url.includes("/currencies")
      ? json(currencies)
      : json({ items: [account], page: 1, pageSize: 20, totalCount: 1 });
  });

  const router = createMemoryRouter(
    [
      { path: "/accounts", element: <AccountsListPage /> },
      { path: "/accounts/:id", element: <p>account detail</p> },
    ],
    { initialEntries: ["/accounts"] },
  );

  render(
    <Provider store={store}>
      <RouterProvider router={router} />
    </Provider>,
  );

  return { fetchMock };
}

describe("AccountsListPage", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: "/accounts",
      search: "",
      href: "http://localhost:3000/accounts",
      assign: vi.fn(),
    });
  });

  it("lists cash balances from GET /accounts without tenantId", async () => {
    const { fetchMock } = renderList(user());

    expect(await screen.findByRole("link", { name: "Everyday spending" })).toHaveAttribute(
      "href",
      `/accounts/${accountId}`,
    );
    expect(await screen.findByText("1,250.50")).toBeInTheDocument();
    expect(screen.getByText("Bank")).toBeInTheDocument();
    expect(screen.getByRole("columnheader", { name: "Custody" })).toBeInTheDocument();
    expect(screen.getByRole("cell", { name: "External" })).toBeInTheDocument();
    expect(screen.getByText("NZD")).toBeInTheDocument();
    expect(screen.getByRole("cell", { name: "Open" })).toBeInTheDocument();
    expect(document.querySelector('input[type="password"]')).toBeNull();

    const request = fetchMock.mock.calls[0][0] as Request;
    const url = new URL(request.url);
    expect(url.origin + url.pathname).toBe("http://localhost:3000/api/accounts");
    expect(url.searchParams.get("page")).toBe("1");
    expect(url.searchParams.get("pageSize")).toBe("20");
    expect(url.searchParams.has("tenantId")).toBe(false);
    expect(request.method).toBe("GET");
    expect(request.headers.get("Authorization")).toBeNull();
    expect(request.credentials).toBe("include");
    expect(requestedUrls(fetchMock).some((item) => item.includes("/connect/"))).toBe(false);
  });

  it("uses the same unscoped list for an Adviser", async () => {
    const { fetchMock } = renderList(user({ role: "adviser", name: "Sam Reed" }));

    expect(await screen.findByText("1,250.50")).toBeInTheDocument();
    const url = new URL((fetchMock.mock.calls[0][0] as Request).url);
    expect(url.pathname).toBe("/api/accounts");
    expect(url.searchParams.has("tenantId")).toBe(false);
  });
});

/* adviser-portal-accounts-list (UI6). The rows are the Open accounts of accounts-list-filters §1.1. */

const jack = "c1c1c1c1-c1c1-c1c1-c1c1-c1c1c1c1c1c1";
const raj = "c2c2c2c2-c2c2-c2c2-c2c2-c2c2c2c2c2c2";
const mia = "c3c3c3c3-c3c3-c3c3-c3c3-c3c3c3c3c3c3";

function row(id: string, name: string, customer: [string, string], overrides: Record<string, unknown> = {}) {
  return { ...account, id, name, customerId: customer[0], customerName: customer[1], ...overrides };
}

const closed = row("a5", "Old savings", [jack, "Jack Harris"], { status: "Closed", isActive: false, cashBalance: 0 });

const rows = [
  row("a1", "ASX shares", [jack, "Jack Harris"], { type: "Brokerage", custodyMode: "Custodial", currency: "JPY", cashBalance: 389366574 }),
  row("a2", "ASX shares", [raj, "Raj Patel"], { type: "Brokerage", cashBalance: -12.5 }),
  row("a3", "Everyday account", [mia, "Mia Robinson"], { cashBalance: 1250.5 }),
  row("a4", "Harris family trust", [mia, "Mia Robinson"], { type: "Other", cashBalance: 0 }),
];

/** Answers GET /accounts with the rows given, whatever the query; the tests read the query of each call. */
function serveRows(items: Record<string, unknown>[] = rows): Handler {
  return (request) => {
    const url = new URL(request.url);
    if (request.method === "GET" && url.pathname === "/api/accounts") {
      return json({ items, page: 1, pageSize: 20, totalCount: items.length });
    }
    return undefined;
  };
}

function openList(path = "/accounts", items?: Record<string, unknown>[], me = feeUser()) {
  return renderFees(
    me,
    [
      { path: "/accounts", element: <AccountsListPage /> },
      { path: "/accounts/:id", element: <p>account detail</p> },
      { path: "/customers/:id", element: <p>customer detail</p> },
    ],
    path,
    serveRows(items),
  );
}

/** The table of the page, once its rows are drawn. */
async function table() {
  await screen.findAllByRole("link", { name: "ASX shares" });
  return screen.getByRole("table");
}

function texts(element: HTMLElement) {
  return within(element)
    .getAllByRole("row")
    .map((tableRow) => [...tableRow.children].map((cell) => cell.textContent));
}

describe("AccountsListPage columns (accounts list AL6, AL11)", () => {
  beforeEach(() => stubBrowser("/accounts"));

  it("has the columns Account, Customer, Type, Custody, Currency, Cash balance and Status (AL6)", async () => {
    openList();

    const header = texts(await table())[0];
    expect(header).toEqual(["Account", "Customer", "Type", "Custody", "Currency", "Cash balance", "Status"]);
  });

  it("links the account to its page and the customer's name to the customer (AL6)", async () => {
    openList();

    await table();
    const first = screen.getAllByRole("row")[1];
    expect(within(first).getByRole("link", { name: "ASX shares" })).toHaveAttribute("href", "/accounts/a1");
    expect(within(first).getByRole("link", { name: "Jack Harris" })).toHaveAttribute("href", `/customers/${jack}`);
    const second = screen.getAllByRole("row")[2];
    expect(within(second).getByRole("link", { name: "Raj Patel" })).toHaveAttribute("href", `/customers/${raj}`);
  });

  it("shows an Adviser the same page with the Customer column, from the same call (AL11)", async () => {
    const { requests } = openList("/accounts", undefined, adviser());

    expect(texts(await table())[0][1]).toBe("Customer");
    expect(screen.getAllByRole("link", { name: "Mia Robinson" })).toHaveLength(2);
    const url = new URL(requestsTo(requests, "GET", "/accounts")[0].url);
    expect(url.searchParams.has("tenantId")).toBe(false);
  });
});

describe("AccountsListPage cells (accounts list AL7–AL9)", () => {
  beforeEach(() => stubBrowser("/accounts"));

  it("shows Custodial as the custody tag on the primary tint, and External as plain text (AL7)", async () => {
    openList();

    await table();
    const [, custodial, external] = screen.getAllByRole("row");
    const tag = within(custodial.children[3] as HTMLElement).getByText("Custodial");
    expect(tag).toHaveAttribute("data-slot", "custody-tag");
    expect(tag).toHaveClass("bg-primary-subtle", "text-primary-subtle-foreground");
    expect(external.children[3].textContent).toBe("External");
    expect(external.children[3].querySelector('[data-slot="custody-tag"]')).toBeNull();
    expect(external.children[3].querySelector("[class*='bg-']")).toBeNull();
  });

  it("writes the cash balance in a numeric cell with the decimal places of its currency and no code (AL8)", async () => {
    openList();

    const list = await table();
    await screen.findByText("389,366,574");
    expect(texts(list).slice(1).map((cells) => cells[5])).toEqual(["389,366,574", "-12.50", "1,250.50", "0.00"]);
    const [header, first] = within(list).getAllByRole("row");
    expect(header.children[5]).toHaveClass("text-right", "tabular-nums");
    expect(first.children[5]).toHaveClass("text-right", "tabular-nums");
  });

  it("keeps Fee unpaid under the cash balance of a row that owes (AL8, FA29)", async () => {
    openList("/accounts", [{ ...rows[2], unpaidAdvisoryFee: 195.89 }, rows[0], rows[1]]);

    await table();
    const owing = screen.getByRole("link", { name: "Everyday account" }).closest("tr")!;
    await within(owing).findByText("1,250.50");
    expect(owing.children[5].textContent).toBe("1,250.50Fee unpaid 195.89 NZD");
  });

  it("shows the status as a badge with its tone: Open done, Closed neutral (AL9)", async () => {
    openList("/accounts", [rows[0], closed]);

    await table();
    const [, open, shut] = screen.getAllByRole("row");
    expect(within(open).getByText("Open")).toHaveAttribute("data-tone", "done");
    expect(within(shut).getByText("Closed")).toHaveAttribute("data-tone", "neutral");
  });
});

/** The query of the last GET /accounts, once the page has sent one. */
async function lastQuery(requests: Request[]) {
  await waitFor(() => expect(requestsTo(requests, "GET", "/accounts").length).toBeGreaterThan(0));
  return new URL(requestsTo(requests, "GET", "/accounts").at(-1)!.url).searchParams;
}

/** The parameters of a query, as name=value, sorted. */
function params(query: URLSearchParams) {
  return [...query.entries()].map(([name, value]) => `${name}=${value}`).sort();
}

describe("AccountsListPage Status filter (accounts list AL2–AL4)", () => {
  beforeEach(() => stubBrowser("/accounts"));

  it("opens on the Open accounts: the call sends status=Open and no other filter (AL2)", async () => {
    const { requests, router } = openList();

    await table();
    expect(params(await lastQuery(requests))).toEqual(["page=1", "pageSize=20", "status=Open"]);
    expect(screen.getByRole("combobox", { name: "Status" })).toHaveTextContent("Open");
    expect(router.state.location.search).toBe("");
  });

  it("sends status=Closed for Closed and no status for All, and keeps each in the address (AL3, AL4)", async () => {
    const { requests, router } = openList();
    await table();

    await chooseOption("Status", "Closed");
    await waitFor(() => expect(router.state.location.search).toBe("?status=Closed"));
    await waitFor(async () => expect((await lastQuery(requests)).get("status")).toBe("Closed"));

    await chooseOption("Status", "All");
    await waitFor(() => expect(router.state.location.search).toBe("?status=All"));
    await waitFor(async () => expect((await lastQuery(requests)).has("status")).toBe(false));

    // Back to Open: the list of the first call, which the page already holds.
    await chooseOption("Status", "Open");
    await waitFor(() => expect(router.state.location.search).toBe(""));
    expect(screen.getByRole("combobox", { name: "Status" })).toHaveTextContent("Open");
    expect(requestsTo(requests, "GET", "/accounts").map((request) => new URL(request.url).searchParams.get("status")))
      .toEqual(["Open", "Closed", null]);
  });

  it("opens an address with status=Closed on the Closed accounts (AL4)", async () => {
    const { requests } = openList("/accounts?status=Closed", [closed]);

    await screen.findByRole("link", { name: "Old savings" });
    expect((await lastQuery(requests)).get("status")).toBe("Closed");
    expect(screen.getByRole("combobox", { name: "Status" })).toHaveTextContent("Closed");
  });

  it("reads a status it does not know as Open (AL4)", async () => {
    const { requests } = openList("/accounts?status=open");

    await table();
    expect((await lastQuery(requests)).get("status")).toBe("Open");
    expect(screen.getByRole("combobox", { name: "Status" })).toHaveTextContent("Open");
  });

  it("shows page 1 after a change of the filter (AL4)", async () => {
    const { requests, router } = openList("/accounts?page=3");

    await table();
    expect((await lastQuery(requests)).get("page")).toBe("3");
    await chooseOption("Status", "Closed");
    await waitFor(() => expect(router.state.location.search).toBe("?status=Closed"));
    await waitFor(async () => expect((await lastQuery(requests)).get("page")).toBe("1"));
  });
});

describe("AccountsListPage Type and Custody filters (accounts list AL3, AL4)", () => {
  beforeEach(() => stubBrowser("/accounts"));

  it("offers All and the four account types, and sends type for one, kept in the address (AL3, AL4)", async () => {
    const { requests, router } = openList();
    await table();

    await openSelect("Type");
    expect(screen.getAllByRole("option").map((option) => option.textContent?.trim())).toEqual([
      "All",
      "Bank",
      "Brokerage",
      "Cash",
      "Other",
    ]);
    await pickOption("Bank");
    await waitFor(() => expect(router.state.location.search).toBe("?type=Bank"));
    await waitFor(async () =>
      expect(params(await lastQuery(requests))).toEqual(["page=1", "pageSize=20", "status=Open", "type=Bank"]),
    );

    await chooseOption("Type", "All");
    await waitFor(() => expect(router.state.location.search).toBe(""));
  });

  it("offers All, Custodial and External, and sends custodyMode for one, kept in the address (AL3, AL4)", async () => {
    const { requests, router } = openList();
    await table();

    await openSelect("Custody");
    expect(screen.getAllByRole("option").map((option) => option.textContent?.trim())).toEqual(["All", "Custodial", "External"]);
    await pickOption("Custodial");
    await waitFor(() => expect(router.state.location.search).toBe("?custodyMode=Custodial"));
    await waitFor(async () => expect((await lastQuery(requests)).get("custodyMode")).toBe("Custodial"));
  });

  it("opens an address with every filter set and sends them together (AL3, AL4)", async () => {
    const { requests } = openList("/accounts?type=Brokerage&custodyMode=External&status=Closed&unpaidFee=1&page=2");

    await table();
    expect(params(await lastQuery(requests))).toEqual([
      "custodyMode=External",
      "hasUnpaidAdvisoryFee=true",
      "page=2",
      "pageSize=20",
      "status=Closed",
      "type=Brokerage",
    ]);
    expect(screen.getByRole("combobox", { name: "Type" })).toHaveTextContent("Brokerage");
    expect(screen.getByRole("combobox", { name: "Custody" })).toHaveTextContent("External");
  });

  it("reads a type or a custody mode it does not know as All, and sends nothing for it (AL4)", async () => {
    const { requests } = openList("/accounts?type=Property&custodyMode=external");

    await table();
    expect(params(await lastQuery(requests))).toEqual(["page=1", "pageSize=20", "status=Open"]);
    expect(screen.getByRole("combobox", { name: "Type" })).toHaveTextContent("All");
    expect(screen.getByRole("combobox", { name: "Custody" })).toHaveTextContent("All");
  });
});

describe("AccountsListPage search (accounts list AL3, AL4)", () => {
  beforeEach(() => stubBrowser("/accounts"));
  afterEach(() => vi.useRealTimers());

  it("is a text field labelled Search for an account or customer name (AL3)", async () => {
    openList();
    await table();

    const field = screen.getByRole("textbox", { name: "Search" });
    expect(field).toHaveAttribute("placeholder", "Account or customer name");
    expect(field).toHaveValue("");
  });

  it("sends the trimmed text 300 ms after the last key, and keeps it in the address (AL3, AL4)", async () => {
    const { requests, router } = openList("/accounts?page=2");
    await table();

    vi.useFakeTimers();
    const field = screen.getByRole("textbox", { name: "Search" });
    fireEvent.change(field, { target: { value: "harr" } });
    act(() => vi.advanceTimersByTime(200));
    fireEvent.change(field, { target: { value: "  harris " } });
    act(() => vi.advanceTimersByTime(299));
    expect(router.state.location.search).toBe("?page=2");
    act(() => vi.advanceTimersByTime(1));
    vi.useRealTimers();

    await waitFor(() => expect(router.state.location.search).toBe("?search=harris"));
    await waitFor(async () =>
      expect(params(await lastQuery(requests))).toEqual(["page=1", "pageSize=20", "search=harris", "status=Open"]),
    );
    expect(requestsTo(requests, "GET", "/accounts").some((request) => request.url.includes("search=harr&"))).toBe(false);
  });

  it("opens an address with a search, and leaves the address when the text is cleared (AL4)", async () => {
    const { requests, router } = openList("/accounts?search=harris&status=All");
    await table();

    expect(screen.getByRole("textbox", { name: "Search" })).toHaveValue("harris");
    expect(params(await lastQuery(requests))).toEqual(["page=1", "pageSize=20", "search=harris"]);

    fireEvent.change(screen.getByRole("textbox", { name: "Search" }), { target: { value: "   " } });
    await waitFor(() => expect(router.state.location.search).toBe("?status=All"));
  });
});

describe("AccountsListPage Clear filters and no row (accounts list AL5, AL10)", () => {
  beforeEach(() => stubBrowser("/accounts"));

  it("has its four filters standard and as direct children of the filter bar (adviser-portal-control-widths CW3)", async () => {
    openList();
    await table();

    expect(filterBar(document.body)).toEqual({ wrapped: [], notStandard: {} });
  });
  it("shows no Clear filters at the defaults (AL5)", async () => {
    openList();
    await table();

    expect(screen.queryByRole("button", { name: "Clear filters" })).not.toBeInTheDocument();
  });

  it.each([
    "/accounts?search=harris",
    "/accounts?type=Bank",
    "/accounts?custodyMode=Custodial",
    "/accounts?status=Closed",
    "/accounts?status=All",
    "/accounts?unpaidFee=1",
  ])("shows Clear filters with a filter set: %s (AL5)", async (path) => {
    openList(path);
    await table();

    expect(screen.getByRole("button", { name: "Clear filters" })).toBeInTheDocument();
  });

  it("returns every filter to its default and the address to /accounts (AL5)", async () => {
    const { requests, router } = openList("/accounts?search=harris&type=Bank&custodyMode=External&status=All&unpaidFee=1&page=2");
    await table();

    fireEvent.click(screen.getByRole("button", { name: "Clear filters" }));

    await waitFor(() => expect(router.state.location.search).toBe(""));
    expect(router.state.location.pathname).toBe("/accounts");
    await waitFor(async () => expect(params(await lastQuery(requests))).toEqual(["page=1", "pageSize=20", "status=Open"]));
    expect(screen.getByRole("textbox", { name: "Search" })).toHaveValue("");
    expect(screen.getByRole("combobox", { name: "Type" })).toHaveTextContent("All");
    expect(screen.getByRole("combobox", { name: "Custody" })).toHaveTextContent("All");
    expect(screen.getByRole("combobox", { name: "Status" })).toHaveTextContent("Open");
    expect(screen.getByRole("checkbox", { name: "Unpaid advisory fee" })).not.toBeChecked();
    expect(screen.queryByRole("button", { name: "Clear filters" })).not.toBeInTheDocument();
  });

  it.each([
    ["/accounts", "No open accounts."],
    ["/accounts?unpaidFee=1", "No account has an unpaid advisory fee."],
    ["/accounts?type=Bank", "No account matches these filters."],
    ["/accounts?status=Closed", "No account matches these filters."],
    ["/accounts?search=zzz&unpaidFee=1", "No account matches these filters."],
  ])("says why %s has no row: %s (AL10)", async (path, sentence) => {
    openList(path, []);

    const said = await screen.findByText(sentence);
    expect(said.compareDocumentPosition(screen.getByRole("table")) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    const others = ["No open accounts.", "No account has an unpaid advisory fee.", "No account matches these filters."];
    for (const other of others.filter((text) => text !== sentence)) {
      expect(screen.queryByText(other)).not.toBeInTheDocument();
    }
  });

  it("says nothing of the kind when the list has rows (AL10)", async () => {
    openList("/accounts?type=Brokerage");
    await table();

    expect(screen.queryByText(/^No (open )?account/)).not.toBeInTheDocument();
  });
});

describe("AccountsListPage parts and calls (accounts list AL1, AL12)", () => {
  beforeEach(() => stubBrowser("/accounts"));

  it("shows the heading, the filters in the order Search, Type, Custody, Status, Unpaid advisory fee, the table and the pager (AL1)", async () => {
    openList();
    const list = await table();

    const parts = [
      screen.getByRole("heading", { name: "Accounts" }),
      screen.getByRole("textbox", { name: "Search" }),
      screen.getByRole("combobox", { name: "Type" }),
      screen.getByRole("combobox", { name: "Custody" }),
      screen.getByRole("combobox", { name: "Status" }),
      screen.getByRole("checkbox", { name: "Unpaid advisory fee" }),
      list,
      screen.getByRole("button", { name: "Next" }),
    ];
    for (let index = 1; index < parts.length; index++) {
      expect(parts[index - 1].compareDocumentPosition(parts[index]) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    }
  });

  it.each([
    ["a TenantAdmin", feeUser()],
    ["an Adviser", adviser()],
  ])("sends GET /accounts and GET /currencies and no other call for %s (AL11, AL12)", async (_who, me) => {
    const { requests } = openList("/accounts", undefined, me);
    await table();
    await screen.findByText("1,250.50");

    const paths = requests.map((request) => `${request.method} ${new URL(request.url).pathname}`);
    expect([...new Set(paths)].sort()).toEqual(["GET /api/accounts", "GET /api/currencies"]);
    expect(requestsTo(requests, "GET", "/accounts")).toHaveLength(1);
  });
});
