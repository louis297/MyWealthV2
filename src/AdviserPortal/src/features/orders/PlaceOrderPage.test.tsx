import { fireEvent, screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { PlaceOrderPage } from "@/features/orders/PlaceOrderPage";
import { adviser, feeUser, json, problem, renderFees, requestsTo, stubBrowser } from "@/test/fees";
import { chooseOption } from "@/test/chooseOption";
import { formActions, notStandard } from "@/test/fieldWidths";
import { fundId, fundName, ofFund } from "@/test/managedFunds";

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
  fireEvent.click(await screen.findByRole("option", { name }));
}

function instrumentField() {
  return screen.getByRole("textbox", { name: "Instrument" });
}

function rowNames() {
  return within(screen.getByRole("listbox")).queryAllByRole("option").map((option) => option.textContent);
}

function typeQuantity(value: string) {
  fireEvent.change(screen.getByLabelText("Quantity"), { target: { value } });
}

const follows = (first: Element, second: Element) =>
  Boolean(first.compareDocumentPosition(second) & Node.DOCUMENT_POSITION_FOLLOWING);

function card(title: string) {
  return screen.getByRole("heading", { name: title }).closest<HTMLElement>("[data-slot=card]")!;
}

describe("PlaceOrderPage parts (PO1, PO11)", () => {
  beforeEach(() => stubBrowser(path));

  it.each([["a TenantAdmin", feeUser()], ["an Adviser", adviser()]])(
    "shows %s the heading, the form, then the cards Account, Cash and Holdings, in that order",
    async (_, user) => {
      renderFees(user, routes, path, serve());

      const side = await screen.findByRole("radiogroup", { name: "Side" });
      expect(screen.getAllByRole("heading").map((heading) => heading.textContent)).toEqual(["Place order", "Account", "Cash", "Holdings"]);
      const fields = [side, instrumentField(), screen.getByLabelText("Quantity"), screen.getByLabelText("Memo")];
      fields.slice(1).forEach((field, index) => expect(follows(fields[index], field)).toBe(true));
      expect(follows(screen.getByRole("heading", { name: "Place order" }), side)).toBe(true);
      expect(follows(screen.getByRole("button", { name: "Review order" }), screen.getByRole("heading", { name: "Account" }))).toBe(true);
      expect(screen.queryByLabelText(/Price/)).not.toBeInTheDocument();
      expect(screen.queryByLabelText("Booked at")).not.toBeInTheDocument();
    },
  );

  it("puts the review card between the form and the account", async () => {
    renderFees(me, routes, path, serve());

    await chooseInstrument("ACME.SIM Acme Holdings USD");
    typeQuantity("10");
    await screen.findByText(buySentence);
    fireEvent.click(screen.getByRole("button", { name: "Review order" }));

    const confirm = screen.getByRole("button", { name: "Confirm order" });
    expect(follows(screen.getByRole("button", { name: "Review order" }), confirm)).toBe(true);
    expect(follows(confirm, screen.getByRole("heading", { name: "Account" }))).toBe(true);
  });

  it("names the account and its customer as links, with the custody tag, the type and the currency", async () => {
    renderFees(me, routes, path, serve());

    await screen.findByRole("heading", { name: "Account" });
    const account = card("Account");
    expect(within(account).getByRole("link", { name: "US shares" })).toHaveAttribute("href", `/accounts/${accountId}`);
    expect(within(account).getByRole("link", { name: "Mia Robinson" })).toHaveAttribute("href", `/customers/${customerId}`);
    expect(within(account).getByText("Custodial")).toHaveAttribute("data-slot", "custody-tag");
    expect(within(account).getByText("Brokerage · USD")).toBeInTheDocument();
  });
});

function figures(title: string) {
  return Array.from(card(title).querySelectorAll("dt")).map((label) => [label.textContent, label.nextElementSibling?.textContent]);
}

function figure(title: string, label: string) {
  return within(card(title)).getByText(label, { selector: "dt" }).nextElementSibling as HTMLElement;
}

const belowZeroLine = "Below 0: the unpaid advisory fee is more than the cash that is not reserved. "
  + "Nothing can be withdrawn or spent until the fee is paid or waived. Cash coming in is still booked.";

