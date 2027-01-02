import { configureStore } from "@reduxjs/toolkit";
import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { Provider } from "react-redux";
import { createMemoryRouter, RouterProvider } from "react-router";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { sessionSlice, setCurrentUser, type CurrentUser } from "@/features/session/sessionSlice";
import { TransactionDetailPage } from "@/features/transactions/TransactionDetailPage";
import { api } from "@/shared/api/api";
import { adviser, feeUser, renderFees, stubBrowser, type Handler } from "@/test/fees";
import {
  depositOnOutsideDate,
  depositOnTime,
  handEntryAtDayEnd,
  payoutOnOutsideDate,
  reversalOfDepositOnOutsideDate,
  sellFillOnOutsideDate,
  transferInOnOutsideDate,
} from "@/test/outsideDate";
import { quarterId, T, taxCancellation, taxIssue, taxPaymentTransaction } from "@/test/fundTax";
import { F, fundAccountId, fundId, fundName, ofFund } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";
import { appRoutes } from "@/app/router";
import { compensationIssue, errorId, errorPath, unitCompensation } from "@/test/pricingErrors";
import { accountId as holderId, instructionId, unitIssue } from "@/test/unitDealing";
import * as officerWorld from "@/test/complianceOfficer";
import { renderPortal } from "@/test/dueDiligence";

const originalId = "dddddddd-dddd-dddd-dddd-dddddddddddd";
const reverseId = "99999999-9999-9999-9999-999999999999";
const idempotencyKey = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa";

const original = {
  id: originalId,
  tenantId: "22222222-2222-2222-2222-222222222222",
  type: "Buy",
  source: { kind: "Manual", id: null },
  cash: [
    {
      accountId: "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb",
      accountName: "Ned brokerage",
      customerId: "cccccccccccccccc-cccc-cccc-cccc-cccccccccccc",
      customerName: "Ned North",
      amount: -1250,
      currency: "NZD",
    },
  ],
  bookedAt: "2026-10-11T10:00:00+13:00",
  memo: "Parcel",
  reference: null,
  originalTransactionId: null,
  reversedByTransactionId: null,
  rowVersion: "AAAA",
  security: [
    {
      accountId: "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb",
      accountName: "Ned brokerage",
      customerId: "cccccccccccccccc-cccc-cccc-cccc-cccccccccccc",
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

function user(): CurrentUser {
  return {
    id: "11111111-1111-1111-1111-111111111111",
    name: "Sam Reed",
    email: "sam@north.example",
    role: "adviser",
    status: "active",
    tenantId: original.tenantId,
    tenantCode: "north-advisory",
    adviserId: "ffffffff-ffff-ffff-ffff-ffffffffffff",
    rowVersion: "AAAA",
  };
}

/** The page also loads the currency catalog for decimal places; mocks that answer every URL skip it. */
function isCurrencies(input: RequestInfo | URL) {
  return (input instanceof Request ? input.url : String(input)).includes("/currencies");
}

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/json" },
  });
}

