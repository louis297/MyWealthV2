import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { CloseAccountPage } from "@/features/accountClosures/CloseAccountPage";
import { AdjustmentDetailPage } from "@/features/adjustmentRequests/AdjustmentDetailPage";
import { AdjustmentsListPage } from "@/features/adjustmentRequests/AdjustmentsListPage";
import { CorporateActionPage } from "@/features/corporateActions/CorporateActionPage";
import { TransferSecuritiesPage } from "@/features/inKindTransfers/TransferSecuritiesPage";
import { OrderDetailPage } from "@/features/orders/OrderDetailPage";
import { OrdersListPage } from "@/features/orders/OrdersListPage";
import { CreateAdjustmentPage } from "@/features/transactions/CreateAdjustmentPage";
import { CreateInternalTransferPage } from "@/features/transactions/CreateInternalTransferPage";
import { TransactionDetailPage } from "@/features/transactions/TransactionDetailPage";
import { TransactionsListPage } from "@/features/transactions/TransactionsListPage";
import { WithdrawPage } from "@/features/withdrawals/WithdrawPage";
import { feeUser, json, renderFees, stubBrowser } from "@/test/fees";
import { fundAccount, fundAccountId, fundId, fundName, ofFund, page, pathOf } from "@/test/managedFunds";

const recordId = "99999999-0000-0000-0000-000000000001";
const fph = { id: "11111111-0000-0000-0000-000000000001", symbol: "FPH", name: "Fisher & Paykel Healthcare" };
const person = { id: "eeeeeeee-0000-0000-0000-000000000001", name: "Tessa Admin" };
const noCustomer = { customerId: null, customerName: null, ...ofFund };
const accountName = "Example Balanced Fund NZD";

const leg = { accountId: fundAccountId, accountName, ...noCustomer };
const transaction = {
  id: recordId,
  tenantId: "22222222-2222-2222-2222-222222222222",
  type: "Buy",
  source: { kind: "Order", id: null },
  cash: [{ ...leg, role: "Principal", amount: -350, currency: "NZD", fee: null }],
  security: [{ ...leg, instrumentId: fph.id, symbol: fph.symbol, instrumentName: fph.name, quantity: 10, cost: 350, costCurrency: "NZD" }],
  bookedAt: "2026-12-21T02:00:00Z",
  rowVersion: "AAAA",
};
const order = {
  id: recordId, accountId: fundAccountId, ...noCustomer, instrument: fph, side: "Buy", type: "Market", timeInForce: "Day",
  quantity: 10, filledQuantity: 0, openQuantity: 10, currency: "NZD", referencePrice: 35, referencePriceDate: "2026-12-18",
  priceLimit: 36.75, reservedCash: 367.5, reservedQuantity: 0, averagePrice: null, status: "Working", memo: null, placedBy: person,
  placedAt: "2026-12-21T02:00:00Z", send: null, rejectReason: null, cancelRequest: null, closedAt: null, closeReason: null,
  fills: [], rowVersion: "AAAA",
};
const adjustment = {
  id: recordId, accountId: fundAccountId, ...noCustomer, reason: "EntryError", memo: "Wrong amount", reference: null, amount: -5,
  currency: "NZD", security: null, status: "Requested", requestedBy: person, requestedAt: "2026-12-21T02:00:00Z", decision: null,
  transactionId: null, rowVersion: "AAAA",
};
const corporateAction = {
  id: recordId, instrument: fph, kind: "Split", ratioNew: 2, ratioHeld: 1, exDate: "2026-12-01", recordDate: null, paymentDate: null,
  origin: "Manual", status: "Applied", memo: null, createdBy: person, createdAt: "2026-11-22T03:15:02Z",
  effectiveAt: "2026-12-01T03:00:00Z", effectiveBy: person, appliedAt: "2026-12-01T03:41:02Z", cancelledAt: null, cancelledBy: null,
  cancelNote: null, entitlements: { total: 1, posted: 1, pending: 0, notApplied: 0 }, rowVersion: "AAAA",
};
const entitlement = {
  accountId: fundAccountId, accountName, ...noCustomer, status: "Posted", reason: null, quantityBefore: 100, quantityAfter: 200,
  transactionId: recordId, postedAt: "2026-12-01T03:41:02Z",
};

