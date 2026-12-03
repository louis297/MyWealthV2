import { fireEvent, screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { PlaceOrderPage } from "@/features/orders/PlaceOrderPage";
import { chooseOption } from "@/test/chooseOption";
import { feeUser, json, problem, renderFees, requestsTo, stubBrowser } from "@/test/fees";

// adviser-portal-place-order PO1–PO18, with the account of its worked example: Mia Robinson's Custodial account
// "US shares", a Brokerage account in USD, which holds 100 ACME.SIM (40 reserved by a sell) and 25 GLOBEX.SIM.

const accountId = "aaaaaaaa-0000-0000-0000-000000000001";
const customerId = "cccccccc-0000-0000-0000-000000000001";
const orderId = "99999999-0000-0000-0000-000000000001";
const acmeId = "11111111-0000-0000-0000-000000000001";
const kiwiId = "11111111-0000-0000-0000-000000000002";
const globexId = "11111111-0000-0000-0000-000000000003";
const tenantId = "22222222-2222-2222-2222-222222222222";
const me = feeUser();
const path = `/accounts/${accountId}/order`;

const account = {
  id: accountId,
  tenantId,
  customerId,
  customerName: "Mia Robinson",
  name: "US shares",
  type: "Brokerage",
  custodyMode: "Custodial",
  currency: "USD",
  depositReference: "K7M3Q9PXB",
  cashBalance: 5400,
  reservedCash: 400,
  availableCash: 5000,
  unsettledCash: 0,
  withdrawableCash: 5000,
  unpaidAdvisoryFee: 0,
  status: "Open",
  isActive: true,
  rowVersion: "AAAA",
};

const acme = {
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
  unsettledQuantity: 0,
};

const globex = {
  id: "hhhhhhhh-0000-0000-0000-000000000002",
  accountId,
  instrumentId: globexId,
  symbol: "GLOBEX.SIM",
  name: "Globex Corporation",
  quantity: 25,
  cost: 2500,
  costCurrency: "USD",
  reservedQuantity: 0,
  availableQuantity: 25,
  unsettledQuantity: 0,
};

const instrument = (id: string, symbol: string, name: string, quoteCurrency = "USD") =>
  ({ id, tenantId, symbol, name, quoteCurrency, isActive: true, rowVersion: "AAAA" });

const instruments = [
  instrument(acmeId, "ACME.SIM", "Acme Holdings"),
  instrument(kiwiId, "KIWI.SIM", "Kiwi Fund", "NZD"),
  instrument(globexId, "GLOBEX.SIM", "Globex Corporation"),
];

const preview = {
  currency: "USD",
  referencePrice: 100,
  referencePriceDate: "2026-11-23",
  priceLimit: 105,
  estimatedGross: 1000,
  estimatedFee: 5,
  maximumGross: 1050,
  maximumFee: 5.25,
  maximumCost: 1055.25,
  availableCash: 5000,
  availableQuantity: null,
};

const sellPreview = { ...preview, priceLimit: 95, maximumCost: null, availableQuantity: 60 };

const buySentence = "About 1,000.00 USD at the last price 100.00 (23 Nov), plus about 5.00 USD in fees. "
  + "At most 1,055.25 USD is reserved until the order is filled. Available 5,000.00 USD.";
const sellSentence = "About 1,000.00 USD before fees. 60 available to sell.";

const routes = [
  { path: "/accounts/:id/order", element: <PlaceOrderPage /> },
  { path: "/orders/:id", element: <p>Order page</p> },
];

type Serve = {
  preview?: () => Response;
  post?: () => Response;
  account?: Record<string, unknown>;
  holdings?: unknown[];
  instruments?: unknown[];
};

function serve(options: Serve = {}) {
  return (request: Request) => {
    const url = new URL(request.url);
    if (request.method === "POST" && url.pathname === "/api/orders/preview") {
      return (options.preview ?? (() => json(preview)))();
    }
    if (request.method === "POST") {
      return options.post?.() ?? json({ id: orderId }, 201);
    }
    if (url.pathname === `/api/accounts/${accountId}/holdings`) {
      return json({ items: options.holdings ?? [acme, globex] });
    }
    if (url.pathname === `/api/accounts/${accountId}`) {
      return json({ ...account, ...options.account });
    }
    if (url.pathname === "/api/instruments") {
      const items = options.instruments ?? instruments;
      return json({ items, page: 1, pageSize: 100, totalCount: items.length });
    }
    return undefined;
  };
}

async function body(request: Request) {
  return JSON.parse(await request.clone().text());
}

const wait = (ms: number) => new Promise((resolve) => setTimeout(resolve, ms));

async function chooseSide(name: "Buy" | "Sell") {
  fireEvent.click(await screen.findByRole("radio", { name }));
}

async function chooseInstrument(name: string) {
  await chooseOption("Instrument", name);
}

function typeQuantity(value: string) {
  fireEvent.change(screen.getByLabelText("Quantity"), { target: { value } });
}

describe("PlaceOrderPage side (PO2)", () => {
  beforeEach(() => stubBrowser(path));

  it("is a radiogroup Side with Buy checked when the page opens", async () => {
    renderFees(me, routes, path, serve());

    const side = await screen.findByRole("radiogroup", { name: "Side" });
    expect(within(side).getByRole("radio", { name: "Buy" })).toHaveAttribute("aria-checked", "true");
    expect(within(side).getByRole("radio", { name: "Sell" })).toHaveAttribute("aria-checked", "false");
  });

  it("clears the instrument, the preview and the review card on a change of the side", async () => {
    const { requests } = renderFees(me, routes, path, serve());

    await chooseInstrument("ACME.SIM Acme Holdings");
    typeQuantity("10");
    expect(await screen.findByText(buySentence)).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Review" }));
    expect(await screen.findByRole("button", { name: "Confirm order" })).toBeInTheDocument();

    await chooseSide("Sell");
    expect(screen.getByRole("radio", { name: "Sell" })).toHaveAttribute("aria-checked", "true");
    expect(screen.queryByText(buySentence)).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Confirm order" })).not.toBeInTheDocument();

    await chooseSide("Buy");
    await wait(400);
    // No instrument is chosen any more, so the quantity alone sends no second preview.
    expect(requestsTo(requests, "POST", "/orders/preview")).toHaveLength(1);
    expect(screen.queryByText(buySentence)).not.toBeInTheDocument();
  });
});

describe("PlaceOrderPage preview and order (orders D70; PO7, PO10)", () => {
  beforeEach(() => stubBrowser(path));

  it("previews a buy, reviews it with the price limit and posts with one key", async () => {
    const { requests } = renderFees(me, routes, path, serve());

    await screen.findByRole("radiogroup", { name: "Side" });
    expect(screen.queryByLabelText(/Price/)).not.toBeInTheDocument();
    expect(screen.queryByLabelText("Booked at")).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Review" })).toBeDisabled();
    await chooseInstrument("ACME.SIM Acme Holdings");
    typeQuantity("10");
    fireEvent.change(screen.getByLabelText("Memo"), { target: { value: "Monthly top-up" } });

    expect(await screen.findByText(buySentence)).toBeInTheDocument();
    expect(await body(requestsTo(requests, "POST", "/orders/preview")[0]))
      .toEqual({ accountId, instrumentId: acmeId, side: "Buy", quantity: 10 });
    fireEvent.click(screen.getByRole("button", { name: "Review" }));

    expect(await screen.findByText("The broker fills at the market price, not above 105.00.")).toBeInTheDocument();
    expect(screen.getAllByText(buySentence)).toHaveLength(2);
    fireEvent.click(screen.getByRole("button", { name: "Confirm order" }));

    expect(await screen.findByText("Order page")).toBeInTheDocument();
    const post = requestsTo(requests, "POST", "/orders")[0];
    expect(post.headers.get("Idempotency-Key")).toMatch(/^[0-9a-f-]{36}$/i);
    expect(await body(post)).toEqual({ accountId, instrumentId: acmeId, side: "Buy", quantity: 10, memo: "Monthly top-up" });
  });

  it("sells from the account's holdings with their available quantity", async () => {
    const { requests } = renderFees(me, routes, path, serve({ preview: () => json(sellPreview) }));

    await chooseSide("Sell");
    await chooseInstrument("ACME.SIM Acme Holdings (60 available)");
    typeQuantity("10");

    expect(await screen.findByText(sellSentence)).toBeInTheDocument();
    expect((await body(requestsTo(requests, "POST", "/orders/preview")[0])).side).toBe("Sell");
    fireEvent.click(screen.getByRole("button", { name: "Review" }));
    expect(await screen.findByText("The broker fills at the market price, not below 95.00.")).toBeInTheDocument();
  });

  it("shows a preview 400 at its field and blocks Review", async () => {
    const refusal = "This order can cost up to 10552.50 USD with fees. The account's available cash is 5000.00 USD.";
    renderFees(me, routes, path, serve({ preview: () => problem(400, { errors: { Quantity: [refusal] } }) }));

    await chooseInstrument("ACME.SIM Acme Holdings");
    typeQuantity("100");

    expect(await screen.findByText(refusal)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Review" })).toBeDisabled();
    expect(screen.queryByRole("button", { name: "Confirm order" })).not.toBeInTheDocument();
  });

  it("shows the 400 of the order at its field and keeps the form", async () => {
    const refusal = "The latest price of ACME.SIM is from 2026-11-18. An order needs a price from the last 4 days.";
    renderFees(me, routes, path, serve({ post: () => problem(400, { errors: { InstrumentId: [refusal] } }) }));

    await chooseInstrument("ACME.SIM Acme Holdings");
    typeQuantity("10");
    await screen.findByText(buySentence);
    fireEvent.click(screen.getByRole("button", { name: "Review" }));
    fireEvent.click(await screen.findByRole("button", { name: "Confirm order" }));

    expect(await screen.findByText(refusal)).toBeInTheDocument();
    expect(screen.queryByText("Order page")).not.toBeInTheDocument();
  });
});
