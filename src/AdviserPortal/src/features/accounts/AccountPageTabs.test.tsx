import { screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { accountPageRoute } from "@/test/accountPage";
import { adviser, feeUser, json, renderFees, stubBrowser, type Handler } from "@/test/fees";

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
      route === `/accounts/${accountId}/advisory-fee-schedule`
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
    const chart = screen.getByRole("heading", { name: "Value over the last 90 days" });
    expect(follows(cash, chart)).toBe(true);
    expect(follows(chart, progress)).toBe(true);
    expect(follows(progress, withdrawals)).toBe(true);
  });
});