const answers: Record<string, () => Response> = {
  [`/accounts/${fundAccountId}`]: () => json(fundAccount()),
  [`/accounts/${fundAccountId}/holdings`]: () => json({ items: [] }),
  "/transactions": () => page([transaction]),
  [`/transactions/${recordId}`]: () => json(transaction),
  "/orders": () => page([order]),
  [`/orders/${recordId}`]: () => json(order),
  "/adjustment-requests": () => page([adjustment]),
  [`/adjustment-requests/${recordId}`]: () => json(adjustment),
  [`/corporate-actions/${recordId}`]: () => json(corporateAction),
  [`/corporate-actions/${recordId}/entitlements`]: () => page([entitlement]),
  "/withdrawals": () => page([]),
  "/instruments": () => page([]),
  "/nominated-bank-accounts": () => page([]),
};

const routes = [
  { path: "/transactions", element: <TransactionsListPage /> },
  { path: "/transactions/:id", element: <TransactionDetailPage /> },
  { path: "/orders", element: <OrdersListPage /> },
  { path: "/orders/:id", element: <OrderDetailPage /> },
  { path: "/adjustments", element: <AdjustmentsListPage /> },
  { path: "/adjustments/:id", element: <AdjustmentDetailPage /> },
  { path: "/corporate-actions/:id", element: <CorporateActionPage /> },
  { path: "/accounts/:id/withdraw", element: <WithdrawPage /> },
  { path: "/accounts/:id/transfer", element: <CreateInternalTransferPage /> },
  { path: "/accounts/:id/transfer-securities", element: <TransferSecuritiesPage /> },
  { path: "/accounts/:id/close", element: <CloseAccountPage /> },
  { path: "/accounts/:id/adjust", element: <CreateAdjustmentPage /> },
];

function open(path: string) {
  stubBrowser(path);
  return renderFees(feeUser(), routes, path, (request) =>
    request.method === "GET" ? answers[pathOf(request)]?.() : undefined);
}

const toFund = `/managed-funds/${fundId}`;

function expectNoCustomer(requests: Request[]) {
  expect(document.querySelector('a[href*="null"]')).toBeNull();
  expect(requests.map(pathOf).filter((path) => path.startsWith("/users/customers"))).toEqual([]);
}

describe("A row of a fund account on the pages of today (adviser-portal-managed-funds FU36)", () => {
  beforeEach(() => stubBrowser("/"));

  it.each([
    ["the Transactions list", "/transactions", "Transactions", 1],
    ["the cash legs of a Transaction", `/transactions/${recordId}`, "Cash legs", 1],
    ["the security legs of a Transaction", `/transactions/${recordId}`, "Security legs", 1],
    ["the Orders list", "/orders", "Orders", 1],
    ["the adjustment requests", "/adjustments", "Adjustment requests", 1],
    ["the entitlements of a corporate action", `/corporate-actions/${recordId}`, "Entitlements", 1],
  ])("shows the fund as a link in the cell of the Customer on %s", async (_page, path, name, count) => {
    const { requests } = open(path);

    const link = await waitFor(() => {
      const table = screen.queryByRole("table", { name }) ?? screen.getByRole("table");
      const links = within(table).getAllByRole("link", { name: fundName });
      expect(links).toHaveLength(count);
      return links[0];
    });
    expect(link).toHaveAttribute("href", toFund);
    expectNoCustomer(requests);
  });

  it("shows the fund as a link on the page of an order, under the label Fund", async () => {
    const { requests } = open(`/orders/${recordId}`);

    expect(await screen.findByRole("link", { name: fundName })).toHaveAttribute("href", toFund);
    expect(screen.getByText("Fund")).toBeInTheDocument();
    expect(screen.queryByText("Customer")).not.toBeInTheDocument();
    expectNoCustomer(requests);
  });

  it.each([
    ["a withdrawal", "withdraw"],
    ["a transfer", "transfer"],
    ["a transfer of securities", "transfer-securities"],
    ["the closure of a Custodial account", "close"],
  ])("says that a fund account has no form for %s, and reads no bank account", async (_form, form) => {
    const { requests } = open(`/accounts/${fundAccountId}/${form}`);

    expect(await screen.findByText("This is an account of a managed fund. This form is for the account of a customer.")).toBeInTheDocument();
    expect(screen.queryByRole("button")).not.toBeInTheDocument();
    expect(requests.map(pathOf)).not.toContain("/nominated-bank-accounts");
    expectNoCustomer(requests);
  });

  it.each([
    ["the form", `/accounts/${fundAccountId}/adjust`, "Adjust"],
    ["the request", `/adjustments/${recordId}`, "Wrong amount"],
  ])("does not say that a Customer sees the memo of an adjustment, on %s", async (_page, path, text) => {
    const { requests } = open(path);

    await screen.findAllByText(text);
    await screen.findAllByText(new RegExp(accountName));
    expect(requests.map(pathOf)).toContain(`/accounts/${fundAccountId}`);
    expect(screen.queryByText(/customer sees this memo/i)).not.toBeInTheDocument();
  });
});
