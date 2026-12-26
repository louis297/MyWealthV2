import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { appRoutes } from "@/app/router";
import * as officerWorld from "@/test/complianceOfficer";
import { renderPortal } from "@/test/dueDiligence";
import { accountPageRoute, openAccountTab } from "@/test/accountPage";
import { adviser, feeUser, json, renderFees, requestsTo, stubBrowser, type Handler } from "@/test/fees";

// adviser-portal-page-structure PS9–PS15: the account page in page tabs under the header of the account.

const accountId = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";
const customerId = "cccccccc-cccc-cccc-cccc-cccccccccccc";
const withdrawalId = "wwwwwwww-0000-0000-0000-000000000001";

function account(overrides: Record<string, unknown> = {}) {
  return {
    id: accountId,
    tenantId: "22222222-2222-2222-2222-222222222222",
    customerId,
    customerName: "Jordan Lee",
    name: "Managed portfolio",
    type: "Brokerage",
    custodyMode: "Custodial",
    currency: "USD",
    depositReference: "K7M3Q9PXB",
    cashBalance: 300,
    reservedCash: 0,
    availableCash: 300,
    status: "Open",
    isActive: true,
    rowVersion: "AAAA",
    closure: null,
    valuedThrough: null,
    ...overrides,
  };
}

const external = account({ name: "Everyday spending", custodyMode: "External", currency: "NZD", depositReference: null });

const page = (items: unknown[]) => json({ items, page: 1, pageSize: 20, totalCount: items.length });

function path(request: Request) {
  return new URL(request.url).pathname.replace(/^\/api/, "");
}

/** The account, empty lists, and 404 for the reads of a resource that the account has none of. */
function serve(data: Record<string, unknown>): Handler {
  return (request) => {
    const route = path(request);
    if (route === `/accounts/${accountId}`) {
      return json(data);
    }
    if (route === `/accounts/${accountId}/holdings`) {
      return json({ items: [] });
    }
    if (route === `/withdrawals/${withdrawalId}`) {
      return json({ id: withdrawalId, status: "Requested" });
    }
    if (
      route === `/accounts/${accountId}/portfolio` ||
      route === `/accounts/${accountId}/deposit-instructions` ||
      route === `/accounts/${accountId}/advisory-fee-schedule` ||
      route === `/accounts/${accountId}/valuation` ||
      route.startsWith(`/accounts/${accountId}/valuations/`)
    ) {
      return json({ status: 404 }, 404);
    }
    if (request.method === "GET" && !route.startsWith("/currencies")) {
      return page([]);
    }
    return undefined;
  };
}

function tabsShown() {
  const nav = screen.getByRole("navigation", { name: "Account pages" });
  return within(nav)
    .getAllByRole("link")
    .map((link) => [link.textContent, link.getAttribute("href")]);
}

function currentTab() {
  const nav = screen.getByRole("navigation", { name: "Account pages" });
  return within(nav)
    .getAllByRole("link")
    .filter((link) => link.getAttribute("aria-current") === "page")
    .map((link) => link.textContent);
}

