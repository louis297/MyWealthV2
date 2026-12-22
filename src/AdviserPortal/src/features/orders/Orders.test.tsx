import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { CloseAccountPage } from "@/features/accountClosures/CloseAccountPage";
import { OrderDetailPage } from "@/features/orders/OrderDetailPage";
import { OrdersListPage } from "@/features/orders/OrdersListPage";
import { CreateFxConversionPage } from "@/features/transactions/CreateFxConversionPage";
import { CreateInternalTransferPage } from "@/features/transactions/CreateInternalTransferPage";
import { TransactionDetailPage } from "@/features/transactions/TransactionDetailPage";
import { WithdrawPage } from "@/features/withdrawals/WithdrawPage";
import { ShellLayout } from "@/layouts/ShellLayout";
import { chooseOption, openSelect } from "@/test/chooseOption";
import { adviser, feeUser, json, problem, renderFees, requestsTo, stubBrowser } from "@/test/fees";
import { numericColumns, numericOnly } from "@/test/numeric";
import { filterBar } from "@/test/fieldWidths";
import { accountPageRoute, openAccountTab } from "@/test/accountPage";

const accountId = "aaaaaaaa-0000-0000-0000-000000000001";
const customerId = "cccccccc-0000-0000-0000-000000000001";
const orderId = "99999999-0000-0000-0000-000000000001";
const acmeId = "11111111-0000-0000-0000-000000000001";
const transactionId = "88888888-0000-0000-0000-000000000001";
const me = feeUser();

const account = {
  id: accountId,
  tenantId: "22222222-2222-2222-2222-222222222222",
  customerId,
  name: "Managed portfolio",
  type: "Brokerage",
  custodyMode: "Custodial",
  currency: "USD",
  depositReference: "K7M3Q9PXB",
  cashBalance: 6200,
  reservedCash: 1055.25,
  availableCash: 5144.75,
  unsettledCash: 2000,
  withdrawableCash: 3144.75,
  status: "Open",
  isActive: true,
  rowVersion: "AAAA",
};

const holding = {
  id: "hhhhhhhh-0000-0000-0000-000000000001",
  accountId,
  instrumentId: acmeId,
  symbol: "ACME.SIM",
  name: "Acme Holdings",
  quantity: 100,
  cost: 9000,
  costCurrency: "USD",
  reservedQuantity: 40,
  availableQuantity: 60,
};

function order(overrides: Record<string, unknown> = {}) {
  return {
    id: orderId,
    accountId,
    customerId,
    instrument: { id: acmeId, symbol: "ACME.SIM", name: "Acme Holdings" },
    side: "Buy",
    type: "Market",
    timeInForce: "Day",
    quantity: 10,
    filledQuantity: 0,
    openQuantity: 10,
    currency: "USD",
    referencePrice: 100,
    referencePriceDate: "2026-11-23",
    priceLimit: 105,
    reservedCash: 1055.25,
    reservedQuantity: 0,
    averagePrice: null,
    status: "Working",
    memo: "Monthly top-up",
    placedBy: { id: "eeeeeeee-0000-0000-0000-000000000001", name: "Ann Adviser" },
    placedAt: "2026-11-23T02:10:00Z",
    send: { attempts: 1, lastAttemptAt: "2026-11-23T02:11:00Z", lastFailure: null, acceptedAt: "2026-11-23T02:11:00Z" },
    rejectReason: null,
    cancelRequest: null,
    closedAt: null,
    closeReason: null,
    rowVersion: "AAAB",
    ...overrides,
  };
}

const fill = {
  id: "ffffffff-0000-0000-0000-000000000001",
  quantity: 4,
  price: 100.12,
  tradeDate: "2026-11-23",
  settlementDate: "2026-11-25",
  brokerReference: "CN-1",
  status: "Posted",
  holdReason: null,
  transactionId,
  postedAt: "2026-11-23T02:13:00Z",
  settledAt: null,
};

const page = (items: unknown[]) => json({ items, page: 1, pageSize: 20, totalCount: items.length });

async function body(request: Request) {
  return JSON.parse(await request.clone().text());
}