describe("PlaceOrderPage Cash card, the figures of now (PO12, PO17)", () => {
  beforeEach(() => stubBrowser(path));

  it("shows Cash, Reserved with a minus sign and Available, in the account's currency, aligned right", async () => {
    renderFees(me, routes, path, serve());

    await screen.findByRole("heading", { name: "Cash" });
    expect(figures("Cash")).toEqual([
      ["Cash", "5,400.00 USD"],
      ["Reserved", "-400.00 USD"],
      ["Available", "5,000.00 USD"],
    ]);
    expect(figure("Cash", "Cash")).toHaveClass("text-right", "tabular-nums");
    expect(figure("Cash", "Available")).toHaveClass("font-semibold");
    expect(figure("Cash", "Cash")).not.toHaveClass("font-semibold");
    expect(within(card("Cash")).queryByText(belowZeroLine)).not.toBeInTheDocument();
  });

  it("shows the unpaid fee with a minus sign, Available below 0 with the line of FA18, and Not settled", async () => {
    renderFees(me, routes, path, serve({
      account: { cashBalance: 100, reservedCash: 0, unpaidAdvisoryFee: 195.89, availableCash: -95.89, unsettledCash: 2000 },
    }));

    await screen.findByRole("heading", { name: "Cash" });
    expect(figures("Cash")).toEqual([
      ["Cash", "100.00 USD"],
      ["Advisory fee unpaid", "-195.89 USD"],
      ["Available", "-95.89 USD"],
      ["Not settled", "2,000.00 USD"],
    ]);
    const line = within(card("Cash")).getByText(belowZeroLine);
    expect(follows(figure("Cash", "Available"), line)).toBe(true);
    expect(follows(line, within(card("Cash")).getByText("Not settled"))).toBe(true);
  });

  it("writes each figure with the decimal places of the account's currency", async () => {
    renderFees(me, routes, path, serve({
      account: { currency: "JPY", cashBalance: 540000, reservedCash: 0, availableCash: 540000, unsettledCash: -1200 },
    }));

    await screen.findByRole("heading", { name: "Cash" });
    await within(card("Cash")).findAllByText("540,000 JPY", { selector: "dd" });
    expect(figures("Cash")).toEqual([
      ["Cash", "540,000 JPY"],
      ["Available", "540,000 JPY"],
      ["Not settled", "-1,200 JPY"],
    ]);
  });

  it("keeps the line of FA28 above the form when the account owes a fee, and has none otherwise", async () => {
    renderFees(me, routes, path, serve({ account: { unpaidAdvisoryFee: 195.89, availableCash: 4804.11 } }));

    const line = await screen.findByText("An advisory fee of 195.89 USD is unpaid and is taken off first.");
    expect(follows(line, screen.getByRole("radiogroup", { name: "Side" }))).toBe(true);
  });

  it("has no line of FA28 when the account owes no fee", async () => {
    renderFees(me, routes, path, serve());

    await screen.findByRole("heading", { name: "Cash" });
    expect(screen.queryByText(/is unpaid and is taken off first/)).not.toBeInTheDocument();
  });
});

const saleNote = "A sale reserves no cash. The proceeds are added when the order is filled.";

describe("PlaceOrderPage Cash card after the order (PO13, PO14)", () => {
  beforeEach(() => stubBrowser(path));

  it("adds for a buy the available cash after the order is placed, the preview's available cash less the most it reserves", async () => {
    renderFees(me, routes, path, serve());

    await screen.findByRole("heading", { name: "Cash" });
    expect(within(card("Cash")).queryByText("Available after this order is placed")).not.toBeInTheDocument();
    await chooseInstrument("ACME.SIM Acme Holdings USD");
    typeQuantity("10");
    await screen.findByText(buySentence);

    expect(figures("Cash")).toEqual([
      ["Cash", "5,400.00 USD"],
      ["Reserved", "-400.00 USD"],
      ["Available", "5,000.00 USD"],
      ["Available after this order is placed", "3,944.75 USD"],
    ]);
    expect(figure("Cash", "Available after this order is placed")).toHaveClass("font-semibold", "text-primary");
    expect(within(card("Cash")).queryByText(saleNote)).not.toBeInTheDocument();

    typeQuantity("11");
    expect(within(card("Cash")).queryByText("Available after this order is placed")).not.toBeInTheDocument();
  });

  it("has no figure after a 400", async () => {
    renderFees(me, routes, path, serve({ preview: () => problem(400, { errors: { Quantity: ["Too much."] } }) }));

    await chooseInstrument("ACME.SIM Acme Holdings USD");
    typeQuantity("100");

    await screen.findByText("Too much.");
    expect(within(card("Cash")).queryByText("Available after this order is placed")).not.toBeInTheDocument();
  });

  it("has for a sell no figure after and a note that says why", async () => {
    renderFees(me, routes, path, serve({ preview: () => json(sellPreview) }));

    await chooseSide("Sell");
    await chooseInstrument("ACME.SIM Acme Holdings 60 available");
    expect(within(card("Cash")).queryByText(saleNote)).not.toBeInTheDocument();
    typeQuantity("10");
    await screen.findByText(sellSentence);

    expect(within(card("Cash")).getByText(saleNote)).toBeInTheDocument();
    expect(within(card("Cash")).queryByText("Available after this order is placed")).not.toBeInTheDocument();
    expect(figures("Cash")).toHaveLength(3);
  });

  it("says that the proceeds of a sell in another currency are converted to the account's currency", async () => {
    renderFees(me, routes, path, serve({ preview: () => json({ ...sellPreview, currency: "NZD" }) }));

    await chooseSide("Sell");
    await chooseInstrument("ACME.SIM Acme Holdings 60 available");
    typeQuantity("10");
    await screen.findByText("About 1,000.00 NZD before fees. 60 available to sell.");

    expect(within(card("Cash")).getByText(`${saleNote} They are converted to USD then.`)).toBeInTheDocument();
  });
});