describe("the header and the tabs of the account page (PS9, PS10)", () => {
  beforeEach(() => stubBrowser(`/accounts/${accountId}`));

  it("names the account and its Customer, as a link, with the type, the custody tag, the currency and the status, and Close", async () => {
    renderFees(feeUser(), [accountPageRoute], `/accounts/${accountId}`, serve(account()));

    expect(await screen.findByRole("heading", { level: 1, name: "Managed portfolio" })).toBeInTheDocument();
    const line = screen.getByRole("link", { name: "Jordan Lee" }).closest("p") as HTMLElement;
    expect(screen.getByRole("link", { name: "Jordan Lee" })).toHaveAttribute("href", `/customers/${customerId}`);
    expect(within(line).getByText("Brokerage")).toBeInTheDocument();
    expect(within(line).getByText("Custodial")).toBeInTheDocument();
    expect(within(line).getByText("USD")).toBeInTheDocument();
    expect(within(line).getByText("Open")).toHaveAttribute("data-tone");
    expect(screen.getByRole("link", { name: "Close" })).toHaveAttribute("href", `/accounts/${accountId}/close`);
  });

  it("shows the account's own id under the header line, labelled Id, in the muted small text", async () => {
    renderFees(feeUser(), [accountPageRoute], `/accounts/${accountId}`, serve(account()));

    await screen.findByRole("heading", { level: 1, name: "Managed portfolio" });
    const id = screen.getByText(`Id ${accountId}`);
    expect(id).toHaveClass("text-muted-foreground", "text-xs");
    const line = screen.getByRole("link", { name: "Jordan Lee" }).closest("p") as HTMLElement;
    expect(line.compareDocumentPosition(id) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("follows the account's id with the button Copy id", async () => {
    renderFees(feeUser(), [accountPageRoute], `/accounts/${accountId}`, serve(account()));

    await screen.findByRole("heading", { level: 1, name: "Managed portfolio" });
    expect(screen.getByRole("button", { name: "Copy id" }).closest("p")).toBe(screen.getByText(`Id ${accountId}`));
  });

  it("gives a Custodial account the six tabs, Overview current", async () => {
    renderFees(feeUser(), [accountPageRoute], `/accounts/${accountId}`, serve(account()));

    await screen.findByRole("heading", { level: 1, name: "Managed portfolio" });
    expect(tabsShown()).toEqual([
      ["Overview", `/accounts/${accountId}`],
      ["Holdings", `/accounts/${accountId}/holdings`],
      ["Activity", `/accounts/${accountId}/activity`],
      ["Valuation", `/accounts/${accountId}/valuation`],
      ["Advisory fee", `/accounts/${accountId}/advisory-fee`],
      ["Settings", `/accounts/${accountId}/settings`],
    ]);
    expect(currentTab()).toEqual(["Overview"]);
  });

  it("gives an External account the first four tabs, to an Adviser as well", async () => {
    renderFees(adviser(), [accountPageRoute], `/accounts/${accountId}`, serve(external));

    await screen.findByRole("heading", { level: 1, name: "Everyday spending" });
    expect(tabsShown().map(([label]) => label)).toEqual(["Overview", "Holdings", "Activity", "Valuation"]);
  });

  it("shows the header and the notice of a closure on every tab", async () => {
    stubBrowser(`/accounts/${accountId}/activity`);
    const closing = account({
      closure: { id: "c1", status: "InProgress", payoutAmount: 300, withdrawalId, requestedAt: "2026-11-22T03:00:00Z", completedAt: null },
    });
    renderFees(feeUser(), [accountPageRoute], `/accounts/${accountId}/activity`, serve(closing));

    expect(await screen.findByRole("heading", { level: 1, name: "Managed portfolio" })).toBeInTheDocument();
    expect(await screen.findByText(/^Being closed\. 300\.00 USD is being paid out/)).toBeInTheDocument();
    expect(currentTab()).toEqual(["Activity"]);
  });
});

describe("the tab Overview (PS11)", () => {
  beforeEach(() => stubBrowser(`/accounts/${accountId}`));

  const openWithdrawal = {
    id: withdrawalId,
    accountId,
    customerId,
    nominatedBankAccount: { id: "n1", bankName: "ANZ", accountName: "J Lee", accountNumber: "****8900" },
    amount: 120,
    currency: "USD",
    reference: "K7M3Q9PXB",
    memo: null,
    status: "Requested",
    requestedBy: { id: "e1", name: "Ann Adviser" },
    requestedAt: "2026-11-22T03:00:00Z",
    decision: null,
    payment: null,
    payoutTransactionId: null,
    returnTransactionId: null,
    failureReason: null,
    returnReason: null,
    accountClosureId: null,
    rowVersion: "AAAA",
  };

  function follows(a: HTMLElement, b: HTMLElement) {
    return Boolean(a.compareDocumentPosition(b) & Node.DOCUMENT_POSITION_FOLLOWING);
  }

  it("says Nothing in progress. when no open order, transfer, withdrawal or adjustment has a row", async () => {
    renderFees(feeUser(), [accountPageRoute], `/accounts/${accountId}`, serve(account()));

    const section = (await screen.findByRole("heading", { name: "In progress" })).closest("section") as HTMLElement;
    expect(await within(section).findByText("Nothing in progress.")).toBeInTheDocument();
  });

  it("holds the cash figures, then the value chart, then In progress with the open withdrawals under their title", async () => {
    const withWithdrawal: Handler = (request) =>
      path(request) === "/withdrawals" ? page([openWithdrawal]) : serve(account())(request);
    renderFees(feeUser(), [accountPageRoute], `/accounts/${accountId}`, withWithdrawal);

    const progress = await screen.findByRole("heading", { name: "In progress" });
    const section = progress.closest("section") as HTMLElement;
    const withdrawals = await within(section).findByRole("heading", { name: "Open withdrawals" });
    expect(within(section).queryByText("Nothing in progress.")).not.toBeInTheDocument();
    const cash = screen.getByText("Cash", { selector: "dt" });
    const chart = screen.getByRole("heading", { name: "Value and return" });
    expect(follows(cash, chart)).toBe(true);
    expect(follows(chart, progress)).toBe(true);
    expect(follows(progress, withdrawals)).toBe(true);
  });
});

describe("the tabs Holdings and Activity (PS12, PS13)", () => {
  const portfolioId = "pppppppp-0000-0000-0000-000000000001";
  const instrumentId = "dddddddd-0000-0000-0000-000000000001";
  const holding = {
    id: "hhhhhhhh-0000-0000-0000-000000000001",
    accountId,
    instrumentId,
    symbol: "DEMO",
    name: "Demo Fund",
    quantity: 100,
    cost: 5000,
    costCurrency: "USD",
  };

  function transaction(n: number) {
    return {
      id: `tttttttt-0000-0000-0000-${String(n).padStart(12, "0")}`,
      tenantId: "22222222-2222-2222-2222-222222222222",
      accountId,
      customerId,
      type: "TransferIn",
      cash: [{ accountId, customerId, amount: n, currency: "USD" }],
      bookedAt: "2026-10-11T20:00:00Z",
      memo: null,
      reference: null,
      originalTransactionId: null,
      reversedByTransactionId: null,
      rowVersion: "AAAA",
    };
  }

  function withHoldings(assigned: boolean): Handler {
    return (request) => {
      const route = path(request);
      if (route === `/accounts/${accountId}/holdings`) {
        return json({ items: [holding] });
      }
      if (assigned && route === `/accounts/${accountId}/portfolio`) {
        return json({ accountId, portfolioId, status: "Active", rebalance: null });
      }
      if (assigned && route === `/portfolios/${portfolioId}`) {
        return json({
          id: portfolioId,
          tenantId: "22222222-2222-2222-2222-222222222222",
          name: "Growth",
          baseCurrency: "USD",
          isActive: true,
          driftAbsolute: 5,
          driftRelative: 20,
          minimumTrade: 0,
          cashResidualPercent: 1,
          rowVersion: "AAAA",
          lines: [{ instrumentId, targetWeight: 99 }],
        });
      }
      if (route === "/transactions") {
        const pageNumber = Number(new URL(request.url).searchParams.get("page") ?? "1");
        const items = pageNumber === 1 ? Array.from({ length: 20 }, (_, index) => transaction(index + 1)) : [transaction(21)];
        return json({ items, page: pageNumber, pageSize: 20, totalCount: 21 });
      }
      return serve(account())(request);
    };
  }

  it("holds the holdings on Holdings, and neither the cash figures nor the activity", async () => {
    stubBrowser(`/accounts/${accountId}/holdings`);
    renderFees(feeUser(), [accountPageRoute], `/accounts/${accountId}/holdings`, withHoldings(false));

    const table = await screen.findByRole("table", { name: "Holdings" });
    expect(within(table).getByText("DEMO")).toBeInTheDocument();
    expect(currentTab()).toEqual(["Holdings"]);
    expect(screen.queryByRole("table", { name: "Activity" })).not.toBeInTheDocument();
    expect(screen.queryByText("Cash", { selector: "dt" })).not.toBeInTheDocument();
  });

  it("names on Holdings the portfolio the account follows, with a link to the Settings tab, and the Target column", async () => {
    stubBrowser(`/accounts/${accountId}/holdings`);
    renderFees(feeUser(), [accountPageRoute], `/accounts/${accountId}/holdings`, withHoldings(true));

    expect(await screen.findByText("This account follows the portfolio Growth.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Portfolio settings" })).toHaveAttribute("href", `/accounts/${accountId}/settings`);
    const table = screen.getByRole("table", { name: "Holdings" });
    await waitFor(() => expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toContain("Target"));
  });

  it("lists every Transaction on Activity, 20 to a page, with a pager", async () => {
    stubBrowser(`/accounts/${accountId}/activity`);
    const { requests } = renderFees(feeUser(), [accountPageRoute], `/accounts/${accountId}/activity`, withHoldings(false));

    const table = await screen.findByRole("table", { name: "Activity" });
    expect(within(table).getAllByRole("row")).toHaveLength(21);
    expect(currentTab()).toEqual(["Activity"]);
    expect(screen.queryByRole("table", { name: "Holdings" })).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    await waitFor(() => expect(within(screen.getByRole("table", { name: "Activity" })).getAllByRole("row")).toHaveLength(2));
    const pages = requestsTo(requests, "GET", "/transactions").map((request) => new URL(request.url).searchParams);
    expect(pages.map((params) => [params.get("accountId"), params.get("page")])).toEqual([
      [accountId, "1"],
      [accountId, "2"],
    ]);
  });

  it("has neither the holdings nor the activity on Overview", async () => {
    stubBrowser(`/accounts/${accountId}`);
    renderFees(feeUser(), [accountPageRoute], `/accounts/${accountId}`, withHoldings(false));

    expect(await screen.findByRole("heading", { name: "In progress" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Holdings" })).not.toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Activity" })).not.toBeInTheDocument();
  });
});

describe("the tabs Valuation and Advisory fee (PS14)", () => {
  it("shows Value on a day under the header of the account, the tab Valuation current, with no title and no account line of its own", async () => {
    stubBrowser(`/accounts/${accountId}/valuation`);
    renderFees(feeUser(), [accountPageRoute], `/accounts/${accountId}/valuation`, serve(account()));

    expect(await screen.findByRole("heading", { level: 2, name: "Value on a day" })).toBeInTheDocument();
    expect(screen.getAllByRole("heading", { level: 1 }).map((heading) => heading.textContent)).toEqual(["Managed portfolio"]);
    expect(currentTab()).toEqual(["Valuation"]);
    expect(screen.getByLabelText("Day (UTC)")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Managed portfolio" })).not.toBeInTheDocument();
  });

  it("shows the advisory fee of the account under its header, the tab Advisory fee current, with no title and no account line of its own", async () => {
    stubBrowser(`/accounts/${accountId}/advisory-fee`);
    renderFees(feeUser(), [accountPageRoute], `/accounts/${accountId}/advisory-fee`, serve(account()));

    expect(await screen.findByRole("heading", { name: "Charges" })).toBeInTheDocument();
    expect(screen.getAllByRole("heading", { level: 1 }).map((heading) => heading.textContent)).toEqual(["Managed portfolio"]);
    expect(currentTab()).toEqual(["Advisory fee"]);
    expect(screen.queryByRole("link", { name: "Managed portfolio" })).not.toBeInTheDocument();
  });

  it("keeps the sentence of an External account on its advisory fee route, under the header", async () => {
    stubBrowser(`/accounts/${accountId}/advisory-fee`);
    renderFees(feeUser(), [accountPageRoute], `/accounts/${accountId}/advisory-fee`, serve(external));

    expect(await screen.findByText("An External account pays no advisory fee.")).toBeInTheDocument();
    expect(screen.getByRole("heading", { level: 1, name: "Everyday spending" })).toBeInTheDocument();
  });

  it("has no Advisory fee section and no link to the charges on Overview, and no Value on a day button on Holdings", async () => {
    stubBrowser(`/accounts/${accountId}`);
    const schedule: Handler = (request) =>
      path(request) === `/accounts/${accountId}/advisory-fee-schedule`
        ? json({ currency: "USD", current: { effectiveFrom: "2026-01-01", bands: [{ from: 0, ratePercent: 1 }] }, upcoming: [] })
        : serve(account({ advisoryFeeAccrued: 12.5, advisoryFeeAccruedThrough: "2026-11-30" }))(request);
    renderFees(feeUser(), [accountPageRoute], `/accounts/${accountId}`, schedule);

    expect(await screen.findByRole("heading", { name: "In progress" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Advisory fee" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Charges and daily amounts" })).not.toBeInTheDocument();
    await openAccountTab("Holdings");
    expect(await screen.findByRole("heading", { name: "Holdings" })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Value on a day" })).not.toBeInTheDocument();
  });
});

describe("the tab Settings (PS15, PS6)", () => {
  const instructions = {
    accountId,
    bankName: "ANZ",
    accountName: "Client money",
    accountNumber: "06-0123-0456789-00",
    reference: "K7M3Q9PXB",
    currency: "USD",
  };
  const withSettings: Handler = (request) => {
    const route = path(request);
    if (route === `/accounts/${accountId}/deposit-instructions`) {
      return json(instructions);
    }
    if (route === "/portfolios") {
      return page([]);
    }
    return serve(account())(request);
  };

  it("holds Portfolio, Dividends and Deposit instructions, in this order", async () => {
    stubBrowser(`/accounts/${accountId}/settings`);
    renderFees(feeUser(), [accountPageRoute], `/accounts/${accountId}/settings`, withSettings);

    const deposit = await screen.findByRole("heading", { name: "Deposit instructions" });
    const portfolio = await screen.findByRole("heading", { name: "Portfolio" });
    const dividends = screen.getByRole("heading", { name: "Dividends" });
    expect(Boolean(portfolio.compareDocumentPosition(dividends) & Node.DOCUMENT_POSITION_FOLLOWING)).toBe(true);
    expect(Boolean(dividends.compareDocumentPosition(deposit) & Node.DOCUMENT_POSITION_FOLLOWING)).toBe(true);
    expect(currentTab()).toEqual(["Settings"]);
    expect(screen.queryByText("Cash", { selector: "dt" })).not.toBeInTheDocument();
  });

  it("has neither Portfolio, Dividends nor Deposit instructions on Overview", async () => {
    stubBrowser(`/accounts/${accountId}`);
    renderFees(feeUser(), [accountPageRoute], `/accounts/${accountId}`, withSettings);

    expect(await screen.findByRole("heading", { name: "In progress" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Portfolio" })).not.toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Dividends" })).not.toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Deposit instructions" })).not.toBeInTheDocument();
  });

  it("opens the first tab for an External account, which has no Settings (PS6)", async () => {
    stubBrowser(`/accounts/${accountId}/settings`);
    const { router } = renderFees(feeUser(), [accountPageRoute], `/accounts/${accountId}/settings`, serve(external));

    await screen.findByRole("heading", { level: 1, name: "Everyday spending" });
    await waitFor(() => expect(router.state.location.pathname).toBe(`/accounts/${accountId}`));
    await waitFor(() => expect(currentTab()).toEqual(["Overview"]));
  });
});

describe("the actions of an account on the tab of what they change (page structure, Actions)", () => {
  function hrefOf(name: string) {
    return screen.getByRole("link", { name }).getAttribute("href");
  }

  function linksNamed(names: string[]) {
    return names.filter((name) => screen.queryByRole("link", { name }) !== null);
  }

  const handTypes = ["TransferIn", "TransferOut", "Buy", "Sell", "StockIn", "StockOut", "Split", "Bonus", "Scrip"];

  it("gives a Custodial account Transfer, Convert, Withdraw and Adjust on Overview, and Place order and Transfer securities on Holdings", async () => {
    stubBrowser(`/accounts/${accountId}`);
    renderFees(feeUser(), [accountPageRoute], `/accounts/${accountId}`, serve(account()));

    expect(await screen.findByRole("link", { name: "Withdraw" })).toHaveAttribute("href", `/accounts/${accountId}/withdraw`);
    expect(linksNamed(["Transfer", "Convert", "Withdraw", "Adjust", "Place order", "Transfer securities"])).toEqual([
      "Transfer",
      "Convert",
      "Withdraw",
      "Adjust",
    ]);
    expect(hrefOf("Adjust")).toBe(`/accounts/${accountId}/adjust`);
    expect(screen.queryByRole("navigation", { name: "Transaction actions" })).not.toBeInTheDocument();

    await openAccountTab("Holdings");
    expect(await screen.findByRole("link", { name: "Place order" })).toHaveAttribute("href", `/accounts/${accountId}/order`);
    expect(hrefOf("Transfer securities")).toBe(`/accounts/${accountId}/transfer-securities`);
    expect(linksNamed(["Transfer", "Convert", "Withdraw", "Adjust"])).toEqual([]);
  });

  it("gives an Adviser no Adjust", async () => {
    stubBrowser(`/accounts/${accountId}`);
    renderFees(adviser(), [accountPageRoute], `/accounts/${accountId}`, serve(account()));

    expect(await screen.findByRole("link", { name: "Withdraw" })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Adjust" })).not.toBeInTheDocument();
  });

  it("gives an External account Transfer, Convert and Cash in or out on Overview, and New transaction on Holdings and Activity, in place of a link per type", async () => {
    stubBrowser(`/accounts/${accountId}`);
    renderFees(feeUser(), [accountPageRoute], `/accounts/${accountId}`, serve(external));

    expect(await screen.findByRole("link", { name: "Cash in or out" })).toHaveAttribute(
      "href",
      `/accounts/${accountId}/transactions/new?type=TransferIn`,
    );
    expect(linksNamed(["Transfer", "Convert", "Cash in or out", "New transaction"])).toEqual(["Transfer", "Convert", "Cash in or out"]);
    expect(linksNamed(handTypes)).toEqual([]);

    await openAccountTab("Holdings");
    expect(await screen.findByRole("link", { name: "New transaction" })).toHaveAttribute(
      "href",
      `/accounts/${accountId}/transactions/new?type=Buy`,
    );
    expect(linksNamed(handTypes)).toEqual([]);

    await openAccountTab("Activity");
    expect(await screen.findByRole("link", { name: "New transaction" })).toHaveAttribute(
      "href",
      `/accounts/${accountId}/transactions/new?type=Buy`,
    );
  });

  it("gives a closing account no action on any tab", async () => {
    stubBrowser(`/accounts/${accountId}`);
    const closing = account({
      closure: { id: "c1", status: "InProgress", payoutAmount: 300, withdrawalId, requestedAt: "2026-11-22T03:00:00Z", completedAt: null },
    });
    renderFees(feeUser(), [accountPageRoute], `/accounts/${accountId}`, serve(closing));

    expect(await screen.findByText(/^Being closed\./)).toBeInTheDocument();
    await screen.findByRole("heading", { name: "In progress" });
    expect(linksNamed(["Transfer", "Convert", "Withdraw", "Adjust"])).toEqual([]);
    await openAccountTab("Holdings");
    await screen.findByRole("heading", { name: "Holdings" });
    expect(linksNamed(["Place order", "Transfer securities"])).toEqual([]);
    expect(screen.queryByRole("button", { name: "Place order" })).not.toBeInTheDocument();
  });
});

describe("each tab reads what it shows (PS5, PS35)", () => {
  // The reads of each block of a Custodial account, by the path they start with.
  const reads = {
    holdings: `/accounts/${accountId}/holdings`,
    activity: "/transactions",
    // adviser-portal-performance RT1: the section "Value and return" of a Custodial account reads its performance.
    chart: `/accounts/${accountId}/performance`,
    day: `/accounts/${accountId}/valuation`,
    orders: "/orders",
    transfers: "/in-kind-transfers",
    withdrawals: "/withdrawals",
    // adviser-portal-fund-dealing UD19: the applications and redemptions that wait.
    instructions: "/dealing-instructions",
    adjustments: "/adjustment-requests",
    deposit: `/accounts/${accountId}/deposit-instructions`,
    portfolios: "/portfolios",
    schedule: `/accounts/${accountId}/advisory-fee-schedule`,
    charges: `/accounts/${accountId}/advisory-fee-charges`,
    accruals: `/accounts/${accountId}/advisory-fee-accruals`,
  };
  type Read = keyof typeof reads;
  const overview: Read[] = ["chart", "orders", "transfers", "withdrawals", "instructions", "adjustments"];
  const holdings: Read[] = ["holdings"];
  const activity: Read[] = ["activity"];
  const valuation: Read[] = ["day"];
  const advisoryFee: Read[] = ["schedule", "charges", "accruals"];
  const settings: Read[] = ["deposit", "portfolios"];
  const all = [...overview, ...holdings, ...activity, ...valuation, ...advisoryFee, ...settings];

  function sent(requests: Request[], read: Read) {
    return requests.some((request) => {
      const route = path(request);
      if (read === "chart") {
        return route === reads.chart;
      }
      if (read === "day") {
        // The valuation of a day, read live or as stored.
        return route === reads.day || route.startsWith(`/accounts/${accountId}/valuations/`);
      }
      return route.startsWith(reads[read]);
    });
  }

  it.each([
    ["Overview", "", overview, "In progress"],
    ["Holdings", "/holdings", holdings, "Holdings"],
    ["Activity", "/activity", activity, "Activity"],
    ["Valuation", "/valuation", valuation, "Value on a day"],
    ["Advisory fee", "/advisory-fee", advisoryFee, "Charges"],
    ["Settings", "/settings", settings, "Deposit instructions"],
  ] as const)("sends on %s the reads of its blocks and none of another tab", async (_tab, suffix, own, heading) => {
    stubBrowser(`/accounts/${accountId}${suffix}`);
    const valued = serve(account({ valuedThrough: "2026-11-30" }));
    const { requests } = renderFees(feeUser(), [accountPageRoute], `/accounts/${accountId}${suffix}`, valued);

    await screen.findByRole("heading", { name: heading });
    await waitFor(() => expect(own.filter((read) => !sent(requests, read))).toEqual([]));
    expect(all.filter((read) => !own.includes(read) && sent(requests, read))).toEqual([]);
  });
});

describe("the account page for a ComplianceOfficer (adviser-portal-compliance-officer-accounts CO3, CO4)", () => {
  const custodialBase = `/accounts/${officerWorld.custodialId}`;
  const externalBase = `/accounts/${officerWorld.externalId}`;
  const closedBase = `/accounts/${officerWorld.closedId}`;

  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  function asOfficer(path: string) {
    const me = officerWorld.officer();
    return renderPortal(me, appRoutes, path, officerWorld.signedIn(me));
  }

  function asAdmin(path: string) {
    const me = feeUser();
    return renderPortal(me, appRoutes, path, officerWorld.signedIn(me));
  }

  it.each([
    ["a Custodial account", custodialBase],
    ["an External account", externalBase],
  ])("shows the four tabs Overview, Holdings, Activity and Valuation for %s", async (_, base) => {
    asOfficer(base);

    await screen.findByRole("navigation", { name: "Account pages" }, { timeout: 3000 });
    expect(tabsShown()).toEqual([
      ["Overview", base],
      ["Holdings", `${base}/holdings`],
      ["Activity", `${base}/activity`],
      ["Valuation", `${base}/valuation`],
    ]);
  });

  it.each(["Holdings", "Activity", "Valuation"])("opens the tab %s", async (name) => {
    asOfficer(custodialBase);

    await openAccountTab(name);
    await waitFor(() => expect(currentTab()).toEqual([name]));
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it.each([
    `${custodialBase}/advisory-fee`,
    `${custodialBase}/settings`,
    `${custodialBase}/close`,
    `${custodialBase}/withdraw`,
    `${custodialBase}/order`,
    `${custodialBase}/transfer`,
    `${custodialBase}/convert`,
    `${custodialBase}/transfer-securities`,
    `${custodialBase}/adjust`,
    `${externalBase}/transactions/new`,
  ])("shows /forbidden on %s", async (path) => {
    asOfficer(path);

    expect(await screen.findByRole("heading", { name: "Forbidden" }, { timeout: 3000 })).toBeInTheDocument();
  });

  it("names the account and its Customer, as a link, with no Close", async () => {
    asOfficer(custodialBase);

    expect(await screen.findByRole("heading", { level: 1, name: "Managed portfolio" }, { timeout: 3000 })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: officerWorld.customer.name })).toHaveAttribute("href", `/customers/${officerWorld.customerId}`);
    expect(screen.queryByRole("link", { name: "Close" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Close" })).not.toBeInTheDocument();
  });

  it("shows on a closed account no Reopen and no notice of a closure, and sends no read of the closure", async () => {
    const { requests } = asOfficer(closedBase);

    expect(await screen.findByRole("heading", { level: 1, name: "Old portfolio" }, { timeout: 3000 })).toBeInTheDocument();
    expect(await screen.findByText("Nothing in progress.")).toBeInTheDocument();
    expect(screen.getByText("Closed")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Reopen" })).not.toBeInTheDocument();
    expect(screen.queryByText(/Closed by account closure/)).not.toBeInTheDocument();
    expect(requests.filter((request) => new URL(request.url).pathname.includes("/closures"))).toEqual([]);
  });

  it("shows the notice of a closure to a TenantAdmin (CO9)", async () => {
    asAdmin(closedBase);

    expect(await screen.findByText("Closed by account closure on 2026-12-01", {}, { timeout: 3000 })).toBeInTheDocument();
  });

  it("shows on Overview the cash figures, Value and return and, in In progress, the transfers and the withdrawals only, with no action", async () => {
    const { requests } = asOfficer(custodialBase);

    expect(await screen.findByRole("heading", { name: "Open withdrawals" }, { timeout: 3000 })).toBeInTheDocument();
    expect(await screen.findByRole("heading", { name: "Open transfers" })).toBeInTheDocument();
    expect(screen.getByText("Available to withdraw")).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Value and return" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Open orders" })).not.toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Adjustments waiting for approval" })).not.toBeInTheDocument();
    expect(screen.queryByText("Nothing in progress.")).not.toBeInTheDocument();
    for (const name of ["Transfer", "Convert", "Withdraw", "Adjust"]) {
      expect(screen.queryByRole("link", { name })).not.toBeInTheDocument();
    }
    const paths = requests.map((request) => new URL(request.url).pathname);
    expect(paths).not.toContain("/api/orders");
    expect(paths).not.toContain("/api/adjustment-requests");
  });

  it("shows the open orders and the actions on Overview to a TenantAdmin (CO9)", async () => {
    asAdmin(custodialBase);

    expect(await screen.findByRole("heading", { name: "Open orders" }, { timeout: 3000 })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Withdraw" })).toBeInTheDocument();
  });

  it("shows on Overview of an External account no Cash in or out", async () => {
    asOfficer(externalBase);

    expect(await screen.findByText("Cash balance", {}, { timeout: 3000 })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Cash in or out" })).not.toBeInTheDocument();
  });

  it("shows on Holdings the holdings with no Target column, no line about a portfolio and no action, and reads no portfolio", async () => {
    const { requests } = asOfficer(`${custodialBase}/holdings`);

    const table = await screen.findByRole("table", { name: "Holdings" }, { timeout: 3000 });
    expect(within(table).getByText("ACME.SIM")).toBeInTheDocument();
    expect(within(table).queryByRole("columnheader", { name: "Target" })).not.toBeInTheDocument();
    expect(screen.queryByText(/This account follows the portfolio/)).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Place order" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Transfer securities" })).not.toBeInTheDocument();
    const paths = requests.map((request) => new URL(request.url).pathname);
    expect(paths.filter((path) => path.endsWith("/portfolio") || path.startsWith("/api/portfolios"))).toEqual([]);
  });

  it("shows the Target column on Holdings to a TenantAdmin (CO9)", async () => {
    asAdmin(`${custodialBase}/holdings`);

    const table = await screen.findByRole("table", { name: "Holdings" }, { timeout: 3000 });
    expect(await within(table).findByRole("columnheader", { name: "Target" })).toBeInTheDocument();
  });

  it("shows on Holdings of an External account no New transaction", async () => {
    asOfficer(`${externalBase}/holdings`);

    expect(await screen.findByRole("table", { name: "Holdings" }, { timeout: 3000 })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "New transaction" })).not.toBeInTheDocument();
  });

  it("shows on Activity every Transaction with its type as a link, and no Reverse and no New transaction", async () => {
    asOfficer(`${externalBase}/activity`);

    const table = await screen.findByRole("table", { name: "Activity" }, { timeout: 3000 });
    expect(within(table).getByRole("link", { name: "Buy" })).toHaveAttribute("href", `/transactions/${officerWorld.buyId}`);
    expect(screen.queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "New transaction" })).not.toBeInTheDocument();
  });

  it("shows Reverse on Activity to a TenantAdmin (CO9)", async () => {
    asAdmin(`${externalBase}/activity`);

    expect(await screen.findByRole("button", { name: "Reverse" }, { timeout: 3000 })).toBeInTheDocument();
  });
});

describe("the tabs of an account behind a gate of the router", () => {
  beforeEach(() => stubBrowser("/"));

  it.each([
    ["a TenantAdmin", feeUser()],
    ["an Adviser", adviser()],
  ])("gives the tab Settings the account of its page, for %s", async (_who, me) => {
    renderPortal(me, appRoutes, `/accounts/${officerWorld.custodialId}/settings`, officerWorld.signedIn(me));

    expect(await screen.findByRole("heading", { name: "Portfolio" }, { timeout: 3000 })).toBeInTheDocument();
    expect(screen.queryByText(/Unexpected Application Error/)).not.toBeInTheDocument();
  });
});