describe("Orders navigation (orders D71)", () => {
  beforeEach(() => stubBrowser("/dashboard"));

  it.each([["a TenantAdmin", feeUser()], ["an Adviser", adviser()]])("shows Orders to %s", async (_, user) => {
    renderFees(user, [{ path: "/dashboard", element: <ShellLayout /> }], "/dashboard");
    expect(await screen.findByRole("link", { name: /^Orders/ })).toHaveAttribute("href", "/orders");
  });
});

describe("OrdersListPage (orders D71, D73)", () => {
  const routes = [{ path: "/orders", element: <OrdersListPage /> }];

  beforeEach(() => stubBrowser("/orders"));

  function serve(items: unknown[], waiting: unknown[] = [], cancel?: () => Response) {
    return (request: Request) => {
      const url = new URL(request.url);
      if (request.method === "POST") {
        return cancel?.() ?? new Response(null, { status: 204 });
      }
      if (url.pathname === "/api/orders") {
        return page(url.searchParams.get("pendingFill") === "true" ? waiting : items);
      }
      if (url.pathname === `/api/accounts/${accountId}`) {
        return json(account);
      }
      return undefined;
    };
  }

  it("lists the open orders by default, with the labels, Cancelling and Needs attention", async () => {
    const partly = order({ id: "99999999-0000-0000-0000-000000000002", status: "PartlyFilled", filledQuantity: 4, side: "Sell" });
    const cancelling = order({
      id: "99999999-0000-0000-0000-000000000003",
      status: "Placed",
      cancelRequest: { by: null, at: "2026-11-23T03:00:00Z", note: null },
    });
    const { requests } = renderFees(me, routes, "/orders", serve([order(), partly, cancelling], [partly]));

    expect(await screen.findByText("At the broker")).toBeInTheDocument();
    const list = new URL(requestsTo(requests, "GET", "/orders")[0].url);
    expect(list.searchParams.get("status")).toBe("Placed,Working,PartlyFilled");
    expect(list.searchParams.get("pendingFill")).toBeNull();
    const table = screen.getByRole("table", { name: "Orders" });
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
      "Placed", "Customer", "Account", "Side", "Instrument", "Quantity", "Filled", "Status", "Placed by", "Actions",
    ]);
    const rows = within(table).getAllByRole("row").slice(1);
    expect(within(rows[0]).getByRole("link")).toHaveAttribute("href", `/orders/${orderId}`);
    expect(within(rows[0]).getByText("Ann Adviser")).toBeInTheDocument();
    expect(await within(rows[0]).findByText("Managed portfolio")).toBeInTheDocument();
    expect(within(rows[1]).getByText("Partly filled")).toBeInTheDocument();
    expect(await within(rows[1]).findByText("Needs attention")).toBeInTheDocument();
    expect(within(rows[0]).queryByText("Needs attention")).not.toBeInTheDocument();
    expect(within(rows[2]).getByText("Sending to the broker")).toBeInTheDocument();
    expect(within(rows[2]).getByText("Cancelling")).toBeInTheDocument();
    // D73: Cancel is offered on an open order with no cancel request.
    expect(within(rows[0]).getByRole("button", { name: "Cancel" })).toBeInTheDocument();
    expect(within(rows[2]).queryByRole("button", { name: "Cancel" })).not.toBeInTheDocument();
  });

  it("gives each status its word and tone, Needs attention a badge of tone attention, and Quantity and Filled numeric (visual language VL6)", async () => {
    const statuses = [
      ["Placed", "Sending to the broker", "progress"],
      ["Working", "At the broker", "progress"],
      ["PartlyFilled", "Partly filled", "progress"],
      ["Filled", "Filled", "done"],
      ["Rejected", "Refused by the broker", "failed"],
      ["Cancelled", "Cancelled", "neutral"],
      ["Expired", "Expired", "neutral"],
    ];
    const items = statuses.map(([status], index) =>
      order({ id: `99999999-0000-0000-0000-00000000010${index}`, status, quantity: 1250, filledQuantity: 4 }));
    renderFees(me, routes, "/orders", serve(items, [items[2]]));

    const table = await screen.findByRole("table", { name: "Orders" });
    expect(await within(table).findByText("Expired")).toBeInTheDocument();
    const rows = within(table).getAllByRole("row").slice(1);
    statuses.forEach(([, word, tone], index) => {
      expect(within(rows[index]).getByText(word)).toHaveAttribute("data-tone", tone);
    });
    expect(await within(rows[2]).findByText("Needs attention")).toHaveAttribute("data-tone", "attention");
    for (const name of ["Quantity", "Filled"]) {
      expect(within(table).getByRole("columnheader", { name })).toHaveClass("text-right", "tabular-nums");
    }
    expect(within(rows[0]).getByRole("cell", { name: "1250" })).toHaveClass("text-right", "tabular-nums");
    expect(within(rows[0]).getByRole("cell", { name: "4" })).toHaveClass("text-right", "tabular-nums");
  });

  it.each([
    ["Needs attention", null, "true"],
    ["All", null, null],
    ["Rejected", "Rejected", null],
  ])("filters by %s", async (label, status, pendingFill) => {
    const rejected = order({ status: "Rejected" });
    const { requests } = renderFees(me, routes, "/orders", serve([rejected], [rejected]));

    await chooseOption("Status", label);

    await waitFor(() => {
      const last = new URL(requestsTo(requests, "GET", "/orders").filter(
        (request) => (new URL(request.url).searchParams.get("pendingFill") === "true") === (pendingFill === "true"),
      ).at(-1)!.url);
      expect(last.searchParams.get("status")).toBe(status);
      expect(last.searchParams.get("pendingFill")).toBe(pendingFill);
    });
    expect(await screen.findByText("Refused by the broker")).toBeInTheDocument();
  });

  it("has its status filter standard in the filter bar (adviser-portal-control-widths CW3)", async () => {
    renderFees(me, routes, "/orders", serve([]));

    await screen.findByLabelText("Status");
    expect(filterBar(document.body)).toEqual({ wrapped: [], notStandard: {} });
  });
  it("offers every filter of D71", async () => {
    renderFees(me, routes, "/orders", serve([]));

    await openSelect("Status");
    expect(screen.getAllByRole("option").map((option) => option.textContent?.trim()))
      .toEqual(["Open", "Filled", "Cancelled", "Rejected", "Expired", "Needs attention", "All"]);
  });

  it("cancels from the list with the order's rowVersion", async () => {
    const { requests } = renderFees(me, routes, "/orders", serve([order()]));

    fireEvent.click(await screen.findByRole("button", { name: "Cancel" }));
    expect(await screen.findByText("If the broker has already filled part of this order, that part stays.")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Cancel order" }));

    await waitFor(() => expect(requestsTo(requests, "POST", `/orders/${orderId}/cancel`)).toHaveLength(1));
    expect(await body(requestsTo(requests, "POST", `/orders/${orderId}/cancel`)[0])).toEqual({ note: null, rowVersion: "AAAB" });
  });
});