describe("TransactionDetailPage", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.spyOn(crypto, "randomUUID").mockReturnValue(idempotencyKey);
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: `/transactions/${originalId}`,
      search: "",
      href: `http://localhost:3000/transactions/${originalId}`,
      assign: vi.fn(),
    });
  });

  it("reverses a Buy once and keeps the original row", async () => {
    const store = configureStore({
      reducer: {
        session: sessionSlice.reducer,
        [api.reducerPath]: api.reducer,
      },
      middleware: (getDefault) => getDefault().concat(api.middleware),
    });
    store.dispatch(setCurrentUser(user()));

    let reversed = false;
    const fetchMock = vi.mocked(fetch);
    fetchMock.mockImplementation(async (input, init) => {
      const url = typeof input === "string" ? input : input instanceof Request ? input.url : String(input);
      const method = init?.method ?? (input instanceof Request ? input.method : "GET");
      if (url.endsWith(`/transactions/${originalId}/reverse`) && method === "POST") {
        reversed = true;
        return json({ id: reverseId }, 201);
      }
      if (url.endsWith(`/transactions/${originalId}`) && method === "GET") {
        return json(reversed ? { ...original, reversedByTransactionId: reverseId } : original);
      }
      return new Response("", { status: 404 });
    });

    const router = createMemoryRouter(
      [{ path: "/transactions/:id", element: <TransactionDetailPage /> }],
      { initialEntries: [`/transactions/${originalId}`] },
    );

    render(
      <Provider store={store}>
        <RouterProvider router={router} />
      </Provider>,
    );

    expect(await screen.findByText(originalId)).toBeInTheDocument();
    expect(screen.getByText("Buy")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Reverse" })).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Reverse" }));
    await waitFor(() => {
      expect(screen.queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
    });
    expect(screen.getByText(originalId)).toBeInTheDocument();
    expect(screen.getByText("Buy")).toBeInTheDocument();
    expect(router.state.location.pathname).toBe(`/transactions/${originalId}`);
    expect(document.querySelector('input[type="password"]')).toBeNull();

    const posts = fetchMock.mock.calls
      .map(([input]) => input)
      .filter((input): input is Request => input instanceof Request && input.method === "POST");
    expect(posts).toHaveLength(1);
    for (const post of posts) {
      expect(post.url).toBe(`http://localhost:3000/api/transactions/${originalId}/reverse`);
      expect(post.headers.get("Idempotency-Key")).toBe(idempotencyKey);
      expect(post.headers.get("X-MyWealth-Request")).toBe("1");
      expect(post.headers.get("Authorization")).toBeNull();
      expect(post.credentials).toBe("include");
      const text = await post.clone().text();
      expect(text === "" || text === "{}").toBe(true);
      expect(text).not.toContain("tenantId");
    }
  });

  it("hides Reverse when the loaded original is already reversed", async () => {
    const store = configureStore({
      reducer: {
        session: sessionSlice.reducer,
        [api.reducerPath]: api.reducer,
      },
      middleware: (getDefault) => getDefault().concat(api.middleware),
    });
    store.dispatch(setCurrentUser(user()));

    vi.mocked(fetch).mockImplementation(async (input) => isCurrencies(input) ? json([]) : json({
      ...original,
      reversedByTransactionId: reverseId,
    }));

    const router = createMemoryRouter(
      [{ path: "/transactions/:id", element: <TransactionDetailPage /> }],
      { initialEntries: [`/transactions/${originalId}`] },
    );

    render(
      <Provider store={store}>
        <RouterProvider router={router} />
      </Provider>,
    );

    expect(await screen.findByText(originalId)).toBeInTheDocument();
    expect(screen.getByText("Buy")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
    expect(router.state.location.pathname).toBe(`/transactions/${originalId}`);
  });

  it("hides Reverse on a reversal", async () => {
    const store = configureStore({
      reducer: {
        session: sessionSlice.reducer,
        [api.reducerPath]: api.reducer,
      },
      middleware: (getDefault) => getDefault().concat(api.middleware),
    });
    store.dispatch(setCurrentUser(user()));

    vi.mocked(fetch).mockImplementation(async (input) => isCurrencies(input) ? json([]) : json({
      ...original,
      id: reverseId,
      type: "Reversal",
      originalTransactionId: originalId,
      reversedByTransactionId: null,
    }));

    render(
      <Provider store={store}>
        <RouterProvider router={createMemoryRouter(
          [{ path: "/transactions/:id", element: <TransactionDetailPage /> }],
          { initialEntries: [`/transactions/${reverseId}`] },
        )} />
      </Provider>,
    );

    expect(await screen.findByText("Reversal")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
  });

  it("stays on the original when it has already been reversed", async () => {
    const store = configureStore({
      reducer: {
        session: sessionSlice.reducer,
        [api.reducerPath]: api.reducer,
      },
      middleware: (getDefault) => getDefault().concat(api.middleware),
    });
    store.dispatch(setCurrentUser(user()));

    vi.mocked(fetch).mockImplementation(async (input, init) => {
      const url = typeof input === "string" ? input : input instanceof Request ? input.url : String(input);
      const method = init?.method ?? (input instanceof Request ? input.method : "GET");
      if (url.endsWith(`/transactions/${originalId}/reverse`) && method === "POST") {
        return json({
          type: "https://tools.ietf.org/html/rfc9110#section-15.5.1",
          title: "One or more validation errors occurred.",
          status: 400,
          errors: { "": ["This transaction has already been reversed."] },
        }, 400);
      }
      if (url.endsWith(`/transactions/${originalId}`) && method === "GET") {
        return json(original);
      }
      return new Response("", { status: 404 });
    });

    const router = createMemoryRouter(
      [{ path: "/transactions/:id", element: <TransactionDetailPage /> }],
      { initialEntries: [`/transactions/${originalId}`] },
    );

    render(
      <Provider store={store}>
        <RouterProvider router={router} />
      </Provider>,
    );

    expect(await screen.findByText(originalId)).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Reverse" }));

    expect(await screen.findByText("This transaction has already been reversed.")).toBeInTheDocument();
    expect(screen.getByText(originalId)).toBeInTheDocument();
    expect(screen.getByText("Buy")).toBeInTheDocument();
    expect(screen.queryByText(reverseId)).not.toBeInTheDocument();
    expect(router.state.location.pathname).toBe(`/transactions/${originalId}`);
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("shows a closed account when reverse is rejected", async () => {
    const store = configureStore({
      reducer: {
        session: sessionSlice.reducer,
        [api.reducerPath]: api.reducer,
      },
      middleware: (getDefault) => getDefault().concat(api.middleware),
    });
    store.dispatch(setCurrentUser(user()));
    vi.mocked(fetch).mockImplementation(async (input, init) => {
      const method = init?.method ?? (input instanceof Request ? input.method : "GET");
      if (isCurrencies(input)) {
        return json([]);
      }
      if (method === "POST") {
        return json({
          status: 400,
          errors: { "": ["Cannot reverse a transaction while the account is closed. Reopen the account first."] },
        }, 400);
      }
      if (method === "GET") {
        return json(original);
      }
      return new Response("", { status: 404 });
    });
    render(
      <Provider store={store}>
        <RouterProvider router={createMemoryRouter(
          [{ path: "/transactions/:id", element: <TransactionDetailPage /> }],
          { initialEntries: [`/transactions/${originalId}`] },
        )} />
      </Provider>,
    );
    expect(await screen.findByRole("button", { name: "Reverse" })).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Reverse" }));
    expect(
      await screen.findByText("Cannot reverse a transaction while the account is closed. Reopen the account first."),
    ).toBeInTheDocument();
    expect(screen.getByText(originalId)).toBeInTheDocument();
  });

  it("shows a disabled customer when reverse is rejected", async () => {
    const store = configureStore({
      reducer: {
        session: sessionSlice.reducer,
        [api.reducerPath]: api.reducer,
      },
      middleware: (getDefault) => getDefault().concat(api.middleware),
    });
    store.dispatch(setCurrentUser(user()));
    vi.mocked(fetch).mockImplementation(async (input, init) => {
      const method = init?.method ?? (input instanceof Request ? input.method : "GET");
      if (isCurrencies(input)) {
        return json([]);
      }
      if (method === "POST") {
        return json({
          status: 400,
          title: "User is disabled",
          detail: "Cannot reverse a transaction while the customer is disabled. Enable the customer first.",
          code: "disabled",
          target: "user",
          targetId: original.cash[0].customerId,
        }, 400);
      }
      if (method === "GET") {
        return json(original);
      }
      return new Response("", { status: 404 });
    });
    render(
      <Provider store={store}>
        <RouterProvider router={createMemoryRouter(
          [{ path: "/transactions/:id", element: <TransactionDetailPage /> }],
          { initialEntries: [`/transactions/${originalId}`] },
        )} />
      </Provider>,
    );
    expect(await screen.findByRole("button", { name: "Reverse" })).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Reverse" }));
    expect(
      await screen.findByText("Cannot reverse a transaction while the customer is disabled. Enable the customer first."),
    ).toBeInTheDocument();
    expect(screen.getByText(originalId)).toBeInTheDocument();
    expect(screen.queryByText(reverseId)).not.toBeInTheDocument();
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });
});

describe("TransactionDetailPage source (adviser-portal-dashboard D26, D27)", () => {
  const path = `/transactions/${originalId}`;
  const routes = [{ path: "/transactions/:id", element: <TransactionDetailPage /> }];
  const handle = "12121212-1212-1212-1212-121212121212";

  function serve(source: { kind: string; id: string | null }, onReverse?: () => Response): Handler {
    return (request) => {
      if (request.method === "POST" && request.url.endsWith(`${path}/reverse`) && onReverse) {
        return onReverse();
      }
      return request.method === "GET" && request.url.endsWith(path) ? json({ ...original, source }) : undefined;
    };
  }

  beforeEach(() => {
    stubBrowser(path);
  });

  it.each([
    ["Manual", null, "Source: Entered by hand"],
    ["Rebalance", handle, "Source: Rebalance"],
    ["Seed", null, "Source: Test seed"],
  ])("shows the Source line for a %s transaction without its id", async (kind, id, line) => {
    renderFees(user(), routes, path, serve({ kind, id }));

    expect(await screen.findByText(line)).toBeInTheDocument();
    expect(screen.queryByText(handle)).not.toBeInTheDocument();
  });

  it.each([
    ["Manual", null, true],
    // Rebalances R28: a rebalance trade is no longer reversed by hand.
    ["Rebalance", handle, false],
    ["Seed", null, false],
  ])("offers Reverse on a %s transaction (source id %s): %s", async (kind, id, offered) => {
    renderFees(user(), routes, path, serve({ kind, id }));

    expect(await screen.findByText(originalId)).toBeInTheDocument();
    if (offered) {
      expect(screen.getByRole("button", { name: "Reverse" })).toBeInTheDocument();
    } else {
      expect(screen.queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
    }
  });

  it("shows a migrated opening balance with its batch, its provider and no Reverse (D85)", async () => {
    const batchId = "7b1ae0a4-0000-0000-0000-000000000001";
    renderFees({ ...user(), role: "tenantAdmin" }, routes, path, (request) =>
      request.method === "GET" && request.url.endsWith(path)
        ? json({ ...original, type: "Opening", source: { kind: "Migration", id: batchId }, migration: { asOfDate: "2026-11-20", previousProvider: "Acme Wealth" } })
        : undefined);

    expect(await screen.findByText("Source: Migration batch")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Migration batch" })).toHaveAttribute("href", `/migration-batches/${batchId}`);
    expect(screen.getByText("From Acme Wealth, balances as at 2026-11-20")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
  });

  it("shows the sentence of a 400 from reverse", async () => {
    const sentence = "This transaction was written by the platform and cannot be reversed by hand.";
    renderFees(user(), routes, path, serve({ kind: "Manual", id: null }, () => json({
      status: 400,
      errors: { "": [sentence] },
    }, 400)));

    fireEvent.click(await screen.findByRole("button", { name: "Reverse" }));

    expect(await screen.findByText(sentence)).toBeInTheDocument();
  });
});

describe("TransactionDetailPage cash legs (adviser-portal-fees F13)", () => {
  const accountId = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";
  const customerId = "cccccccc-cccc-cccc-cccc-cccccccccccc";
  const scheduleId = "abababab-abab-abab-abab-abababababab";
  const path = `/transactions/${originalId}`;
  const routes = [{ path: "/transactions/:id", element: <TransactionDetailPage /> }];

  function serve(cash: unknown[]): Handler {
    return (request) =>
      request.method === "GET" && request.url.endsWith(path) ? json({ ...original, cash }) : undefined;
  }

  beforeEach(() => {
    stubBrowser(path);
  });

  it("lists each visible cash leg with its account, role, amount and currency", async () => {
    renderFees(
      user(),
      routes,
      path,
      serve([
        {
          accountId,
          accountName: "Ned brokerage",
          customerId,
          customerName: "Ned North",
          role: "Principal",
          amount: -1250,
          currency: "NZD",
          fee: null,
        },
      ]),
    );

    const legs = within(await screen.findByRole("table", { name: "Cash legs" }));
    const row = within(legs.getByText("Principal").closest("tr") as HTMLElement);
    expect(row.getByRole("link", { name: "Ned brokerage" })).toHaveAttribute("href", `/accounts/${accountId}`);
    expect(row.getByRole("link", { name: "Ned North" })).toHaveAttribute("href", `/customers/${customerId}`);
    expect(row.getByText("-1,250.00")).toBeInTheDocument();
    expect(row.getByText("NZD")).toBeInTheDocument();
    expect(screen.queryByText(/Trade fee/)).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "View schedule" })).not.toBeInTheDocument();
  });

  it("shows a Fee leg's fee below its amount with a link to the schedule", async () => {
    renderFees(
      user(),
      routes,
      path,
      serve([
        { accountId, customerId, role: "Principal", amount: -1250, currency: "NZD", fee: null },
        {
          accountId,
          customerId,
          role: "Fee",
          amount: -16.92,
          currency: "NZD",
          fee: { kind: "Brokerage", scheduleId, basisAmount: 1250, amount: 10, currency: "USD" },
        },
      ]),
    );

    const legs = within(await screen.findByRole("table", { name: "Cash legs" }));
    const row = within(legs.getByText("Fee").closest("tr") as HTMLElement);
    expect(row.getByText("-16.92")).toBeInTheDocument();
    expect(row.getByText("Trade fee 10.00 USD on 1,250.00 USD")).toBeInTheDocument();
    expect(row.getByRole("link", { name: "View schedule" })).toHaveAttribute("href", `/fees/trade/${scheduleId}`);
  });

  it("shows a fee without a schedule link when the fee has no schedule", async () => {
    renderFees(
      user(),
      routes,
      path,
      serve([
        {
          accountId,
          customerId,
          role: "Fee",
          amount: -10,
          currency: "NZD",
          fee: { kind: "Brokerage", scheduleId: null, basisAmount: 1250, amount: 10, currency: "NZD" },
        },
      ]),
    );

    const legs = within(await screen.findByRole("table", { name: "Cash legs" }));
    expect(legs.getByText("Trade fee 10.00 NZD on 1,250.00 NZD")).toBeInTheDocument();
    expect(legs.queryByRole("link", { name: "View schedule" })).not.toBeInTheDocument();
  });
});

describe("TransactionDetailPage fund charge (adviser-portal-fund-charges FC18)", () => {
  const path = `/transactions/${originalId}`;
  const routes = [{ path: "/transactions/:id", element: <TransactionDetailPage /> }];
  const leg = (kind: string) => ({
    accountId: fundAccountId, accountName: "Example Balanced Fund NZD", customerId: null, customerName: null, ...ofFund, role: "Fee", amount: -1068.49,
    currency: "NZD", fee: { kind, scheduleId: null, basisAmount: 1300000.25, amount: 1068.49, currency: "NZD" },
  });
  const charge = {
    ...original, type: "Fee", source: { kind: "FundChargePayment", id: "p-1" }, memo: null, security: [], cash: [leg("Management")],
    fundCharge: {
      ...ofFund, fundChargePaymentId: "p-1", kind: "ManagementFee", fundExpenseName: null, periodFrom: "2026-11-01", periodTo: "2026-11-30",
    },
  };
  const show = (item: object, me = feeUser()) => {
    stubBrowser(path);
    renderFees(me, routes, path, (request) => (request.method === "GET" && request.url.endsWith(path) ? json(item) : undefined));
  };
  const section = async () => (await screen.findByRole("heading", { level: 2, name: "Fund charge" })).closest("section")!;
  const grid = (root: HTMLElement) =>
    Object.fromEntries([...root.querySelectorAll("dt")].map((label) => [label.textContent, label.nextElementSibling?.textContent]));

  it("shows the fund, the kind, the period and the payment, and how it is corrected", async () => {
    show(charge);

    const root = await section();
    expect(grid(root)).toEqual({ Fund: fundName, Kind: "Management fee", Period: "2026-11-01 to 2026-11-30", Payment: "Payment" });
    expect(within(root).getByRole("link", { name: fundName })).toHaveAttribute("href", F);
    expect(within(root).getByRole("link", { name: "Payment" })).toHaveAttribute("href", `${F}/charges/payments/p-1`);
    expect(within(root).getByText("A fund charge that was wrongly paid is corrected by an adjustment.")).toBeInTheDocument();
    expect(screen.getByText("Source: Fund charge payment")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
  });

  it("names the expense of the charge", async () => {
    show({ ...charge, fundCharge: { ...charge.fundCharge, kind: "Expense", fundExpenseName: "Example audit fee" } });

    expect(grid(await section())).toMatchObject({ Kind: "Expense", Expense: "Example audit fee" });
  });

  it("shows no such section on another Transaction", async () => {
    show({ ...original, fundCharge: null });

    await screen.findByText("Source: Entered by hand");
    expect(screen.queryByRole("heading", { name: "Fund charge" })).not.toBeInTheDocument();
  });

  it("names the fund and the payment as text to a person who cannot open the page of a fund", async () => {
    show(charge, adviser());

    const root = await section();
    expect(root).toHaveTextContent(fundName);
    expect(within(root).queryAllByRole("link")).toEqual([]);
  });

  it.each([
    ["Brokerage", "Trade fee"],
    ["Advisory", "Advisory fee"],
    ["Management", "Management fee"],
    ["FundExpense", "Fund expense"],
  ])("shows the words of a fee leg of the kind %s", async (kind, words) => {
    show({ ...charge, cash: [leg(kind)] });

    expect(await screen.findByText(`${words} 1,068.49 NZD on 1,300,000.25 NZD`)).toBeInTheDocument();
  });
});

describe("TransactionDetailPage adjustment (adviser-portal-dashboard D30, adjustment-review D106)", () => {
  const path = `/transactions/${originalId}`;
  const routes = [{ path: "/transactions/:id", element: <TransactionDetailPage /> }];
  const adjustment = {
    ...original,
    type: "Adjustment",
    memo: "Fill price was wrong",
    security: [],
    adjustment: { reason: "EntryError" },
  };

  function serve(item: object, onReverse?: () => Response): Handler {
    return (request) => {
      if (request.method === "POST" && request.url.endsWith(`${path}/reverse`) && onReverse) {
        return onReverse();
      }
      return request.method === "GET" && request.url.endsWith(path) ? json(item) : undefined;
    };
  }

  beforeEach(() => {
    stubBrowser(path);
  });

  it("shows the Reason line with the label on an adjustment", async () => {
    renderFees(feeUser(), routes, path, serve(adjustment));

    expect(await screen.findByText("Reason: Entry error")).toBeInTheDocument();
    expect(screen.getByText("Source: Entered by hand")).toBeInTheDocument();
  });

  it.each([
    ["CorporateAction", "Reason: Corporate action"],
    ["ReconciliationBreak", "Reason: Reconciliation"],
    ["Other", "Reason: Other"],
  ])("labels the reason %s", async (reason, line) => {
    renderFees(feeUser(), routes, path, serve({ ...adjustment, adjustment: { reason } }));

    expect(await screen.findByText(line)).toBeInTheDocument();
  });

  it("shows the Reason line on the reversal of an adjustment", async () => {
    renderFees(feeUser(), routes, path, serve({
      ...adjustment,
      type: "Reversal",
      originalTransactionId: reverseId,
    }));

    expect(await screen.findByText("Reason: Entry error")).toBeInTheDocument();
  });

  it("shows no Reason line on another transaction", async () => {
    renderFees(feeUser(), routes, path, serve({ ...original, adjustment: null }));

    expect(await screen.findByText(originalId)).toBeInTheDocument();
    expect(screen.queryByText(/^Reason:/)).not.toBeInTheDocument();
  });

  it.each([
    ["TenantAdmin", feeUser()],
    ["Adviser", adviser()],
  ])("never offers Reverse on an adjustment with source Manual to a %s (adjustment-review D106)", async (_role, who) => {
    renderFees(who, routes, path, serve(adjustment));

    expect(await screen.findByText("Reason: Entry error")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
  });
});

describe("TransactionDetailPage bank deposit (deposit-matching D38)", () => {
  const path = `/transactions/${originalId}`;
  const routes = [{ path: "/transactions/:id", element: <TransactionDetailPage /> }];
  const lineId = "3f2c0000-0000-0000-0000-0000000000e1";
  const deposit = {
    ...original,
    type: "TransferIn",
    memo: "Bank deposit",
    security: [],
    source: { kind: "BankFeed", id: lineId },
    bankReceipt: { valueDate: "2026-11-19", reference: "K7M3Q9PXB", payerName: "J SMITH", payerAccount: "****4200" },
  };

  function serve(item: object): Handler {
    return (request) => (request.method === "GET" && request.url.endsWith(path) ? json(item) : undefined);
  }

  beforeEach(() => {
    stubBrowser(path);
  });

  it("shows the Bank receipt section, the Bank feed source and the statement line link to a TenantAdmin", async () => {
    renderFees(feeUser(), routes, path, serve(deposit));

    const section = (await screen.findByRole("heading", { name: "Bank receipt" })).closest("section")!;
    expect(within(section).getByText("2026-11-19")).toBeInTheDocument();
    expect(within(section).getByText("K7M3Q9PXB")).toBeInTheDocument();
    expect(within(section).getByText("J SMITH")).toBeInTheDocument();
    expect(within(section).getByText("****4200")).toBeInTheDocument();
    expect(screen.getByText("Source: Bank feed")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Statement line" })).toHaveAttribute("href", `/statement-lines/${lineId}`);
    expect(screen.queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
  });

  it("shows the section on the Reversal of a deposit too", async () => {
    renderFees(feeUser(), routes, path, serve({ ...deposit, type: "Reversal", originalTransactionId: reverseId }));

    expect(await screen.findByRole("heading", { name: "Bank receipt" })).toBeInTheDocument();
  });

  it("gives an Adviser no statement line link", async () => {
    renderFees(adviser(), routes, path, serve(deposit));

    expect(await screen.findByText("Source: Bank feed")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Statement line" })).not.toBeInTheDocument();
  });

  it("shows no Bank receipt section on another transaction", async () => {
    renderFees(feeUser(), routes, path, serve({ ...original, bankReceipt: null }));

    expect(await screen.findByText(originalId)).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Bank receipt" })).not.toBeInTheDocument();
  });
});

describe("TransactionDetailPage payout (withdrawals D48)", () => {
  const path = `/transactions/${originalId}`;
  const routes = [{ path: "/transactions/:id", element: <TransactionDetailPage /> }];
  const withdrawalId = "77777777-0000-0000-0000-000000000001";
  const payout = {
    ...original,
    type: "TransferOut",
    memo: "Withdrawal",
    security: [],
    source: { kind: "Payment", id: withdrawalId },
    bankReceipt: null,
    payment: { valueDate: "2026-11-20", reference: "K7M3Q9PXB", payeeName: "J Smith", payeeAccount: "****8900" },
  };

  beforeEach(() => {
    stubBrowser(path);
  });

  it("shows the Payment section, the Withdrawal source with its link, and no Reverse", async () => {
    renderFees(adviser(), routes, path, (request) =>
      request.method === "GET" && request.url.endsWith(path) ? json(payout) : undefined);

    const section = (await screen.findByRole("heading", { name: "Payment" })).closest("section")!;
    expect(within(section).getByText("2026-11-20")).toBeInTheDocument();
    expect(within(section).getByText("K7M3Q9PXB")).toBeInTheDocument();
    expect(within(section).getByText("J Smith")).toBeInTheDocument();
    expect(within(section).getByText("****8900")).toBeInTheDocument();
    expect(screen.getByText("Source: Withdrawal")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Withdrawal" })).toHaveAttribute("href", `/withdrawals/${withdrawalId}`);
    expect(screen.queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
  });
});


describe("TransactionDetailPage restated legs (backdated-entries D114, D115)", () => {
  const path = `/transactions/${originalId}`;
  const routes = [{ path: "/transactions/:id", element: <TransactionDetailPage /> }];
  const leg = original.security[0];

  function serve(item: object): Handler {
    return (request) => (request.method === "GET" && request.url.endsWith(path) ? json({ ...original, ...item }) : undefined);
  }

  beforeEach(() => {
    stubBrowser(path);
  });

  it("lists each security leg with its quantity, cost and cost currency", async () => {
    renderFees(user(), routes, path, serve({ security: [{ ...leg, restated: null }], ledgerReplay: null }));

    const legs = within(await screen.findByRole("table", { name: "Security legs" }));
    const row = within(legs.getByText("50").closest("tr") as HTMLElement);
    expect(row.getByText("750.00")).toBeInTheDocument();
    expect(row.getByText("USD")).toBeInTheDocument();
    expect(screen.queryByText(/Cost restated/)).not.toBeInTheDocument();
    expect(screen.queryByText(/changed the cost of/)).not.toBeInTheDocument();
  });

  it("has numeric cells in the amount of a cash leg and in the quantity and the cost of a security leg (adviser-portal-page-pass PP4)", async () => {
    renderFees(user(), routes, path, serve({ security: [{ ...leg, restated: null }], ledgerReplay: null }));

    const security = await screen.findByRole("table", { name: "Security legs" });
    expect(numericColumns(security)).toEqual(numericOnly(["Quantity", "Cost"]));
    expect(numericColumns(screen.getByRole("table", { name: "Cash legs" }))).toEqual(numericOnly(["Amount"]));
  });

  it("shows the posted cost under the cost of a restated leg", async () => {
    renderFees(
      user(),
      routes,
      path,
      serve({
        type: "Sell",
        security: [{ ...leg, quantity: -40, cost: -520, restated: { postedCost: -400, restatedAt: "2026-11-30T02:10:00Z" } }],
        ledgerReplay: null,
      }),
    );

    const legs = within(await screen.findByRole("table", { name: "Security legs" }));
    expect(legs.getByText("-520.00")).toBeInTheDocument();
    expect(legs.getByText("Cost restated. Posted as 400.00.")).toBeInTheDocument();
  });

  it("says how many later sales an entry changed", async () => {
    renderFees(user(), routes, path, serve({ ledgerReplay: { restatedLegs: 2 } }));

    expect(await screen.findByText("This entry changed the cost of 2 later sales.")).toBeInTheDocument();
  });

  it("links a restated leg to the records of its holding for a TenantAdmin (ledger check LC17)", async () => {
    renderFees(
      feeUser(),
      routes,
      path,
      serve({
        type: "Sell",
        security: [
          { ...leg, quantity: -40, cost: -520, restated: { postedCost: -400, restatedAt: "2026-11-30T02:10:00Z" } },
          { ...leg, instrumentId: "dddddddd-dddd-dddd-dddd-dddddddddddd", restated: null },
        ],
        ledgerReplay: null,
      }),
    );

    const legs = within(await screen.findByRole("table", { name: "Security legs" }));
    const links = legs.getAllByRole("link", { name: "Ledger replay records" });
    expect(links).toHaveLength(1);
    expect(links[0]).toHaveAttribute("href", `/ledger-replays?accountId=${leg.accountId}&instrumentId=${leg.instrumentId}`);
  });

  it("links every security leg of a Transaction that caused a ledger replay, for a TenantAdmin (ledger check LC17)", async () => {
    renderFees(
      feeUser(),
      routes,
      path,
      serve({
        security: [
          { ...leg, restated: null },
          { ...leg, instrumentId: "dddddddd-dddd-dddd-dddd-dddddddddddd", restated: null },
        ],
        ledgerReplay: { restatedLegs: 2 },
      }),
    );

    const legs = within(await screen.findByRole("table", { name: "Security legs" }));
    expect(legs.getAllByRole("link", { name: "Ledger replay records" }).map((link) => link.getAttribute("href"))).toEqual([
      `/ledger-replays?accountId=${leg.accountId}&instrumentId=${leg.instrumentId}`,
      `/ledger-replays?accountId=${leg.accountId}&instrumentId=dddddddd-dddd-dddd-dddd-dddddddddddd`,
    ]);
  });

  it("gives an Adviser no link to the records, and a Transaction with neither field none (ledger check LC17)", async () => {
    renderFees(
      user(),
      routes,
      path,
      serve({
        security: [{ ...leg, restated: { postedCost: -400, restatedAt: "2026-11-30T02:10:00Z" } }],
        ledgerReplay: { restatedLegs: 1 },
      }),
    );
    await screen.findByRole("table", { name: "Security legs" });
    expect(screen.queryByRole("link", { name: "Ledger replay records" })).not.toBeInTheDocument();
  });

  it("gives a TenantAdmin no link on a Transaction with neither field (ledger check LC17)", async () => {
    renderFees(feeUser(), routes, path, serve({ security: [{ ...leg, restated: null }], ledgerReplay: null }));

    await screen.findByRole("table", { name: "Security legs" });
    expect(screen.queryByRole("link", { name: "Ledger replay records" })).not.toBeInTheDocument();
  });

  it("says it of a reversal, with one sale", async () => {
    renderFees(user(), routes, path, serve({ type: "Reversal", ledgerReplay: { restatedLegs: 1 } }));

    expect(await screen.findByText("This reversal changed the cost of 1 later sale.")).toBeInTheDocument();
  });
});

describe("TransactionDetailPage Booked at (adviser-portal-outside-date OD4, OD5)", () => {
  const routes = [{ path: "/transactions/:id", element: <TransactionDetailPage /> }];

  function open(item: { id: string }, me = feeUser()) {
    const path = `/transactions/${item.id}`;
    stubBrowser(path);
    return renderFees(me, routes, path, (request) =>
      request.method === "GET" && request.url.endsWith(path) ? json(item) : undefined);
  }

  it.each([
    ["a hand entry on an External account", { ...original, bookedAt: "2026-12-07T21:00:00Z" }, "2026-12-08 10:00"],
    [
      "a hand transfer between Custodial accounts",
      { ...original, id: "20000000-0000-0000-0000-000000000001", type: "Transfer", security: [], bookedAt: "2026-12-08T02:00:00Z" },
      "2026-12-08 15:00",
    ],
    [
      "an interest posting",
      {
        ...original,
        id: "20000000-0000-0000-0000-000000000002",
        type: "Interest",
        security: [],
        source: { kind: "InterestRun", id: "30000000-0000-0000-0000-000000000001" },
        bookedAt: "2026-12-02T00:00:00Z",
      },
      "2026-12-02 13:00",
    ],
    ["the Reversal of a deposit booked on its value date", reversalOfDepositOnOutsideDate, "2026-12-08 12:59"],
    ["a Transaction with none of the four details at the end of a day", handEntryAtDayEnd, "2026-12-08 12:59"],
    ["a deposit booked on its value date", depositOnTime, "2026-12-08 10:00"],
  ])("shows bookedAt in local time for %s (OD4)", async (_name, item, text) => {
    open(item);

    expect(await screen.findByText(`Booked at ${text}`)).toBeInTheDocument();
    expect(screen.queryByText(/after that day had ended/)).not.toBeInTheDocument();
  });

  it.each([
    ["a deposit", depositOnOutsideDate, "value date", "the bank's line"],
    ["a payout", payoutOnOutsideDate, "value date", "the bank's line"],
    ["a fill", sellFillOnOutsideDate, "trade date", "the broker's fill"],
    ["an in-kind transfer", transferInOnOutsideDate, "settlement date", "the custodian's movement"],
  ])("shows the outside date with UTC and the two sentences for %s booked on its outside date (OD5)", async (_name, item, dateName, record) => {
    open(item);

    expect(await screen.findByText("Booked at 2026-12-07 UTC")).toBeInTheDocument();
    expect(
      screen.getByText(
        `The end of the ${dateName}: 2026-12-08 13:00. The platform booked this from ${record} after that day had ended.`,
      ),
    ).toBeInTheDocument();
  });

  it("asks no request it did not ask before (OD5)", async () => {
    const { requests } = open(depositOnOutsideDate);

    expect(await screen.findByText("Booked at 2026-12-07 UTC")).toBeInTheDocument();
    const paths = new Set(requests.map((request) => new URL(request.url).pathname));
    expect([...paths].sort()).toEqual(["/api/currencies", "/api/tenants/by-code/north-advisory", `/api/transactions/${depositOnOutsideDate.id}`].sort());
  });
});

describe("TransactionDetailPage restated cost on a Custodial account (adviser-portal-outside-date OD6, OD7)", () => {
  const routes = [{ path: "/transactions/:id", element: <TransactionDetailPage /> }];

  function open(item: { id: string } & Record<string, unknown>) {
    const path = `/transactions/${item.id}`;
    stubBrowser(path);
    renderFees(feeUser(), routes, path, (request) =>
      request.method === "GET" && request.url.endsWith(path) ? json(item) : undefined);
  }

  it("shows the restated line on the page of F2, a later sale on a Custodial account (OD6)", async () => {
    const leg = sellFillOnOutsideDate.security[0] as object;
    open({
      ...sellFillOnOutsideDate,
      bookedAt: "2026-12-08T01:00:00Z",
      security: [{ ...leg, quantity: -40, cost: -520, restated: { postedCost: -400, restatedAt: "2026-12-08T00:31:00Z" } }],
    });

    const legs = within(await screen.findByRole("table", { name: "Security legs" }));
    expect(legs.getByText("-520.00")).toBeInTheDocument();
    expect(legs.getByText("Cost restated. Posted as 400.00.")).toBeInTheDocument();
  });

  it.each([
    ["the transfer T1", { ...transferInOnOutsideDate, ledgerReplay: { restatedLegs: 1 } }, "This transfer changed the cost of 1 later sale."],
    ["a fill", { ...sellFillOnOutsideDate, ledgerReplay: { restatedLegs: 1 } }, "This trade changed the cost of 1 later sale."],
    ["a fill, with two sales", { ...sellFillOnOutsideDate, ledgerReplay: { restatedLegs: 2 } }, "This trade changed the cost of 2 later sales."],
    [
      "the Reversal of a fill",
      { ...sellFillOnOutsideDate, type: "Reversal", bookedAt: "2026-12-09T02:00:00Z", ledgerReplay: { restatedLegs: 1 } },
      "This reversal changed the cost of 1 later sale.",
    ],
    [
      "the Reversal of a transfer",
      { ...transferInOnOutsideDate, type: "Reversal", bookedAt: "2026-12-09T02:00:00Z", ledgerReplay: { restatedLegs: 3 } },
      "This reversal changed the cost of 3 later sales.",
    ],
    ["a hand entry", { ...original, ledgerReplay: { restatedLegs: 1 } }, "This entry changed the cost of 1 later sale."],
  ])("names the subject of the sentence about later sales for %s (OD7)", async (_name, item, sentence) => {
    open(item);

    expect(await screen.findByText(sentence)).toBeInTheDocument();
  });
});

describe("TransactionDetailPage names (names-not-ids B4)", () => {
  const path = `/transactions/${originalId}`;
  const routes = [{ path: "/transactions/:id", element: <TransactionDetailPage /> }];
  const accountId = original.cash[0].accountId;
  const customerId = original.cash[0].customerId;

  function serve(): Handler {
    return (request) => (request.method === "GET" && request.url.endsWith(path) ? json(original) : undefined);
  }

  function headers(table: HTMLElement) {
    return within(table).getAllByRole("columnheader").map((cell) => cell.textContent);
  }

  beforeEach(() => {
    stubBrowser(path);
  });

  it("names the Account and the Customer of a cash leg", async () => {
    renderFees(user(), routes, path, serve());

    const table = await screen.findByRole("table", { name: "Cash legs" });
    expect(headers(table)).toEqual(["Account", "Customer", "Role", "Amount", "Currency"]);
    const row = within(within(table).getAllByRole("row")[1]);
    expect(row.getByRole("link", { name: "Ned brokerage" })).toHaveAttribute("href", `/accounts/${accountId}`);
    expect(row.getByRole("link", { name: "Ned North" })).toHaveAttribute("href", `/customers/${customerId}`);
  });

  it("names the Account, the Customer and the Instrument of a security leg", async () => {
    renderFees(user(), routes, path, serve());

    const table = await screen.findByRole("table", { name: "Security legs" });
    expect(headers(table)).toEqual(["Account", "Customer", "Instrument", "Quantity", "Cost", "Currency"]);
    const row = within(within(table).getAllByRole("row")[1]);
    expect(row.getByRole("link", { name: "Ned brokerage" })).toHaveAttribute("href", `/accounts/${accountId}`);
    expect(row.getByRole("link", { name: "Ned North" })).toHaveAttribute("href", `/customers/${customerId}`);
    expect(row.getByText("BBB")).toBeInTheDocument();
    expect(row.getByText("BBB Holdings")).toHaveClass("text-muted-foreground", "text-xs");
    for (const cell of screen.getAllByRole("cell")) {
      expect(cell.textContent).not.toMatch(/[0-9a-f]{8}-[0-9a-f]{4}-/i);
    }
  });

  it("shows the Transaction's own id as the last item of the card, labelled Id", async () => {
    renderFees(user(), routes, path, serve());

    await screen.findByRole("table", { name: "Security legs" });
    const terms = Array.from(document.querySelectorAll("dt"));
    expect(terms.at(-1)?.textContent).toBe("Id");
    expect(terms.at(-1)?.nextElementSibling?.textContent).toBe(originalId);
    const card = terms.at(-1)?.closest("[data-slot=card-content]") as HTMLElement;
    expect(card.lastElementChild?.contains(terms.at(-1) as Node)).toBe(true);
  });

  it("follows the Transaction's id with the button Copy id", async () => {
    renderFees(user(), routes, path, serve());

    await screen.findByRole("table", { name: "Security legs" });
    const id = Array.from(document.querySelectorAll("dt")).at(-1)?.nextElementSibling as HTMLElement;
    expect(within(id).getByRole("button", { name: "Copy id" })).toBeInTheDocument();
    expect(id.textContent).toBe(originalId);
  });
});

describe("TransactionDetailPage for a ComplianceOfficer (adviser-portal-compliance-officer-accounts CO5)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  function asOfficer(id: string) {
    const me = officerWorld.officer();
    return renderPortal(me, appRoutes, `/transactions/${id}`, officerWorld.signedIn(me));
  }

  it("shows the Transaction with its legs, the account and the Customer as links, and no Reverse", async () => {
    asOfficer(officerWorld.buyId);

    expect(await screen.findByText(officerWorld.buyId, {}, { timeout: 3000 })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
    const legs = screen.getByRole("table", { name: "Cash legs" });
    expect(within(legs).getByRole("link", { name: "Share trading" })).toHaveAttribute("href", `/accounts/${officerWorld.externalId}`);
    expect(within(legs).getByRole("link", { name: officerWorld.customer.name })).toHaveAttribute(
      "href",
      `/customers/${officerWorld.customerId}`,
    );
    expect(screen.queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
  });

  it("shows Reverse on the same Transaction to a TenantAdmin (CO9)", async () => {
    const me = feeUser();
    renderPortal(me, appRoutes, `/transactions/${officerWorld.buyId}`, officerWorld.signedIn(me));

    expect(await screen.findByRole("button", { name: "Reverse" }, { timeout: 3000 })).toBeInTheDocument();
  });

  it("shows an order fill with no trade documents, and the order and the fee schedule as text", async () => {
    asOfficer(officerWorld.fillId);

    expect(await screen.findByRole("heading", { name: "Trade" }, { timeout: 3000 })).toBeInTheDocument();
    expect(screen.getByText("CN-1")).toBeInTheDocument();
    expect(screen.queryByText("Documents")).not.toBeInTheDocument();
    expect(screen.queryByText("Confirmation")).not.toBeInTheDocument();
    expect(screen.getByText("View the order")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "View the order" })).not.toBeInTheDocument();
    expect(screen.getByText("View schedule")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "View schedule" })).not.toBeInTheDocument();
  });

  it("shows the trade documents and the links of an order fill to a TenantAdmin (CO9)", async () => {
    const me = feeUser();
    renderPortal(me, appRoutes, `/transactions/${officerWorld.fillId}`, officerWorld.signedIn(me));

    expect(await screen.findByRole("link", { name: "View the order" }, { timeout: 3000 })).toBeInTheDocument();
    expect(screen.getByText("Confirmation")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "View schedule" })).toBeInTheDocument();
  });

  it("names the corporate action of an entitlement posting as text", async () => {
    asOfficer(officerWorld.splitId);

    expect(await screen.findByText("100 → 200 shares", {}, { timeout: 3000 })).toBeInTheDocument();
    expect(screen.getByText("Corporate action")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Corporate action" })).not.toBeInTheDocument();
  });

  it("names the charge of an advisory fee collection as text", async () => {
    asOfficer(officerWorld.feeCollectionId);

    expect(await screen.findByRole("heading", { name: "Advisory fee" }, { timeout: 3000 })).toBeInTheDocument();
    expect(screen.getByText("View the charge")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "View the charge" })).not.toBeInTheDocument();
  });
});

describe("TransactionDetailPage of a deal in units (adviser-portal-fund-dealing UD24)", () => {
  const path = `/transactions/${unitIssue().id}`;
  const show = (item: Record<string, unknown>, me: CurrentUser = feeUser()) => {
    stubBrowser(path);
    renderFees(me, [{ path: "/transactions/:id", element: <TransactionDetailPage /> }], path, (request) =>
      new URL(request.url).pathname === `/api${path}` ? json(item) : undefined);
    return screen.findByRole("heading", { name: "Unit dealing" });
  };
  const section = () => screen.getByRole("heading", { name: "Unit dealing" }).closest("section") as HTMLElement;

  it("shows the fund, the pricing day, the price, the units, the instruction and the Unit confirmation, and no Reverse", async () => {
    await show(unitIssue());

    expect(screen.getByText("Units issued")).toBeInTheDocument();
    expect(screen.getByText("Source: Application or redemption")).toBeInTheDocument();
    const text = Object.fromEntries([...section().querySelectorAll("dt")].map((label) => [label.textContent, label.nextElementSibling?.textContent]));
    expect(text).toEqual({ Fund: fundName, "Pricing day": "2026-12-24", "Price per unit": "1.0432 NZD", Units: "958.5889" });
    expect(within(section()).getByRole("link", { name: fundName })).toHaveAttribute("href", `/managed-funds/${fundId}`);
    expect(within(section()).getByRole("link", { name: "Instruction" })).toHaveAttribute("href", `/dealing-instructions/${instructionId}`);
    expect(within(section()).getByRole("button", { name: "Unit confirmation" })).toBeInTheDocument();
    expect(within(section()).getByText("Booked when the instruction was dealt, not on its pricing day.")).toBeInTheDocument();
    expect(screen.getByText("An issue or a cancellation of units is corrected by its fund.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
  });

  it("names the fund as text for an Adviser", async () => {
    await show(unitIssue({ type: "UnitCancellation" }), adviser());

    expect(screen.getByText("Units cancelled")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: fundName })).not.toBeInTheDocument();
    expect(within(section()).getByText(fundName)).toBeInTheDocument();
  });
});

describe("TransactionDetailPage of a pricing error (adviser-portal-fund-pricing-errors PE29 to PE31)", () => {
  const path = `/transactions/${unitIssue().id}`;
  const show = (item: Record<string, unknown>, me: CurrentUser = feeUser()) => {
    stubBrowser(path);
    renderFees(me, [{ path: "/transactions/:id", element: <TransactionDetailPage /> }], path, (request) =>
      new URL(request.url).pathname === `/api${path}` ? json(item) : undefined);
  };
  const section = async (name = "Pricing error compensation") => (await screen.findByRole("heading", { level: 2, name })).closest("section")!;
  const managedFundLinks = () => screen.queryAllByRole("link").filter((link) => link.getAttribute("href")!.startsWith("/managed-funds"));
  const corrected = "A compensation for a pricing error is corrected by its fund.";

  it("shows the units that were issued at no cost, with the notice and no Reverse", async () => {
    show(compensationIssue());

    const root = await section();
    expect(screen.getByText("Units issued")).toBeInTheDocument();
    expect(screen.getByText("Source: Pricing error compensation")).toBeInTheDocument();
    expect(within(root).getByRole("link", { name: fundName })).toHaveAttribute("href", `/managed-funds/${fundId}`);
    expect(within(root).getByRole("link", { name: "Open the pricing error" })).toHaveAttribute("href", errorPath);
    expect(within(root).getByRole("button", { name: "Notice" })).toBeInTheDocument();
    expect(
      within(root).getByText("These units were issued at no cost, for a pricing error of the fund: the units the account was short of."),
    ).toBeInTheDocument();
    expect(within(root).getByText(corrected)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
  });

  it("shows the deal of such an issue with no instruction, no unit confirmation and the currency of the unit", async () => {
    show(compensationIssue());

    const root = await section("Unit dealing");
    const price = within(root).getByText("Price per unit").parentElement!;
    expect(price).toHaveTextContent("1.0432 NZD");
    expect(within(root).queryByRole("link", { name: "Instruction" })).not.toBeInTheDocument();
    expect(within(root).queryByText(/unit confirmation/i)).not.toBeInTheDocument();
    expect(
      within(root).getByText(
        "Booked when the pricing error was applied. The pricing day is the day it was applied on, and the price is the published price of that day.",
      ),
    ).toBeInTheDocument();
    expect(within(root).queryByText("Booked when the instruction was dealt, not on its pricing day.")).not.toBeInTheDocument();
  });

  it("shows no dead link and no sentence of an instruction on another deal that has none", async () => {
    show(compensationIssue({ pricingErrorCompensation: null, source: { kind: "FundTax", id: "q-1" } }));

    const root = await section("Unit dealing");
    expect(within(root).queryByRole("link", { name: "Instruction" })).not.toBeInTheDocument();
    expect(within(root).queryByText(/^Booked when/)).not.toBeInTheDocument();
  });

  it("shows the money that was paid, and what it can do until the fund has paid it", async () => {
    show(unitCompensation());

    const root = await section();
    expect(screen.getByText("Compensation for a pricing error")).toBeInTheDocument();
    expect(
      within(root).getByText(
        "This money was paid for a pricing error of the fund. Until the fund has paid it into the client money account it can buy and cannot be withdrawn.",
      ),
    ).toBeInTheDocument();
    expect(within(root).getByText(corrected)).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Unit dealing" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
  });

  it("shows an Adviser the fund as text, the notice as a download and no link to a fund", async () => {
    show(unitCompensation(), adviser());

    const root = await section();
    expect(root).toHaveTextContent(fundName);
    expect(within(root).getByRole("button", { name: "Notice" })).toBeInTheDocument();
    expect(within(root).queryByText("Open the pricing error")).not.toBeInTheDocument();
    expect(managedFundLinks()).toEqual([]);
  });

  it("shows a ComplianceOfficer the state of the notice and no link to it", async () => {
    show(unitCompensation(), feeUser({ role: "complianceOfficer", name: "Morgan Reid" }));

    const root = await section();
    expect(within(root).getByText("Notice: Made")).toBeInTheDocument();
    expect(within(root).queryByRole("button")).not.toBeInTheDocument();
    expect(managedFundLinks()).toHaveLength(2);
  });

  it("shows the firm's payment into the fund, with the links to the fund and to the error (PE30)", async () => {
    const [leg] = unitIssue().cash;
    show(
      unitIssue({
        type: "TransferIn", source: { kind: "PricingErrorPayment", id: errorId }, unitDealing: null,
        cash: [{ ...leg, accountId: fundAccountId, customerId: null, customerName: null, ...ofFund, amount: 239.3 }],
        pricingErrorPayment: { managedFundId: fundId, pricingErrorId: errorId },
      }),
    );

    const root = await section("Pricing error payment");
    expect(within(root).getByText("The firm's payment into the fund for a pricing error.")).toBeInTheDocument();
    expect(within(root).getByRole("link", { name: "Fund" })).toHaveAttribute("href", `/managed-funds/${fundId}`);
    expect(within(root).getByRole("link", { name: "Pricing error" })).toHaveAttribute("href", errorPath);
    expect(screen.getByText("Source: Firm's payment for a pricing error")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
  });
});

describe("TransactionDetailPage of the tax of a fund (adviser-portal-fund-tax FT33, FT34)", () => {
  const path = `/transactions/${unitIssue().id}`;
  const show = (item: Record<string, unknown>, me: CurrentUser = feeUser()) => {
    stubBrowser(path);
    renderFees(me, [{ path: "/transactions/:id", element: <TransactionDetailPage /> }], path, (request) =>
      new URL(request.url).pathname === `/api${path}` ? json(item) : undefined);
  };
  const section = async (name: string) => (await screen.findByRole("heading", { level: 2, name })).closest("section")!;
  const hrefs = () => screen.queryAllByRole("link").map((link) => link.getAttribute("href")!);
  const grid = (root: Element) =>
    Object.fromEntries([...root.querySelectorAll("dt")].map((label) => [label.textContent, label.nextElementSibling?.textContent]));
  const quarterPage = `${T}/quarters/${quarterId}`;
  const officer = feeUser({ role: "complianceOfficer", name: "Morgan Reid" });

  it.each([
    ["cancelled for it", taxCancellation(), "Units cancelled for tax", "Units cancelled for the tax"],
    ["issued for a credit", taxIssue(), "Units issued for a tax credit", "Units issued for a tax credit"],
  ])("shows the units that were %s, with the quarter, the outcome and no Reverse", async (_case, item, type, outcome) => {
    show(item);

    const root = await section("Fund tax");
    expect(document.querySelector('[data-slot="badge"]')).toHaveTextContent(type);
    expect(screen.getByText("Source: Tax of a managed fund")).toBeInTheDocument();
    expect(grid(root)).toEqual({ Fund: fundName, Quarter: "2027-12-29 to 2027-12-31, tax year 2028", Outcome: outcome });
    expect(within(root).getByRole("link", { name: fundName })).toHaveAttribute("href", F);
    expect(within(root).getByRole("link", { name: "Tax of this account" })).toHaveAttribute("href", `/accounts/${holderId}/fund-tax`);
    expect(within(root).getByRole("link", { name: "Tax quarter" })).toHaveAttribute("href", `${quarterPage}?accountId=${holderId}`);
    expect(screen.queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
  });

  it("shows the deal with the sentence of the tax, no instruction and no unit confirmation", async () => {
    show(taxCancellation());

    const root = await section("Unit dealing");
    expect(grid(root)).toEqual({ Fund: fundName, "Pricing day": "2026-12-24", "Price per unit": "1.0432 NZD", Units: "125.5000" });
    expect(within(root).getByText("Booked when the tax was applied, not on its pricing day.")).toBeInTheDocument();
    expect(within(root).queryByText(/instruction was dealt|pricing error/)).not.toBeInTheDocument();
    expect(within(root).queryByText(/unit confirmation/i)).not.toBeInTheDocument();
    expect(within(root).queryByRole("link", { name: "Instruction" })).not.toBeInTheDocument();
    expect(hrefs().filter((href) => href.includes("dealing-instructions"))).toEqual([]);
  });

  it("gives a ComplianceOfficer the link to the quarter", async () => {
    show(taxCancellation(), officer);
    expect(within(await section("Fund tax")).getByRole("link", { name: "Tax quarter" })).toBeInTheDocument();
  });

  it("gives an Adviser the fund as text and the tax of the account, and no link to a fund", async () => {
    show(taxCancellation(), adviser());

    const root = await section("Fund tax");
    expect(root).toHaveTextContent(fundName);
    expect(within(root).getByRole("link", { name: "Tax of this account" })).toBeInTheDocument();
    expect(within(root).queryByText("Tax quarter")).not.toBeInTheDocument();
    expect(hrefs().filter((href) => href.startsWith("/managed-funds"))).toEqual([]);
  });

  const paid = "The tax of a quarter that the fund paid to Inland Revenue, recorded from a line of the fund's bank account.";
  const refunded = "A refund of the tax of a quarter from Inland Revenue, recorded from a line of the fund's bank account.";
  const bank = { valueDate: "2028-01-20", reference: "IRD 2028Q3", payerName: "Inland Revenue", payerAccount: "****0001" };

  it.each([
    ["a payment", taxPaymentTransaction(), "Payment", paid, refunded],
    ["a refund", taxPaymentTransaction({ type: "TransferIn", payment: null, bankReceipt: bank }), "Bank receipt", refunded, paid],
  ])("shows %s with its sentence, the details of the bank, the quarter and no Reverse", async (_case, item, ofBank, sentence, other) => {
    show(item);

    const root = await section("Fund tax payment");
    expect(within(root).getByText(sentence)).toBeInTheDocument();
    expect(screen.queryByText(other)).not.toBeInTheDocument();
    expect(within(root).getByText("A recorded tax payment is corrected by an adjustment.")).toBeInTheDocument();
    expect(within(root).getByRole("link", { name: "Quarter 3 of tax year 2028" })).toHaveAttribute("href", quarterPage);
    expect(root).not.toHaveTextContent(/120\.53|difference/);
    expect(await section(ofBank)).toHaveTextContent("IRD 2028Q3");
    expect(screen.getByText("Source: Tax payment of a managed fund")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
  });

  it("names every quarter of one payment with its amount, and the difference with its reason", async () => {
    const other = "9c1b7c52-9a40-4d18-b6f3-0c5d2e8a7f42";
    show(taxPaymentTransaction({
      fundTaxPayment: {
        managedFundId: fundId, difference: -0.34, differenceReason: "Interest of Inland Revenue.",
        quarters: [
          { fundTaxQuarterId: quarterId, taxYear: 2028, quarter: 3, amount: 120.53 },
          { fundTaxQuarterId: other, taxYear: 2028, quarter: 4, amount: -51.87 },
        ],
      },
    }));

    const root = await section("Fund tax payment");
    expect(within(root).getAllByRole("listitem").map((item) => item.textContent)).toEqual([
      "Quarter 3 of tax year 2028: 120.53 NZD", "Quarter 4 of tax year 2028: -51.87 NZD",
    ]);
    expect(within(root).getByRole("link", { name: "Quarter 4 of tax year 2028" })).toHaveAttribute("href", `${T}/quarters/${other}`);
    expect(root).toHaveTextContent("The bank's line has a difference of 0.34 NZD from these amounts: Interest of Inland Revenue.");
  });

  it("has neither section on another deal in units", async () => {
    show(unitIssue());

    await section("Unit dealing");
    expect(screen.queryByRole("heading", { name: /^Fund tax/ })).not.toBeInTheDocument();
  });
});