function holdingLines() {
  return within(card("Holdings")).queryAllByRole("listitem");
}

function holdingLine(symbol: string) {
  return holdingLines().find((line) => within(line).queryByText(symbol))!;
}

describe("PlaceOrderPage Holdings card (PO15, PO16)", () => {
  beforeEach(() => stubBrowser(path));

  it("lists each holding in the order sent with its symbol, its name and its quantity, and the reserved and unsettled parts", async () => {
    renderFees(me, routes, path, serve({ holdings: [acme, { ...globex, unsettledQuantity: 5 }] }));

    await within(await waitForCard("Holdings")).findByText("GLOBEX.SIM");
    const [first, second] = holdingLines();
    expect(holdingLines()).toHaveLength(2);
    expect(within(first).getByText("ACME.SIM")).toBeInTheDocument();
    expect(within(first).getByText("Acme Holdings")).toBeInTheDocument();
    expect(within(first).getByText("100")).toHaveClass("text-right", "tabular-nums");
    expect(within(first).getByText("40 reserved")).toBeInTheDocument();
    expect(within(first).queryByText(/not settled/)).not.toBeInTheDocument();
    expect(within(second).getByText("GLOBEX.SIM")).toBeInTheDocument();
    expect(within(second).getByText("25")).toBeInTheDocument();
    expect(within(second).getByText("5 not settled")).toBeInTheDocument();
    expect(within(second).queryByText(/reserved/)).not.toBeInTheDocument();
    expect(first).not.toHaveClass("font-semibold");
  });

  it("says No holdings. for an account with none", async () => {
    renderFees(me, routes, path, serve({ holdings: [] }));

    expect(await within(await waitForCard("Holdings")).findByText("No holdings.")).toBeInTheDocument();
    expect(holdingLines()).toHaveLength(0);
  });

  it("marks the line of the chosen instrument and shows the quantity now and when a buy is filled", async () => {
    renderFees(me, routes, path, serve());

    await chooseInstrument("ACME.SIM Acme Holdings USD");
    expect(holdingLine("ACME.SIM")).toHaveClass("font-semibold");
    expect(holdingLine("GLOBEX.SIM")).not.toHaveClass("font-semibold");
    expect(within(holdingLine("ACME.SIM")).getByText("100")).toBeInTheDocument();
    expect(within(card("Holdings")).queryByText("when this order is filled")).not.toBeInTheDocument();

    typeQuantity("10");
    await screen.findByText(buySentence);

    const cell = within(holdingLine("ACME.SIM")).getByRole("group", { name: "100 now, 110 when this order is filled" });
    expect(within(cell).getByText("100 → 110")).toBeInTheDocument();
    expect(within(cell).getByText("when this order is filled")).toBeInTheDocument();
    expect(within(holdingLine("ACME.SIM")).getByText("40 reserved")).toBeInTheDocument();
    expect(within(holdingLine("GLOBEX.SIM")).queryByText(/→/)).not.toBeInTheDocument();
  });

  it("shows the quantity when a sell is filled, and keeps the reserved part", async () => {
    renderFees(me, routes, path, serve({ preview: () => json(sellPreview) }));

    await chooseSide("Sell");
    await chooseInstrument("ACME.SIM Acme Holdings 60 available");
    typeQuantity("10");
    await screen.findByText(sellSentence);

    expect(within(holdingLine("ACME.SIM")).getByRole("group", { name: "100 now, 90 when this order is filled" })).toHaveTextContent("100 → 90");
    expect(within(holdingLine("ACME.SIM")).getByText("40 reserved")).toBeInTheDocument();
  });

  it("shows the quantity alone after a 400", async () => {
    renderFees(me, routes, path, serve({ preview: () => problem(400, { errors: { Quantity: ["Too much."] } }) }));

    await chooseInstrument("ACME.SIM Acme Holdings USD");
    typeQuantity("100");
    await screen.findByText("Too much.");

    expect(within(holdingLine("ACME.SIM")).queryByText(/→/)).not.toBeInTheDocument();
    expect(within(holdingLine("ACME.SIM")).getByText("100")).toBeInTheDocument();
  });

  it("adds a line at the end for a buy of an instrument the account does not hold", async () => {
    const initech = instrument("11111111-0000-0000-0000-000000000004", "INITECH.SIM", "Initech");
    renderFees(me, routes, path, serve({ instruments: [...instruments, initech] }));

    await within(await waitForCard("Holdings")).findByText("GLOBEX.SIM");
    expect(holdingLines()).toHaveLength(2);
    await chooseInstrument("INITECH.SIM Initech USD");

    expect(holdingLines()).toHaveLength(3);
    const line = holdingLines()[2];
    expect(within(line).getByText("INITECH.SIM")).toBeInTheDocument();
    expect(within(line).getByText("Initech")).toBeInTheDocument();
    expect(within(line).getByText("0")).toBeInTheDocument();
    expect(line).toHaveClass("font-semibold");

    typeQuantity("10");
    await screen.findByText(buySentence);
    expect(within(holdingLines()[2]).getByRole("group", { name: "0 now, 10 when this order is filled" })).toHaveTextContent("0 → 10");

    await chooseInstrument("ACME.SIM Acme Holdings USD");
    expect(holdingLines()).toHaveLength(2);
  });

  it("rounds the quantity after to 8 decimal places", async () => {
    renderFees(me, routes, path, serve({ holdings: [{ ...acme, quantity: 0.1, reservedQuantity: 0, availableQuantity: 0.1 }] }));

    await chooseInstrument("ACME.SIM Acme Holdings USD");
    typeQuantity("0.2");
    await screen.findByText(buySentence);

    expect(within(holdingLine("ACME.SIM")).getByRole("group", { name: "0.1 now, 0.3 when this order is filled" })).toHaveTextContent("0.1 → 0.3");
  });
});