describe("OrderDetailPage (orders D72, D73)", () => {
  const routes = [{ path: "/orders/:id", element: <OrderDetailPage /> }];

  beforeEach(() => stubBrowser(`/orders/${orderId}`));

  function serve(item: () => unknown, cancel?: () => Response) {
    return (request: Request) => {
      const url = new URL(request.url);
      if (request.method === "POST") {
        return cancel?.() ?? new Response(null, { status: 204 });
      }
      if (url.pathname === `/api/orders/${orderId}`) {
        return json(item());
      }
      if (url.pathname === `/api/accounts/${accountId}`) {
        return json(account);
      }
      return undefined;
    };
  }

  it("shows the price limit, what the order reserves, the send attempts and the fills", async () => {
    const settled = { ...fill, id: "ffffffff-0000-0000-0000-000000000002", quantity: 2, settledAt: "2026-11-25T00:10:00Z", brokerReference: "CN-2" };
    const item = order({
      status: "PartlyFilled",
      filledQuantity: 6,
      averagePrice: 100.12,
      send: { attempts: 2, lastAttemptAt: "2026-11-23T02:11:00Z", lastFailure: "Timeout", acceptedAt: null },
      fills: [fill, settled],
    });
    renderFees(me, routes, `/orders/${orderId}`, serve(() => item));

    expect(await screen.findByRole("heading", { name: "Buy 10 ACME.SIM" })).toBeInTheDocument();
    expect(screen.getByText("The broker may buy up to 105.00")).toBeInTheDocument();
    expect(screen.getByText("1,055.25 USD")).toBeInTheDocument();
    expect(screen.getByText("6 of 10")).toBeInTheDocument();
    expect(screen.getByText("2 attempts")).toBeInTheDocument();
    expect(screen.getByText(/^Last failure: Broker did not answer in time/)).toBeInTheDocument();
    expect(screen.getByText("Monthly top-up")).toBeInTheDocument();
    const fills = screen.getByRole("table", { name: "Fills" });
    expect(within(fills).getAllByRole("columnheader").map((cell) => cell.textContent))
      .toEqual(["Trade date", "Quantity", "Price", "Settlement", "Contract note", "Status", "Documents"]);
    const rows = within(fills).getAllByRole("row").slice(1);
    expect(within(rows[0]).getByText("Settles 25 Nov")).toBeInTheDocument();
    expect(within(rows[0]).getByText("CN-1")).toBeInTheDocument();
    expect(within(rows[0]).getByRole("link", { name: "Booked" })).toHaveAttribute("href", `/transactions/${transactionId}`);
    expect(within(rows[1]).getByText("Settled 25 Nov")).toBeInTheDocument();
    expect(screen.queryByText(/Correct the account with an adjustment/)).not.toBeInTheDocument();
  });

  it("shows the row Advice with a link to the record only when the order names one (adviser-portal-advice-records AR21)", async () => {
    const adviceRecord = { id: "0d3b7a51-9c2e-4f80-8a16-5e4d2c7b9f03", title: "Investing your savings", givenOn: "2026-12-29" };
    renderFees(me, routes, `/orders/${orderId}`, serve(() => order({ adviceRecord })));

    expect(await screen.findByRole("link", { name: "Investing your savings of 2026-12-29" })).toHaveAttribute(
      "href",
      `/customers/${order().customerId}/advice/records/${adviceRecord.id}`,
    );
    expect(screen.getByText("Advice")).toBeInTheDocument();
    cleanup();
    renderFees(me, routes, `/orders/${orderId}`, serve(() => order({ adviceRecord: null })));

    expect(await screen.findByRole("heading", { name: "Buy 10 ACME.SIM" })).toBeInTheDocument();
    expect(screen.queryByText("Advice")).not.toBeInTheDocument();
  });

  it("has numeric cells in the quantity and the price of the fills (adviser-portal-page-pass PP4)", async () => {
    renderFees(me, routes, `/orders/${orderId}`, serve(() => order({ status: "PartlyFilled", filledQuantity: 4, fills: [fill] })));

    const fills = await screen.findByRole("table", { name: "Fills" });
    expect(numericColumns(fills)).toEqual(numericOnly(["Quantity", "Price"]));
  });

  it("shows a sell's limit and reserved quantity, the reject reason and a cancel request by the platform", async () => {
    const item = order({
      side: "Sell",
      priceLimit: 95,
      reservedCash: 0,
      reservedQuantity: 10,
      status: "Rejected",
      rejectReason: "MarketClosed",
      cancelRequest: { by: null, at: "2026-11-23T03:00:00Z", note: "Corporate action" },
      fills: [],
    });
    renderFees(me, routes, `/orders/${orderId}`, serve(() => item));

    expect(await screen.findByText("The broker may sell down to 95.00")).toBeInTheDocument();
    expect(screen.getByText("10 ACME.SIM")).toBeInTheDocument();
    expect(screen.getByText("The market is closed")).toBeInTheDocument();
    expect(screen.getByText(/by the platform$/)).toBeInTheDocument();
    expect(screen.getByText("Corporate action")).toBeInTheDocument();
    expect(screen.getByText("No fills.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Cancel order" })).not.toBeInTheDocument();
  });

  it.each([
    ["a TenantAdmin", feeUser(), true],
    ["an Adviser", adviser(), false],
  ])("shows a waiting fill with its reason, and how to correct it to %s only when a firm administrator", async (_, user, hint) => {
    const waiting = { ...fill, status: "Pending", holdReason: "InsufficientCash", transactionId: null, postedAt: null };
    renderFees(user, routes, `/orders/${orderId}`, serve(() => order({ fills: [waiting] })));

    expect(await screen.findByText("Waiting: Not enough cash")).toBeInTheDocument();
    expect(screen.getByText("Needs attention")).toBeInTheDocument();
    const sentence = "Correct the account with an adjustment. The platform books the fill on its next run.";
    expect(screen.queryAllByText(sentence)).toHaveLength(hint ? 1 : 0);
  });

  it("cancels with a note, shows the sentence of a 400 and says so when the order has changed", async () => {
    let answer = problem(400, { errors: { Status: ["A cancel was already requested for this order."] } });
    const { requests } = renderFees(me, routes, `/orders/${orderId}`, serve(() => order({ fills: [] }), () => answer.clone()));

    fireEvent.click(await screen.findByRole("button", { name: "Cancel order" }));
    expect(await screen.findByText("If the broker has already filled part of this order, that part stays.")).toBeInTheDocument();
    fireEvent.change(screen.getByLabelText("Note"), { target: { value: "Wrong quantity" } });
    const confirm = within(screen.getByRole("dialog")).getByRole("button", { name: "Cancel order" });
    fireEvent.click(confirm);

    expect(await screen.findByText("A cancel was already requested for this order.")).toBeInTheDocument();
    expect(await body(requestsTo(requests, "POST", `/orders/${orderId}/cancel`)[0]))
      .toEqual({ note: "Wrong quantity", rowVersion: "AAAB" });

    answer = problem(409, { code: "stale_row_version" });
    fireEvent.click(confirm);
    expect(await screen.findByText("This order has changed.")).toBeInTheDocument();
  });
});

