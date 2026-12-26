import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { CloseAccountPage } from "@/features/accountClosures/CloseAccountPage";
import { CreateFxConversionPage } from "@/features/transactions/CreateFxConversionPage";
import { accountPageRoute } from "@/test/accountPage";
import { officer } from "@/test/complianceOfficer";
import { feeUser, json, problem, renderFees, requestsTo, stubBrowser, type Handler } from "@/test/fees";
import { fund, fundAccount, fundAccountId, fundId, fundName, otherFundAccountId, page, pathOf } from "@/test/managedFunds";

const base = `/accounts/${fundAccountId}`;
const holding = {
  id: "h1", accountId: fundAccountId, instrumentId: "d1", symbol: "FPH", name: "Fisher & Paykel Healthcare", quantity: 100,
  cost: 3500, costCurrency: "NZD", reservedQuantity: 0, unsettledQuantity: 0,
};
const usdAccount = fundAccount({ id: otherFundAccountId, name: "Example Balanced Fund USD", currency: "USD" });

/** Answers the reads of the page of a fund account; `account` is the account as it is now. */
function serve(account: () => unknown = () => fundAccount(), extra: Handler = () => undefined): Handler {
  return async (request) => {
    const answer = await extra(request);
    if (answer) {
      return answer;
    }
    switch (`${request.method} ${pathOf(request)}`) {
      case `GET ${base}`:
        return json(account());
      case `GET ${base}/holdings`:
        return json({ items: [holding] });
      case `GET /managed-funds/${fundId}`:
        return json(fund());
      case `GET ${base}/deposit-instructions`:
        return json({ accountId: fundAccountId, currency: "NZD", reference: "FUNDREF01", bankName: "Simulator Bank", accountName: fundName, accountNumber: "SIM-FUND-NZD" });
      case "GET /orders":
      case "GET /adjustment-requests":
      case "GET /withdrawals":
      case "GET /in-kind-transfers":
      case "GET /transactions":
        return page([]);
      default:
        return undefined;
    }
  };
}

const routes = [
  accountPageRoute,
  { path: "/accounts/:id/convert", element: <CreateFxConversionPage /> },
  { path: "/accounts/:id/close", element: <CloseAccountPage /> },
  { path: "/managed-funds/:id", element: <p>Fund page</p> },
];

function open(path = base, handler: Handler = serve(), me = feeUser()) {
  stubBrowser(path);
  return renderFees(me, routes, path, handler);
}

const customerReads = (requests: Request[]) => requests.map(pathOf).filter((path) => path.startsWith("/users/customers"));
const tabsShown = () =>
  within(screen.getByRole("navigation", { name: "Account pages" })).getAllByRole("link").map((link) => link.textContent);

