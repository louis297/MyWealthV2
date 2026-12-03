import { configureStore } from "@reduxjs/toolkit";
import { render, screen, within } from "@testing-library/react";
import { Provider } from "react-redux";
import { createMemoryRouter, RouterProvider } from "react-router";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { AccountsListPage } from "@/features/accounts/AccountsListPage";
import { sessionSlice, setCurrentUser, type CurrentUser } from "@/features/session/sessionSlice";
import { api } from "@/shared/api/api";
import { adviser, feeUser, json, renderFees, requestsTo, stubBrowser, type Handler } from "@/test/fees";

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
  fetchMock.mockImplementation(async () =>
    new Response(JSON.stringify({ items: [account], page: 1, pageSize: 20, totalCount: 1 }), {
      status: 200,
      headers: { "Content-Type": "application/json" },
    }),
  );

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
    expect(screen.getByText("1250.5")).toBeInTheDocument();
    expect(screen.getByText("Bank")).toBeInTheDocument();
    expect(screen.getByRole("columnheader", { name: "Custody" })).toBeInTheDocument();
    expect(screen.getByRole("cell", { name: "External" })).toBeInTheDocument();
    expect(screen.getByText("NZD")).toBeInTheDocument();
    expect(screen.getByText("Open")).toBeInTheDocument();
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

    expect(await screen.findByText("1250.5")).toBeInTheDocument();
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