describe("Trade documents on the order page (adviser-portal-reports D126)", () => {
  const routes = [{ path: "/orders/:id", element: <OrderDetailPage /> }];
  const confirmationId = "dddddddd-0000-0000-0000-000000000001";
  const noticeId = "dddddddd-0000-0000-0000-000000000002";

  beforeEach(() => stubBrowser(`/orders/${orderId}`));

  const withDocuments = (id: string, confirmation: unknown, cancellation: unknown = null) =>
    ({ ...fill, id, documents: { confirmation, cancellation } });

  function serve(item: () => unknown, retry: () => Response = () => json({ id: "dddddddd-0000-0000-0000-000000000009" }, 202)) {
    return (request: Request) => {
      const url = new URL(request.url);
      if (request.method === "POST" && url.pathname.endsWith("/retry")) {
        return retry();
      }
      if (url.pathname === `/api/orders/${orderId}`) {
        return json(item());
      }
      if (url.pathname === `/api/accounts/${accountId}`) {
        return json(account);
      }
      if (url.pathname.endsWith("/download")) {
        return new Response(new Blob(["%PDF"]), { status: 200, headers: { "Content-Type": "application/pdf" } });
      }
      return undefined;
    };
  }

  const fills = [
    withDocuments("ffffffff-0000-0000-0000-000000000001", { executionId: confirmationId, status: "Succeeded" }, { executionId: noticeId, status: "Queued" }),
    withDocuments("ffffffff-0000-0000-0000-000000000002", { executionId: "dddddddd-0000-0000-0000-000000000003", status: "Running" }),
    withDocuments("ffffffff-0000-0000-0000-000000000003", { executionId: "dddddddd-0000-0000-0000-000000000004", status: "Failed" }),
    withDocuments("ffffffff-0000-0000-0000-000000000004", null),
  ];

  it("shows the documents of each fill at each status, and nothing for a fill with neither", async () => {
    renderFees(adviser(), routes, `/orders/${orderId}`, serve(() => order({ status: "Filled", fills })));

    const table = await screen.findByRole("table", { name: "Fills" });
    const cells = within(table).getAllByRole("row").slice(1).map((row) => within(row).getAllByRole("cell").at(-1)!);
    expect(within(cells[0]).getByRole("button", { name: "Confirmation" })).toBeInTheDocument();
    expect(cells[0]).toHaveTextContent("Cancellation notice: Being made");
    expect(cells[1]).toHaveTextContent("Confirmation: Being made");
    expect(cells[2]).toHaveTextContent("Confirmation: Could not be made");
    expect(cells[3].textContent).toBe("");
    // An Adviser does not have a document made again.
    expect(screen.queryByRole("button", { name: "Make again" })).not.toBeInTheDocument();
  });

  it("downloads a document that was made", async () => {
    const createObjectURL = vi.fn((_blob: Blob) => "blob:confirmation");
    Object.defineProperty(URL, "createObjectURL", { configurable: true, value: createObjectURL });
    const { requests } = renderFees(adviser(), routes, `/orders/${orderId}`, serve(() => order({ status: "Filled", fills })));

    fireEvent.click(await screen.findByRole("button", { name: "Confirmation" }));

    await waitFor(() => expect(createObjectURL).toHaveBeenCalled());
    expect(requestsTo(requests, "GET", `/reports/executions/${confirmationId}/download`)).toHaveLength(1);
  });

  it("has a TenantAdmin make a failed document again and reads the order again", async () => {
    let retried = false;
    const { requests } = renderFees(me, routes, `/orders/${orderId}`, serve(
      () => order({ status: "Filled", fills: retried ? [withDocuments(fill.id, { executionId: "dddddddd-0000-0000-0000-000000000009", status: "Queued" })] : [fills[2]] }),
      () => {
        retried = true;
        return json({ id: "dddddddd-0000-0000-0000-000000000009" }, 202);
      }));

    fireEvent.click(await screen.findByRole("button", { name: "Make again" }));

    expect(await screen.findByText("Confirmation: Being made")).toBeInTheDocument();
    expect(requestsTo(requests, "POST", "/reports/executions/dddddddd-0000-0000-0000-000000000004/retry")).toHaveLength(1);
    expect(requestsTo(requests, "GET", `/orders/${orderId}`).length).toBeGreaterThanOrEqual(2);
  });

  it("shows the sentence of a 400 at the button", async () => {
    renderFees(me, routes, `/orders/${orderId}`, serve(
      () => order({ status: "Filled", fills: [fills[2]] }),
      () => problem(400, { errors: { Status: ["This trade was cancelled by the broker."] } })));

    fireEvent.click(await screen.findByRole("button", { name: "Make again" }));

    expect(await screen.findByText("This trade was cancelled by the broker.")).toBeInTheDocument();
  });
});