async function waitForCard(title: string) {
  await screen.findByRole("heading", { name: title });
  return card(title);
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

    await chooseInstrument("ACME.SIM Acme Holdings USD");
    typeQuantity("10");
    expect(await screen.findByText(buySentence)).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Review order" }));
    expect(await screen.findByRole("button", { name: "Confirm order" })).toBeInTheDocument();

    await chooseSide("Sell");
    expect(screen.getByRole("radio", { name: "Sell" })).toHaveAttribute("aria-checked", "true");
    expect(screen.queryByText(buySentence)).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Confirm order" })).not.toBeInTheDocument();

    fireEvent.change(instrumentField(), { target: { value: "acme" } });
    await chooseSide("Buy");
    expect(instrumentField()).toHaveValue("");
    await wait(400);
    // No instrument is chosen any more, so the quantity alone sends no second preview.
    expect(requestsTo(requests, "POST", "/orders/preview")).toHaveLength(1);
    expect(screen.queryByText(buySentence)).not.toBeInTheDocument();
  });
});

describe("PlaceOrderPage instrument list (PO3–PO5, PO18)", () => {
  beforeEach(() => stubBrowser(path));

  it("lists every instrument of a buy with its symbol, its name and its quote currency, one in another currency disabled", async () => {
    renderFees(me, routes, path, serve());

    expect(await screen.findByRole("option", { name: "ACME.SIM Acme Holdings USD" })).toBeInTheDocument();
    expect(instrumentField()).toHaveAttribute("placeholder", "Symbol or name");
    expect(screen.queryByRole("combobox", { name: "Instrument" })).not.toBeInTheDocument();
    expect(screen.queryByLabelText("Search instruments")).not.toBeInTheDocument();
    expect(rowNames()).toEqual(["ACME.SIM Acme Holdings USD", "KIWI.SIM Kiwi Fund Quoted in NZD", "GLOBEX.SIM Globex Corporation USD"]);
    const kiwi = screen.getByRole("option", { name: "KIWI.SIM Kiwi Fund Quoted in NZD" });
    expect(kiwi).toHaveAttribute("aria-disabled", "true");
    fireEvent.click(kiwi);
    expect(kiwi).toHaveAttribute("aria-selected", "false");
  });

  it("keeps the rows whose symbol and name contain the text, whatever the case", async () => {
    renderFees(me, routes, path, serve());
    await screen.findByRole("option", { name: "ACME.SIM Acme Holdings USD" });

    fireEvent.change(instrumentField(), { target: { value: "acme" } });
    expect(rowNames()).toEqual(["ACME.SIM Acme Holdings USD"]);
    fireEvent.change(instrumentField(), { target: { value: "  CORPORATION " } });
    expect(rowNames()).toEqual(["GLOBEX.SIM Globex Corporation USD"]);
    fireEvent.change(instrumentField(), { target: { value: "sim globex" } });
    expect(rowNames()).toEqual(["GLOBEX.SIM Globex Corporation USD"]);
  });

  it("chooses a row on a press, marks it and keeps it whatever the text", async () => {
    renderFees(me, routes, path, serve());

    await chooseInstrument("ACME.SIM Acme Holdings USD");
    expect(screen.getByRole("option", { name: "ACME.SIM Acme Holdings USD" })).toHaveAttribute("aria-selected", "true");
    expect(screen.getByRole("option", { name: "ACME.SIM Acme Holdings USD" })).toHaveClass("bg-primary-subtle");
    expect(screen.getByRole("option", { name: "GLOBEX.SIM Globex Corporation USD" })).toHaveAttribute("aria-selected", "false");

    fireEvent.change(instrumentField(), { target: { value: "globex" } });
    expect(rowNames()).toEqual(["ACME.SIM Acme Holdings USD", "GLOBEX.SIM Globex Corporation USD"]);
    expect(screen.getByRole("option", { name: "ACME.SIM Acme Holdings USD" })).toHaveAttribute("aria-selected", "true");
  });

  it("lists the holdings of a sell with their available quantity", async () => {
    renderFees(me, routes, path, serve());

    await chooseSide("Sell");

    expect(await screen.findByRole("option", { name: "ACME.SIM Acme Holdings 60 available" })).toBeInTheDocument();
    expect(rowNames()).toEqual(["ACME.SIM Acme Holdings 60 available", "GLOBEX.SIM Globex Corporation 25 available"]);
    fireEvent.change(instrumentField(), { target: { value: "glob" } });
    expect(rowNames()).toEqual(["GLOBEX.SIM Globex Corporation 25 available"]);
  });

  it("says that an account with no holding has none to sell, in place of the list", async () => {
    renderFees(me, routes, path, serve({ holdings: [] }));

    await chooseSide("Sell");

    expect(await screen.findByText("This account has no holdings to sell.")).toBeInTheDocument();
    expect(screen.queryByRole("listbox")).not.toBeInTheDocument();
  });

  it("shows at most 8 rows and how many more match, and the chosen row whatever its place", async () => {
    const funds = Array.from({ length: 10 }, (_, index) =>
      instrument(`11111111-0000-0000-0001-0000000000${String(index + 10)}`, `FUND${index + 1}.SIM`, `Fund ${index + 1}`));
    renderFees(me, routes, path, serve({ instruments: funds }));

    await screen.findByRole("option", { name: "FUND1.SIM Fund 1 USD" });
    expect(rowNames()).toHaveLength(8);
    expect(rowNames()[7]).toBe("FUND8.SIM Fund 8 USD");
    expect(screen.getByText("2 more. Type more of the symbol or the name.")).toBeInTheDocument();

    fireEvent.change(instrumentField(), { target: { value: "fund10" } });
    expect(rowNames()).toEqual(["FUND10.SIM Fund 10 USD"]);
    expect(screen.queryByText(/more\. Type more/)).not.toBeInTheDocument();
    await chooseInstrument("FUND10.SIM Fund 10 USD");
    fireEvent.change(instrumentField(), { target: { value: "" } });

    expect(rowNames()).toHaveLength(9);
    expect(screen.getByRole("option", { name: "FUND10.SIM Fund 10 USD" })).toHaveAttribute("aria-selected", "true");
    expect(screen.getByText("1 more. Type more of the symbol or the name.")).toBeInTheDocument();
  });

  it("shows a 400 at the instrument under the list", async () => {
    const refusal = "ACME.SIM has no price from the last 4 days.";
    renderFees(me, routes, path, serve({ preview: () => problem(400, { errors: { InstrumentId: [refusal] } }) }));

    await chooseInstrument("ACME.SIM Acme Holdings USD");
    typeQuantity("10");

    const message = await screen.findByText(refusal);
    expect(screen.getByRole("listbox").compareDocumentPosition(message) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(screen.getByRole("button", { name: "Review order" })).toBeDisabled();
  });

  it("sends the six calls of the page and none for a key typed in the Instrument field", async () => {
    const { requests } = renderFees(me, routes, path, serve());

    await screen.findByRole("option", { name: "ACME.SIM Acme Holdings USD" });
    for (const text of ["a", "ac", "acm", "acme"]) {
      fireEvent.change(instrumentField(), { target: { value: text } });
    }
    await chooseInstrument("ACME.SIM Acme Holdings USD");
    typeQuantity("10");
    await screen.findByText(buySentence);
    fireEvent.click(screen.getByRole("button", { name: "Review order" }));
    fireEvent.click(await screen.findByRole("button", { name: "Confirm order" }));
    await screen.findByText("Order page");

    const calls = new Set(requests.map((request) => {
      const url = new URL(request.url);
      return `${request.method} ${url.pathname}${url.search}`;
    }));
    expect([...calls].sort()).toEqual([
      `GET /api/accounts/${accountId}`,
      `GET /api/accounts/${accountId}/holdings`,
      "GET /api/currencies?enabledOnly=true",
      "GET /api/instruments?enabledOnly=true&page=1&pageSize=100",
      "POST /api/orders",
      "POST /api/orders/preview",
    ]);
    expect(requestsTo(requests, "GET", "/instruments")).toHaveLength(1);
  });
});

describe("PlaceOrderPage what the account holds (PO6)", () => {
  beforeEach(() => stubBrowser(path));

  const initechId = "11111111-0000-0000-0000-000000000004";
  const withInitech = [...instruments, instrument(initechId, "INITECH.SIM", "Initech")];

  it("says under Quantity how much of the chosen instrument the account holds, or that it holds none", async () => {
    renderFees(me, routes, path, serve({ instruments: withInitech }));

    await screen.findByRole("option", { name: "ACME.SIM Acme Holdings USD" });
    expect(screen.queryByText(/^You hold/)).not.toBeInTheDocument();

    await chooseInstrument("ACME.SIM Acme Holdings USD");
    const line = screen.getByText("You hold 100 ACME.SIM in this account.");
    expect(screen.getByLabelText("Quantity").compareDocumentPosition(line) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(line.compareDocumentPosition(screen.getByLabelText("Memo")) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();

    await chooseInstrument("INITECH.SIM Initech USD");
    expect(screen.getByText("You hold no INITECH.SIM in this account.")).toBeInTheDocument();
    expect(screen.queryByText("You hold 100 ACME.SIM in this account.")).not.toBeInTheDocument();
  });

  it("says it for a sell too", async () => {
    renderFees(me, routes, path, serve());

    await chooseSide("Sell");
    await chooseInstrument("GLOBEX.SIM Globex Corporation 25 available");

    expect(screen.getByText("You hold 25 GLOBEX.SIM in this account.")).toBeInTheDocument();
  });
});

function orderInWords(text: string) {
  return screen.queryByText((_, element) => element?.tagName === "P" && element.textContent === text);
}

describe("PlaceOrderPage footer (PO8, PO9)", () => {
  beforeEach(() => stubBrowser(path));

  it("has Cancel, a link to the account, and Review order, disabled with no preview and no words", async () => {
    renderFees(me, routes, path, serve());

    const cancel = await screen.findByRole("link", { name: "Cancel" });
    expect(cancel).toHaveAttribute("href", `/accounts/${accountId}`);
    const review = screen.getByRole("button", { name: "Review order" });
    expect(review).toBeDisabled();
    expect(cancel.compareDocumentPosition(review) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(screen.queryByText(/^Buy \d/)).not.toBeInTheDocument();
  });

  it("says a buy in words beside Review order while the page holds its preview", async () => {
    renderFees(me, routes, path, serve());

    await chooseInstrument("ACME.SIM Acme Holdings USD");
    typeQuantity("10");

    await screen.findByText(buySentence);
    const words = orderInWords("Buy 10 ACME.SIM, about 1,000.00 USD");
    expect(words).toBeInTheDocument();
    expect(within(words!).getByText("10 ACME.SIM").tagName).toBe("STRONG");
    expect(within(words!).getByText("1,000.00 USD").tagName).toBe("STRONG");
    expect(screen.getByRole("button", { name: "Review order" })).toBeEnabled();

    typeQuantity("0.50");
    expect(orderInWords("Buy 10 ACME.SIM, about 1,000.00 USD")).not.toBeInTheDocument();
    expect(await screen.findByText((_, element) => element?.tagName === "P" && element.textContent === "Buy 0.5 ACME.SIM, about 1,000.00 USD"))
      .toBeInTheDocument();
  });

  it("says a sell in words", async () => {
    renderFees(me, routes, path, serve({ preview: () => json(sellPreview) }));

    await chooseSide("Sell");
    await chooseInstrument("ACME.SIM Acme Holdings 60 available");
    typeQuantity("10");

    await screen.findByText(sellSentence);
    expect(orderInWords("Sell 10 ACME.SIM, about 1,000.00 USD")).toBeInTheDocument();
  });

  it("has no words after a 400", async () => {
    renderFees(me, routes, path, serve({ preview: () => problem(400, { errors: { Quantity: ["Too much."] } }) }));

    await chooseInstrument("ACME.SIM Acme Holdings USD");
    typeQuantity("100");

    await screen.findByText("Too much.");
    expect(screen.queryByText(/^Buy \d/)).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Review order" })).toBeDisabled();
  });
});

function reviewCard() {
  return screen.getByRole("button", { name: "Confirm order" }).closest<HTMLElement>("[data-slot=card]")!;
}

describe("PlaceOrderPage control widths (adviser-portal-control-widths CW2, CW5)", () => {
  beforeEach(() => stubBrowser(path));

  it("gives the instrument with its list and the memo full fields and the quantity a standard one", async () => {
    renderFees(me, routes, path, serve());

    expect(await screen.findByRole("option", { name: "ACME.SIM Acme Holdings USD" })).toBeInTheDocument();
    const form = document.getElementById("place-order-form") as HTMLElement;
    expect(notStandard(form)).toEqual({ Instrument: "full", Memo: "full", "Advice it comes from": "full" });
    expect(screen.getByRole("listbox", { name: "Instruments" }).closest("[data-slot=field]")).toHaveAttribute("data-width", "full");
  });

  it("keeps Cancel and Review order in the footer and puts Confirm order in a form-actions", async () => {
    renderFees(me, routes, path, serve());

    await chooseInstrument("ACME.SIM Acme Holdings USD");
    typeQuantity("10");
    await screen.findByText(buySentence);
    expect(formActions(document.body)).toEqual([]);
    fireEvent.click(screen.getByRole("button", { name: "Review order" }));

    expect(formActions(reviewCard())).toEqual([["Confirm order"]]);
  });
});
describe("PlaceOrderPage review card (PO10)", () => {
  beforeEach(() => stubBrowser(path));

  it("opens with the order and the account in words, then the two sentences and Confirm order", async () => {
    renderFees(me, routes, path, serve());

    await chooseInstrument("ACME.SIM Acme Holdings USD");
    typeQuantity("10");
    await screen.findByText(buySentence);
    fireEvent.click(screen.getByRole("button", { name: "Review order" }));

    const card = reviewCard();
    expect(Array.from(card.querySelectorAll("p, button")).map((element) => element.textContent)).toEqual([
      "Buy 10 ACME.SIM in US shares (Mia Robinson)",
      buySentence,
      "The broker fills at the market price, not above 105.00.",
      "Confirm order",
    ]);
  });

  it("says a sell in words", async () => {
    renderFees(me, routes, path, serve({ preview: () => json(sellPreview) }));

    await chooseSide("Sell");
    await chooseInstrument("ACME.SIM Acme Holdings 60 available");
    typeQuantity("10");
    await screen.findByText(sellSentence);
    fireEvent.click(screen.getByRole("button", { name: "Review order" }));

    expect(within(reviewCard()).getByText("Sell 10 ACME.SIM in US shares (Mia Robinson)")).toBeInTheDocument();
  });

  it("goes away when a field changes", async () => {
    renderFees(me, routes, path, serve());

    await chooseInstrument("ACME.SIM Acme Holdings USD");
    typeQuantity("10");
    await screen.findByText(buySentence);
    fireEvent.click(screen.getByRole("button", { name: "Review order" }));
    expect(screen.getByRole("button", { name: "Confirm order" })).toBeInTheDocument();

    fireEvent.change(screen.getByLabelText("Memo"), { target: { value: "Top-up" } });

    expect(screen.queryByRole("button", { name: "Confirm order" })).not.toBeInTheDocument();
  });
});

describe("PlaceOrderPage preview and order (orders D70; PO7, PO10)", () => {
  beforeEach(() => stubBrowser(path));

  it("previews a buy, reviews it with the price limit and posts with one key", async () => {
    const { requests } = renderFees(me, routes, path, serve());

    await screen.findByRole("radiogroup", { name: "Side" });
    expect(screen.queryByLabelText(/Price/)).not.toBeInTheDocument();
    expect(screen.queryByLabelText("Booked at")).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Review order" })).toBeDisabled();
    await chooseInstrument("ACME.SIM Acme Holdings USD");
    typeQuantity("10");
    fireEvent.change(screen.getByLabelText("Memo"), { target: { value: "Monthly top-up" } });

    expect(await screen.findByText(buySentence)).toBeInTheDocument();
    expect(await body(requestsTo(requests, "POST", "/orders/preview")[0]))
      .toEqual({ accountId, instrumentId: acmeId, side: "Buy", quantity: 10 });
    fireEvent.click(screen.getByRole("button", { name: "Review order" }));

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
    await chooseInstrument("ACME.SIM Acme Holdings 60 available");
    typeQuantity("10");

    expect(await screen.findByText(sellSentence)).toBeInTheDocument();
    expect((await body(requestsTo(requests, "POST", "/orders/preview")[0])).side).toBe("Sell");
    fireEvent.click(screen.getByRole("button", { name: "Review order" }));
    expect(await screen.findByText("The broker fills at the market price, not below 95.00.")).toBeInTheDocument();
  });

  it("shows a preview 400 at its field and blocks Review", async () => {
    const refusal = "This order can cost up to 10552.50 USD with fees. The account's available cash is 5000.00 USD.";
    renderFees(me, routes, path, serve({ preview: () => problem(400, { errors: { Quantity: [refusal] } }) }));

    await chooseInstrument("ACME.SIM Acme Holdings USD");
    typeQuantity("100");

    expect(await screen.findByText(refusal)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Review order" })).toBeDisabled();
    expect(screen.queryByRole("button", { name: "Confirm order" })).not.toBeInTheDocument();
  });

  it("shows the 400 of the order at its field and keeps the form", async () => {
    const refusal = "The latest price of ACME.SIM is from 2026-11-18. An order needs a price from the last 4 days.";
    renderFees(me, routes, path, serve({ post: () => problem(400, { errors: { InstrumentId: [refusal] } }) }));

    await chooseInstrument("ACME.SIM Acme Holdings USD");
    typeQuantity("10");
    await screen.findByText(buySentence);
    fireEvent.click(screen.getByRole("button", { name: "Review order" }));
    fireEvent.click(await screen.findByRole("button", { name: "Confirm order" }));

    expect(await screen.findByText(refusal)).toBeInTheDocument();
    expect(screen.queryByText("Order page")).not.toBeInTheDocument();
  });
});

describe("PlaceOrderPage the advice of an order (adviser-portal-advice-records AR21)", () => {
  beforeEach(() => stubBrowser(path));

  const recordId = "0d3b7a51-9c2e-4f80-8a16-5e4d2c7b9f03";
  const records = `/users/customers/${customerId}/advice-records`;
  const line = {
    id: recordId,
    customer: { id: customerId, name: "Mia Robinson" },
    status: "Given",
    title: "Investing your savings",
    givenOn: "2026-12-29",
    givenBy: "Alex Adviser",
    recommendations: 1,
    profileMatches: ["Named"],
    decision: "Accepted",
    replaced: false,
    updatedAt: "2026-12-29T03:20:00Z",
  };

  function withAdvice(options: Serve = {}) {
    const inner = serve(options);
    return (request: Request) =>
      new URL(request.url).pathname === `/api${records}` ? json({ items: [line], page: 1, pageSize: 100, totalCount: 1 }) : inner(request);
  }

  it("reads the given records of the Customer when the select is opened, and sends the one chosen with the order only", async () => {
    const { requests } = renderFees(me, routes, path, withAdvice());

    await chooseInstrument("ACME.SIM Acme Holdings USD");
    typeQuantity("10");
    await screen.findByText(buySentence);
    expect(screen.getByText("Optional. It marks nothing and stops nothing.")).toBeInTheDocument();
    expect(requestsTo(requests, "GET", records)).toHaveLength(0);
    fireEvent.click(screen.getByLabelText("Advice it comes from"));
    await screen.findByRole("option", { name: "Investing your savings of 2026-12-29" });
    const list = screen.getByRole("option", { name: "None" }).closest<HTMLElement>("[role=listbox]")!;
    expect(within(list).getAllByRole("option").map((option) => option.textContent)).toEqual(["None", "Investing your savings of 2026-12-29"]);
    expect(new URL(requestsTo(requests, "GET", records)[0].url).searchParams.get("status")).toBe("Given");
    const option = within(list).getByRole("option", { name: "Investing your savings of 2026-12-29" });
    fireEvent.pointerDown(option, { pointerType: "mouse", button: 0 });
    fireEvent.click(option);
    fireEvent.click(await screen.findByRole("button", { name: "Review order" }));
    fireEvent.click(await screen.findByRole("button", { name: "Confirm order" }));

    expect(await screen.findByText("Order page")).toBeInTheDocument();
    expect(await body(requestsTo(requests, "POST", "/orders")[0])).toEqual({
      accountId,
      instrumentId: acmeId,
      side: "Buy",
      quantity: 10,
      memo: null,
      adviceRecordId: recordId,
    });
    for (const request of requestsTo(requests, "POST", "/orders/preview")) {
      expect(await body(request)).not.toHaveProperty("adviceRecordId");
    }
  });

  it("shows the refusal of the record at its field", async () => {
    const refusal = "The advice record is not a given record of the customer.";
    renderFees(me, routes, path, withAdvice({ post: () => problem(400, { errors: { AdviceRecordId: [refusal] } }) }));

    await chooseInstrument("ACME.SIM Acme Holdings USD");
    typeQuantity("10");
    await screen.findByText(buySentence);
    await chooseOption("Advice it comes from", "Investing your savings of 2026-12-29");
    fireEvent.click(screen.getByRole("button", { name: "Review order" }));
    fireEvent.click(await screen.findByRole("button", { name: "Confirm order" }));

    expect(await screen.findByText(refusal)).toBeInTheDocument();
  });
});

describe("Place order on a fund account (adviser-portal-managed-funds FU36, FU37)", () => {
  beforeEach(() => stubBrowser(path));

  const ofFundAccount = { customerId: null, customerName: null, ...ofFund, name: "Example Balanced Fund USD" };

  async function order(side: "Buy" | "Sell") {
    const free = { ...(side === "Buy" ? preview : sellPreview), estimatedFee: 0, maximumFee: 0, maximumCost: side === "Buy" ? 1050 : null };
    const { requests } = renderFees(me, routes, path, serve({ account: ofFundAccount, preview: () => json(free) }));
    await screen.findByRole("link", { name: "Example Balanced Fund USD" });
    if (side === "Sell") {
      fireEvent.click(screen.getByRole("radio", { name: "Sell" }));
    }
    await chooseInstrument(side === "Buy" ? "ACME.SIM Acme Holdings USD" : "ACME.SIM Acme Holdings 60 available");
    fireEvent.change(screen.getByLabelText("Quantity"), { target: { value: "10" } });
    return requests;
  }

  it("names the fund in the place of the Customer, and has no select of an advice", async () => {
    const requests = await order("Buy");

    expect(screen.getByRole("link", { name: fundName })).toHaveAttribute("href", `/managed-funds/${fundId}`);
    expect(screen.queryByLabelText("Advice it comes from")).not.toBeInTheDocument();
    expect(await screen.findByText(
      "About 1,000.00 USD at the last price 100.00 (23 Nov). "
        + "At most 1,050.00 USD is reserved until the order is filled. Available 5,000.00 USD.",
    )).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Review order" }));
    expect(await screen.findByText(`Buy 10 ACME.SIM in Example Balanced Fund USD (${fundName})`)).toBeInTheDocument();
    expect(document.querySelector('a[href*="null"]')).toBeNull();
    expect(requests.filter((request) => new URL(request.url).pathname.includes("/users/customers"))).toEqual([]);
  });

  it("says nothing of a fee on a sale", async () => {
    await order("Sell");

    expect(await screen.findByText("About 1,000.00 USD. 60 available to sell.")).toBeInTheDocument();
  });
});