describe("The page of a fund account (adviser-portal-managed-funds FU33 to FU35)", () => {
  beforeEach(() => stubBrowser(base));

  it("names its fund as a link in the place of a Customer, and reads no Customer (FU33)", async () => {
    const { requests } = open();

    expect(await screen.findByRole("heading", { level: 1, name: "Example Balanced Fund NZD" })).toBeInTheDocument();
    const link = await screen.findByRole("link", { name: fundName });
    expect(link).toHaveAttribute("href", `/managed-funds/${fundId}`);
    expect(link.parentElement).toHaveTextContent(`Fund account of ${fundName}`);
    await screen.findByText("Nothing in progress.");
    expect(document.querySelector('a[href*="null"]')).toBeNull();
    expect(customerReads(requests)).toEqual([]);
  });

  it("reads no Customer for a Closed account either, and Reopen is as today (FU33)", async () => {
    vi.stubGlobal("confirm", vi.fn(() => true));
    const { requests } = open(base, serve(() => fundAccount({ status: "Closed", isActive: false }), (request) =>
      request.method === "POST" ? new Response(null, { status: 204 }) : undefined));

    fireEvent.click(await screen.findByRole("button", { name: "Reopen" }));
    await waitFor(() => expect(requestsTo(requests, "POST", `${base}/reopen`)).toHaveLength(1));
    expect(customerReads(requests)).toEqual([]);
  });

  it("has five tabs and no tab Advisory fee, and its Overview neither the value and return nor the figures of a Customer (FU34)", async () => {
    const { requests } = open(base, serve(() => fundAccount({ unpaidAdvisoryFee: 5, accruedInterest: 1.25, interestAccruedThrough: "2026-12-24" })));

    await screen.findByText("Nothing in progress.");
    expect(tabsShown()).toEqual(["Overview", "Holdings", "Activity", "Valuation", "Settings"]);
    expect(screen.queryByRole("heading", { name: "Value and return" })).not.toBeInTheDocument();
    expect(screen.queryByText("Advisory fee unpaid")).not.toBeInTheDocument();
    expect(screen.queryByText("Interest accrued, not yet paid")).not.toBeInTheDocument();
    expect(screen.getByText("Available to withdraw")).toBeInTheDocument();
    const asked = requests.map(pathOf);
    expect(asked).toContain("/orders");
    expect(asked).toContain("/adjustment-requests");
    expect(asked.filter((path) => ["/withdrawals", "/in-kind-transfers", `${base}/performance`, `${base}/valuations`].includes(path))).toEqual([]);
  });

  it("shows only Deposit instructions on Settings, with the other sentence for a fund with a unit (FU34)", async () => {
    const { requests } = open(`${base}/settings`);

    expect(
      await screen.findByText("Money comes into a fund with units by an application. A deposit with this account's reference is not matched."),
    ).toBeInTheDocument();
    expect(screen.getAllByRole("heading", { level: 2 }).map((heading) => heading.textContent)).toEqual(["Deposit instructions"]);
    expect(screen.queryByText("SIM-FUND-NZD")).not.toBeInTheDocument();
    const asked = requests.map(pathOf);
    expect(asked.filter((path) => path.startsWith("/portfolios") || path.includes("/portfolio") || path.startsWith("/users/customers"))).toEqual([]);
  });

  it("shows where to pay in for a fund with no unit (FU34)", async () => {
    open(`${base}/settings`, serve(undefined, (request) => (pathOf(request) === `/managed-funds/${fundId}` ? json(fund({ unit: null })) : undefined)));

    expect(await screen.findByText("SIM-FUND-NZD")).toBeInTheDocument();
    expect(screen.getByText("FUNDREF01")).toBeInTheDocument();
    expect(screen.queryByText(/Money comes into a fund with units/)).not.toBeInTheDocument();
  });

  it("offers Convert and Adjust on the cash and Place order on the holdings, and none of the three that leave the fund (FU35)", async () => {
    const { requests } = open();

    expect(await screen.findByRole("link", { name: "Convert" })).toHaveAttribute("href", `${base}/convert`);
    expect(screen.getByRole("link", { name: "Adjust" })).toHaveAttribute("href", `${base}/adjust`);
    for (const name of ["Transfer", "Withdraw"]) {
      expect(screen.queryByRole("link", { name })).not.toBeInTheDocument();
    }
    fireEvent.click(within(screen.getByRole("navigation", { name: "Account pages" })).getByRole("link", { name: "Holdings" }));

    expect(await screen.findByRole("link", { name: "Place order" })).toHaveAttribute("href", `${base}/order`);
    const table = screen.getByRole("table", { name: "Holdings" });
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual(["Symbol", "Name", "Quantity", "Cost", "Cost currency"]);
    expect(screen.queryByRole("link", { name: "Transfer securities" })).not.toBeInTheDocument();
    expect(requests.map(pathOf).filter((path) => path.includes("/portfolio"))).toEqual([]);
  });

  it("closes with the plain close after one question, and shows a 400 of the server (FU35)", async () => {
    const ask = vi.fn(() => true);
    vi.stubGlobal("confirm", ask);
    const { requests } = open(base, serve(undefined, (request) =>
      request.method === "POST" ? problem(400, { errors: { "": ["The account holds cash."] } }) : undefined));

    expect(screen.queryByRole("link", { name: "Close" })).not.toBeInTheDocument();
    fireEvent.click(await screen.findByRole("button", { name: "Close" }));

    expect(await screen.findByText("The account holds cash.")).toBeInTheDocument();
    expect(ask).toHaveBeenCalledTimes(1);
    expect(JSON.parse(await requestsTo(requests, "POST", `${base}/close`)[0].clone().text())).toEqual({ rowVersion: "AAAA" });
  });

  it("converts to another Open account of the same fund only (FU35)", async () => {
    const { requests } = open(`${base}/convert`, serve(undefined, (request) =>
      request.method === "GET" && pathOf(request) === "/accounts" ? page([fundAccount(), usdAccount]) : undefined));

    expect(await screen.findByRole("radio", { name: /Example Balanced Fund USD/ })).toBeEnabled();
    const asked = requestsTo(requests, "GET", "/accounts").map((request) => new URL(request.url).searchParams);
    expect(asked.map((params) => [params.get("managedFundId"), params.get("status"), params.has("customerId")])).toEqual([[fundId, "Open", false]]);
    expect(screen.getByText(`From Example Balanced Fund NZD (${fundName})`)).toBeInTheDocument();
    expect(customerReads(requests)).toEqual([]);
  });

  it("asks for another account of the fund when it has none in another currency (FU35)", async () => {
    open(`${base}/convert`, serve(undefined, (request) =>
      request.method === "GET" && pathOf(request) === "/accounts" ? page([fundAccount()]) : undefined));

    expect(await screen.findByText("No open account in another currency. Open one for this fund first.")).toBeInTheDocument();
  });

  it("gives a ComplianceOfficer the tabs of any account, with no action and no read of a Customer (FU34)", async () => {
    const { requests } = open(`${base}/holdings`, serve(), officer());

    await screen.findByRole("table", { name: "Holdings" });
    expect(tabsShown()).toEqual(["Overview", "Holdings", "Activity", "Valuation"]);
    expect(screen.queryByRole("heading", { name: "Portfolio and advice" })).not.toBeInTheDocument();
    for (const name of ["Close", "Place order"]) {
      expect(screen.queryByRole("link", { name }) ?? screen.queryByRole("button", { name })).toBeNull();
    }
    expect(requests.map(pathOf).filter((path) => path.startsWith("/users/customers") || path.includes("/portfolio"))).toEqual([]);
  });
});