describe("Account page with orders (orders D69, D74)", () => {
  const routes = [accountPageRoute];

  beforeEach(() => stubBrowser(`/accounts/${accountId}`));

  const trade = {
    id: transactionId,
    tenantId: account.tenantId,
    type: "Sell",
    source: { kind: "OrderFill", id: orderId },
    cash: [{ accountId, customerId, amount: 2000, currency: "USD", role: "Principal", fee: null }],
    bookedAt: "2026-11-23T02:13:00Z",
    rowVersion: "AAAA",
    security: [],
    execution: {
      orderId, fillId: fill.id, price: 100.12, tradeDate: "2026-11-23", settlementDate: "2026-11-25", brokerReference: "CN-1", settledAt: null,
    },
  };

  function serve(request: Request) {
    const url = new URL(request.url);
    if (url.pathname === `/api/accounts/${accountId}/holdings`) {
      return json({ items: [holding] });
    }
    if (url.pathname === `/api/accounts/${accountId}`) {
      return json(account);
    }
    if (url.pathname === "/api/orders") {
      return page(url.searchParams.get("pendingFill") === "true" ? [] : [order()]);
    }
    if (url.pathname === "/api/transactions") {
      return page([trade]);
    }
    return undefined;
  }

  it("shows the cash figures, the reserved quantity, the open orders and Place order", async () => {
    const { requests } = renderFees(me, routes, `/accounts/${accountId}`, serve);

    await screen.findByText("Reserved", { selector: "dt" });
    for (const [label, value] of [
      ["Reserved", "1,055.25 USD"], ["Available", "5,144.75 USD"], ["Not settled", "2,000.00 USD"], ["Available to withdraw", "3,144.75 USD"],
    ]) {
      expect(screen.getByText(label, { selector: "dt" }).nextElementSibling).toHaveTextContent(value);
    }
    const orders = await screen.findByRole("table", { name: "Orders" });
    expect(within(orders).getByText("At the broker")).toBeInTheDocument();
    expect(within(orders).queryByText("Customer")).not.toBeInTheDocument();
    const list = new URL(requestsTo(requests, "GET", "/orders")[0].url);
    expect(list.searchParams.get("accountId")).toBe(accountId);
    // D74: a fill that has not settled, and no hand reverse of it.
    await openAccountTab("Holdings");
    // Page structure "Actions": Place order is on the tab Holdings, and no hand Buy or Sell is offered.
    expect(await screen.findByRole("link", { name: "Place order" })).toHaveAttribute("href", `/accounts/${accountId}/order`);
    expect(screen.queryByRole("link", { name: "Buy" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Sell" })).not.toBeInTheDocument();
    expect(within(await screen.findByRole("table", { name: "Holdings" })).getByText("40 reserved")).toBeInTheDocument();
    await openAccountTab("Activity");
    const activity = await screen.findByRole("table", { name: "Activity" });
    expect(await within(activity).findByText("Settles 25 Nov")).toBeInTheDocument();
    expect(within(activity).queryByRole("button", { name: /Reverse/ })).not.toBeInTheDocument();
  });
});

describe("Transaction page of a fill (orders D74)", () => {
  beforeEach(() => stubBrowser(`/transactions/${transactionId}`));

  it.each([
    [null, "2026-11-25 (Not settled yet)"],
    ["2026-11-25T00:10:00Z", "2026-11-25 (Settled 25 Nov)"],
  ])("shows the Trade section, the source Order and no Reverse (settled at %s)", async (settledAt, settlement) => {
    renderFees(me, [{ path: "/transactions/:id", element: <TransactionDetailPage /> }], `/transactions/${transactionId}`, (request) =>
      new URL(request.url).pathname === `/api/transactions/${transactionId}`
        ? json({
          id: transactionId,
          tenantId: account.tenantId,
          type: "Buy",
          source: { kind: "OrderFill", id: orderId },
          cash: [],
          bookedAt: "2026-11-23T02:13:00Z",
          rowVersion: "AAAA",
          security: [],
          execution: {
            orderId, fillId: fill.id, price: 100.12, tradeDate: "2026-11-23", settlementDate: "2026-11-25", brokerReference: "CN-1", settledAt,
          },
        })
        : undefined);

    expect(await screen.findByText("Source: Order")).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Trade" })).toBeInTheDocument();
    expect(screen.getByText("100.12")).toBeInTheDocument();
    expect(screen.getByText("2026-11-23")).toBeInTheDocument();
    expect(screen.getByText(settlement)).toBeInTheDocument();
    expect(screen.getByText("CN-1")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "View the order" })).toHaveAttribute("href", `/orders/${orderId}`);
    expect(screen.queryByRole("button", { name: /Reverse/ })).not.toBeInTheDocument();
  });
});

describe("Trade documents on the transaction page (adviser-portal-reports D127)", () => {
  beforeEach(() => stubBrowser(`/transactions/${transactionId}`));

  it.each([["the fill", "Buy"], ["its Reversal", "Reversal"]])("shows the line Documents on %s", async (_, type) => {
    renderFees(me, [{ path: "/transactions/:id", element: <TransactionDetailPage /> }], `/transactions/${transactionId}`, (request) =>
      new URL(request.url).pathname === `/api/transactions/${transactionId}`
        ? json({
          id: transactionId,
          tenantId: account.tenantId,
          type,
          source: { kind: "OrderFill", id: orderId },
          cash: [],
          bookedAt: "2026-11-23T02:13:00Z",
          rowVersion: "AAAA",
          security: [],
          execution: {
            orderId, fillId: fill.id, price: 100.12, tradeDate: "2026-11-23", settlementDate: "2026-11-25", brokerReference: "CN-1",
            settledAt: null, brokenAt: "2026-11-24T01:00:00Z",
            documents: {
              confirmation: { executionId: "dddddddd-0000-0000-0000-000000000001", status: "Succeeded" },
              cancellation: { executionId: "dddddddd-0000-0000-0000-000000000002", status: "Failed" },
            },
          },
        })
        : undefined);

    expect(await screen.findByText("Documents")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Confirmation" })).toBeInTheDocument();
    expect(screen.getByText("Cancellation notice: Could not be made")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Make again" })).toBeInTheDocument();
  });

  it("shows no line Documents when the fill has neither", async () => {
    renderFees(me, [{ path: "/transactions/:id", element: <TransactionDetailPage /> }], `/transactions/${transactionId}`, (request) =>
      new URL(request.url).pathname === `/api/transactions/${transactionId}`
        ? json({
          id: transactionId, tenantId: account.tenantId, type: "Buy", source: { kind: "OrderFill", id: orderId }, cash: [],
          bookedAt: "2026-11-23T02:13:00Z", rowVersion: "AAAA", security: [],
          execution: {
            orderId, fillId: fill.id, price: 100.12, tradeDate: "2026-11-23", settlementDate: "2026-11-25", brokerReference: "CN-1",
            settledAt: null, documents: { confirmation: null, cancellation: null },
          },
        })
        : undefined);

    expect(await screen.findByRole("heading", { name: "Trade" })).toBeInTheDocument();
    expect(screen.queryByText("Documents")).not.toBeInTheDocument();
  });
});

describe("Withdrawable cash (orders D75)", () => {
  beforeEach(() => stubBrowser(`/accounts/${accountId}/withdraw`));

  it("shows what can be withdrawn and the part that settles later on the Withdraw form", async () => {
    renderFees(me, [{ path: "/accounts/:id/withdraw", element: <WithdrawPage /> }], `/accounts/${accountId}/withdraw`, (request) => {
      const url = new URL(request.url);
      if (url.pathname === `/api/accounts/${accountId}`) {
        return json(account);
      }
      return url.pathname === "/api/nominated-bank-accounts" ? page([{ id: "p", bankName: "ANZ", accountName: "J Smith", accountNumber: "06-0123-0456789-00" }]) : undefined;
    });

    expect(await screen.findByText("Available to withdraw 3,144.75 USD")).toBeInTheDocument();
    expect(screen.getByText("2,000.00 USD from sales settles later.")).toBeInTheDocument();
  });

  it.each([
    ["transfer", <CreateInternalTransferPage key="transfer" />],
    ["convert", <CreateFxConversionPage key="convert" />],
  ])("shows the same figure on the %s form of a Custodial from account", async (path, element) => {
    renderFees(me, [{ path: `/accounts/:id/${path}`, element }], `/accounts/${accountId}/${path}`, (request) => {
      const url = new URL(request.url);
      if (url.pathname === `/api/accounts/${accountId}`) {
        return json(account);
      }
      return url.pathname === "/api/accounts" ? page([account]) : undefined;
    });

    expect(await screen.findByText("Available to withdraw 3,144.75 USD")).toBeInTheDocument();
    expect(screen.getByText("2,000.00 USD from sales settles later.")).toBeInTheDocument();
  });

  it("shows the two refusals of orders on the Close account page", async () => {
    renderFees(me, [{ path: "/accounts/:id/close", element: <CloseAccountPage /> }], `/accounts/${accountId}/close`, (request) => {
      const url = new URL(request.url);
      if (url.pathname === `/api/accounts/${accountId}/holdings`) {
        return json({ items: [] });
      }
      if (url.pathname === `/api/accounts/${accountId}`) {
        return json(account);
      }
      if (url.pathname === "/api/orders") {
        return page([order()]);
      }
      return url.pathname === "/api/withdrawals" || url.pathname === "/api/nominated-bank-accounts" ? page([]) : undefined;
    });

    expect(await screen.findByText("Open orders must be filled, cancelled or expired before the account can be closed.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "View the order" })).toHaveAttribute("href", `/orders/${orderId}`);
    expect(screen.getByText("Trades must settle before the account can be closed.")).toBeInTheDocument();
  });
});
