import { configureStore } from "@reduxjs/toolkit";
import { render, screen, waitFor, within } from "@testing-library/react";
import { Provider } from "react-redux";
import { createMemoryRouter, RouterProvider, type RouteObject } from "react-router";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { AccountDetailPage } from "@/features/accounts/AccountDetailPage";
import { sessionSlice, setCurrentUser, setTenant, type CurrentUser } from "@/features/session/sessionSlice";
import { TransactionDetailPage } from "@/features/transactions/TransactionDetailPage";
import { TransactionsListPage } from "@/features/transactions/TransactionsListPage";
import { api } from "@/shared/api/api";
import type { Tenant } from "@/shared/types/tenant";
import { adviser, currencies, feeUser, json, requestsTo, stubBrowser, tenantId } from "@/test/fees";

/** adviser-portal-period-close CL12, CL13, CL15: Reverse is not offered for a Transaction booked in the closed period. */

const tenantPath = "/tenants/by-code/north-advisory";
const accountId = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";
const customerId = "cccccccc-cccc-cccc-cccc-cccccccccccc";
const closedId = "d0000000-0000-0000-0000-000000000001";
const openId = "d0000000-0000-0000-0000-000000000002";
const seedId = "d0000000-0000-0000-0000-000000000003";
const sentence =
  "Booked in a period that is closed through 2026-03-31 UTC, so it cannot be reversed. Enter the correction as a new transaction.";

function tenant(closedThrough: string | null): Tenant {
  return {
    id: tenantId,
    name: "North Advisory",
    code: "north-advisory",
    reportingCurrency: "NZD",
    allowedCustodyModes: ["External", "Custodial"],
    clientMoneyCurrencies: [],
    isActive: true,
    rowVersion: "AAAA",
    created: "2026-09-14T00:00:00+00:00",
    closedThrough,
  };
}

function transaction(id: string, bookedAt: string, overrides: Record<string, unknown> = {}) {
  return {
    id,
    tenantId,
    type: "Buy",
    source: { kind: "Manual", id: null },
    cash: [{ accountId, customerId, amount: -1250, currency: "NZD", role: "Principal" }],
    security: [
      {
        accountId,
        customerId,
        instrumentId: "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee",
        quantity: 50,
        cost: 1250,
        costCurrency: "NZD",
      },
    ],
    bookedAt,
    memo: null,
    reference: null,
    originalTransactionId: null,
    reversedByTransactionId: null,
    rowVersion: "AAAA",
    ...overrides,
  };
}

// With the close date 31 March: the last second of 31 March UTC is closed, 00:00 UTC on 1 April is open (CL12).
const closed = transaction(closedId, "2026-03-31T23:59:59Z");
const open = transaction(openId, "2026-04-01T00:00:00Z");
// D27 does not offer Reverse on a `Seed` Transaction, so nothing new is shown (CL13).
const seed = transaction(seedId, "2026-03-15T00:00:00Z", { source: { kind: "Seed", id: null } });

const account = {
  id: accountId,
  tenantId,
  customerId,
  name: "Demo brokerage",
  type: "Brokerage",
  custodyMode: "External",
  currency: "NZD",
  status: "Open",
  isActive: true,
  cashBalance: 1250,
  rowVersion: "AAAA",
};

function renderPage(me: CurrentUser, closedThrough: string | null, routes: RouteObject[], path: string) {
  const store = configureStore({
    reducer: { session: sessionSlice.reducer, [api.reducerPath]: api.reducer },
    middleware: (getDefault) => getDefault().concat(api.middleware),
  });
  store.dispatch(setCurrentUser(me));
  // The copy of the Tenant item the shell holds (CL15: the two lists use it).
  store.dispatch(setTenant(tenant(closedThrough)));

  const requests: Request[] = [];
  vi.mocked(fetch).mockImplementation(async (input, init) => {
    const request = input instanceof Request ? input : new Request(String(input), init);
    requests.push(request.clone());
    const url = new URL(request.url);
    const route = url.pathname.replace(/^\/api/, "");
    if (route === tenantPath) {
      return json(tenant(closedThrough));
    }
    if (route === "/currencies") {
      return json(currencies);
    }
    const byId = [closed, open, seed].find((item) => route === `/transactions/${item.id}`);
    if (byId) {
      return json(byId);
    }
    if (route === "/transactions") {
      return json({ items: [closed, open, seed], page: 1, pageSize: 20, totalCount: 3 });
    }
    if (route === `/accounts/${accountId}`) {
      return json(account);
    }
    if (route === `/accounts/${accountId}/holdings`) {
      return json({ items: [] });
    }
    return new Response("", { status: 404 });
  });

  render(
    <Provider store={store}>
      <RouterProvider router={createMemoryRouter(routes, { initialEntries: [path] })} />
    </Provider>,
  );
  return { requests };
}

function renderDetail(me: CurrentUser, closedThrough: string | null, id: string) {
  return renderPage(me, closedThrough, [{ path: "/transactions/:id", element: <TransactionDetailPage /> }], `/transactions/${id}`);
}

describe("Reverse on /transactions/:id", () => {
  beforeEach(() => {
    stubBrowser("/transactions");
  });

  it("is replaced by the sentence and a link to Period close for a TenantAdmin (CL12, CL13)", async () => {
    renderDetail(feeUser(), "2026-03-31", closedId);

    expect(await screen.findByText(sentence)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Period close" })).toHaveAttribute("href", "/period-close");
  });

  it("is replaced by the sentence without the link for an Adviser (CL13)", async () => {
    renderDetail(adviser(), "2026-03-31", closedId);

    expect(await screen.findByText(sentence)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Period close" })).not.toBeInTheDocument();
  });

  it("is offered at the first open instant (CL12)", async () => {
    renderDetail(adviser(), "2026-03-31", openId);

    expect(await screen.findByRole("button", { name: "Reverse" })).toBeInTheDocument();
    expect(screen.queryByText(sentence)).not.toBeInTheDocument();
  });

  it("is decided by D27 alone with no close date (CL12)", async () => {
    renderDetail(adviser(), null, closedId);

    expect(await screen.findByRole("button", { name: "Reverse" })).toBeInTheDocument();
  });

  it("shows nothing new where D27 would not offer it (CL13)", async () => {
    renderDetail(feeUser(), "2026-03-31", seedId);

    expect(await screen.findByText("Source: Test seed")).toBeInTheDocument();
    expect(screen.queryByText(/so it cannot be reversed/)).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
  });

  it("reads the Tenant item again when it opens (CL15)", async () => {
    const { requests } = renderDetail(adviser(), "2026-03-31", closedId);

    expect(await screen.findByText(sentence)).toBeInTheDocument();
    await waitFor(() => expect(requestsTo(requests, "GET", tenantPath)).toHaveLength(1));
  });
});

function rowOf(table: HTMLElement, id: string) {
  return table.querySelector(`a[href="/transactions/${id}"]`)!.closest("tr") as HTMLElement;
}

describe.each([
  {
    name: "/transactions",
    routes: [{ path: "/transactions", element: <TransactionsListPage /> }] as RouteObject[],
    path: "/transactions",
    table: async () => (await screen.findAllByRole("table"))[0],
  },
  {
    name: "the activity of /accounts/:id",
    routes: [{ path: "/accounts/:id", element: <AccountDetailPage /> }] as RouteObject[],
    path: `/accounts/${accountId}`,
    table: () => screen.findByRole("table", { name: "Activity" }),
  },
])("Reverse on $name", ({ routes, path, table }) => {
  beforeEach(() => {
    stubBrowser(path);
  });

  it("shows Closed period in place of the button for a Transaction booked in the closed period (CL12, CL13)", async () => {
    renderPage(feeUser(), "2026-03-31", routes, path);
    const list = await table();
    await waitFor(() => expect(list.querySelector(`a[href="/transactions/${seedId}"]`)).not.toBeNull());

    expect(within(rowOf(list, closedId)).getByText("Closed period")).toBeInTheDocument();
    expect(within(rowOf(list, closedId)).queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
    expect(within(rowOf(list, openId)).getByRole("button", { name: "Reverse" })).toBeInTheDocument();
    expect(within(rowOf(list, openId)).queryByText("Closed period")).not.toBeInTheDocument();
    expect(within(rowOf(list, seedId)).queryByText("Closed period")).not.toBeInTheDocument();
  });

  it("offers Reverse by D27 alone with no close date (CL12)", async () => {
    renderPage(feeUser(), null, routes, path);
    const list = await table();
    await waitFor(() => expect(list.querySelector(`a[href="/transactions/${seedId}"]`)).not.toBeNull());

    expect(within(rowOf(list, closedId)).getByRole("button", { name: "Reverse" })).toBeInTheDocument();
    expect(within(list).queryByText("Closed period")).not.toBeInTheDocument();
  });
});
