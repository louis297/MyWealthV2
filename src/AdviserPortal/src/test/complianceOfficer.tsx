import { givenId } from "@/test/adviceRecords";
import { nothingToReview } from "@/test/advice";
import { customer, customerId, tenant } from "@/test/dueDiligence";
import { exampleAccountPerformance } from "@/test/performance";
import { feeUser, json, type Handler } from "@/test/fees";

// adviser-portal-compliance-officer-accounts "Tests": the reads of the pages of an account, of a Transaction, of a
// withdrawal and of a transfer, answered for every role, so that one world shows what the role sees and what a
// TenantAdmin sees.

/** Morgan, a ComplianceOfficer, who holds the compliance permissions (compliance-role R9). */
export const officer = () =>
  feeUser({ id: "44444444-4444-4444-4444-444444444444", name: "Morgan Reid", role: "complianceOfficer" });

export { customer, customerId };

export const custodialId = "c0c0c0c0-0000-4000-8000-000000000001";
export const externalId = "c0c0c0c0-0000-4000-8000-000000000002";
export const closedId = "c0c0c0c0-0000-4000-8000-000000000003";
export const buyId = "7a7a7a7a-0000-4000-8000-000000000001";
export const fillId = "7a7a7a7a-0000-4000-8000-000000000002";
export const splitId = "7a7a7a7a-0000-4000-8000-000000000003";
export const feeCollectionId = "7a7a7a7a-0000-4000-8000-000000000004";
export const chargeId = "6f6f6f6f-0000-4000-8000-000000000001";
export const withdrawalId = "3d3d3d3d-0000-4000-8000-000000000001";
export const transferId = "4e4e4e4e-0000-4000-8000-000000000001";
export const orderId = "5f5f5f5f-0000-4000-8000-000000000001";
export const corporateActionId = "6a6a6a6a-0000-4000-8000-000000000001";
export const scheduleId = "6b6b6b6b-0000-4000-8000-000000000001";
export const closureId = "6c6c6c6c-0000-4000-8000-000000000001";
export const portfolioId = "6d6d6d6d-0000-4000-8000-000000000001";
export const bankAccountId = "6e6e6e6e-0000-4000-8000-000000000001";
const acmeId = "8a8a8a8a-0000-4000-8000-000000000001";
const ann = { id: "eeeeeeee-0000-0000-0000-000000000001", name: "Ann Adviser" };

function account(overrides: Record<string, unknown>) {
  return {
    id: custodialId,
    tenantId: tenant.id,
    customerId,
    customerName: customer.name,
    name: "Managed portfolio",
    type: "Brokerage",
    custodyMode: "Custodial",
    currency: "USD",
    depositReference: "K7M3Q9PXB",
    cashBalance: 300,
    reservedCash: 0,
    availableCash: 300,
    withdrawableCash: 300,
    status: "Open",
    isActive: true,
    rowVersion: "AAAA",
    closure: null,
    valuedThrough: null,
    ...overrides,
  };
}

export const custodial = account({});
export const external = account({
  id: externalId,
  name: "Share trading",
  custodyMode: "External",
  currency: "NZD",
  depositReference: null,
});
/** A Custodial account closed by an account closure, whose notice reads the closure (account-closures.read). */
export const closed = account({
  id: closedId,
  name: "Old portfolio",
  status: "Closed",
  cashBalance: 0,
  availableCash: 0,
  closure: { id: closureId, status: "Completed", completedAt: "2026-12-01T01:00:00Z", payoutAmount: 0, withdrawalId: null },
});
const accounts = [custodial, external, closed];

const holding = (accountId: string) => ({
  id: `${accountId.slice(0, 8)}-0000-4000-8000-0000000000aa`,
  accountId,
  instrumentId: acmeId,
  symbol: "ACME.SIM",
  name: "Acme Simulated",
  quantity: 100,
  cost: 9500,
  costCurrency: "USD",
  reservedQuantity: 0,
  availableQuantity: 100,
  unsettledQuantity: 0,
  transferableQuantity: 100,
});

const leg = (accountId: string, amount: number, extra: Record<string, unknown> = {}) => ({
  accountId,
  accountName: accounts.find((item) => item.id === accountId)?.name,
  customerId,
  customerName: customer.name,
  amount,
  currency: "USD",
  ...extra,
});

/** A Buy entered by hand: Reverse for a TenantAdmin (adviser-portal-dashboard D27). */
export const buy = {
  id: buyId,
  tenantId: tenant.id,
  type: "Buy",
  source: { kind: "Manual", id: null },
  cash: [leg(externalId, -1250)],
  security: [],
  bookedAt: "2026-11-11T10:00:00+13:00",
  memo: "Parcel",
  reference: null,
  originalTransactionId: null,
  reversedByTransactionId: null,
  rowVersion: "AAAA",
};

/** An order fill with its trade documents, its order and a fee of a schedule. */
export const fill = {
  ...buy,
  id: fillId,
  source: { kind: "OrderFill", id: orderId },
  cash: [
    leg(custodialId, -1000, { role: "Principal" }),
    leg(custodialId, -10, { role: "Fee", fee: { kind: "Brokerage", amount: 10, currency: "USD", basisAmount: 1000, scheduleId } }),
  ],
  execution: {
    orderId,
    price: 10,
    tradeDate: "2026-11-11",
    settlementDate: "2026-11-13",
    settledAt: "2026-11-13T02:00:00Z",
    brokerReference: "CN-1",
    brokenAt: null,
    documents: { confirmation: { executionId: "9a9a9a9a-0000-4000-8000-000000000001", status: "Succeeded" }, cancellation: null },
  },
  corporateAction: null,
};

/** A split of a corporate action: its link goes to the corporate action, which the role cannot open. */
export const split = {
  ...buy,
  id: splitId,
  type: "Split",
  source: { kind: "CorporateAction", id: corporateActionId },
  cash: [],
  corporateAction: {
    id: corporateActionId,
    kind: "Split",
    ratioNew: 2,
    ratioHeld: 1,
    exDate: "2026-11-02",
    recordDate: null,
    paymentDate: null,
    quantityBefore: 100,
    quantityAfter: 200,
  },
};

/** An advisory fee collection: its link goes to the charge under the tab Advisory fee, which the role cannot open. */
export const feeCollection = {
  ...buy,
  id: feeCollectionId,
  type: "Fee",
  source: { kind: "AdvisoryFeeRun", id: "6f6f6f6f-0000-4000-8000-000000000002" },
  cash: [leg(custodialId, -25, { role: "Fee" })],
  advisoryFee: { chargeId, periodFrom: "2026-10-01", periodTo: "2026-10-31", days: 31, chargeAmount: 25 },
};

export const withdrawal = {
  id: withdrawalId,
  accountId: custodialId,
  customerId,
  nominatedBankAccount: { id: bankAccountId, bankName: "ANZ", accountName: "J Lee", accountNumber: "****8900" },
  amount: 100,
  currency: "USD",
  reference: "K7M3Q9PXB",
  memo: "By phone",
  status: "Requested",
  requestedBy: ann,
  requestedAt: "2026-11-20T04:00:00Z",
  decision: null,
  payment: null,
  payoutTransactionId: null,
  returnTransactionId: null,
  failureReason: null,
  returnReason: null,
  accountClosureId: null,
  rowVersion: "AAAA",
};

export const transfer = {
  id: transferId,
  accountId: custodialId,
  customerId,
  direction: "In",
  instrument: { id: acmeId, symbol: "ACME.SIM", name: "Acme Simulated" },
  quantity: 100,
  currency: "USD",
  cost: 9500,
  acquiredOn: "2024-03-18",
  changesBeneficialOwner: true,
  counterparty: { name: "Harbour Brokers", account: "HB-0044172", holderName: "J Lee" },
  memo: "Moving the Harbour holding across",
  status: "Requested",
  requestedBy: ann,
  requestedAt: "2026-11-24T01:00:00Z",
  decision: null,
  send: null,
  failureReason: null,
  setAside: null,
  transactionId: null,
  completedAt: null,
  rowVersion: "AAAA",
};

export const bankAccount = {
  id: bankAccountId,
  customerId,
  currency: "USD",
  bankName: "ANZ",
  accountName: "J Lee",
  accountNumber: "06-0123-0456789-00",
  status: "Verified",
  added: { by: ann, at: "2026-11-20T03:00:00Z" },
  review: null,
  removal: null,
  rowVersion: "AAAA",
};

const order = {
  id: orderId,
  accountId: custodialId,
  customerId,
  instrument: { id: acmeId, symbol: "ACME.SIM", name: "Acme Simulated" },
  side: "Buy",
  type: "Market",
  timeInForce: "Day",
  quantity: 10,
  filledQuantity: 0,
  openQuantity: 10,
  currency: "USD",
  referencePrice: 100,
  referencePriceDate: "2026-11-23",
  priceLimit: null,
  reservedCash: 1000,
  reservedQuantity: 0,
  averagePrice: null,
  status: "Working",
  memo: null,
  placedBy: ann,
  placedAt: "2026-11-23T02:10:00Z",
  send: null,
  rejectReason: null,
  cancelRequest: null,
  rowVersion: "AAAA",
};

const portfolio = {
  id: portfolioId,
  tenantId: tenant.id,
  name: "Growth",
  baseCurrency: "USD",
  isActive: true,
  driftAbsolute: 5,
  driftRelative: 20,
  minimumTrade: 0,
  cashResidualPercent: 0,
  rowVersion: "AAAA",
  lines: [{ instrumentId: acmeId, symbol: "ACME.SIM", name: "Acme Simulated", targetWeight: 100 }],
};

/** advice-assignments R19: the history of the Custodial account, with the Active assignment first. */
export const assignments = [
  {
    id: "6d6d6d6d-0000-4000-8000-0000000000a1",
    portfolio: { id: portfolioId, name: "Growth" },
    status: "Active",
    assignedAt: "2026-12-29T22:14:00Z",
    assignedBy: ann,
    removed: null,
    advice: {
      status: "Follows",
      recommendation: { id: "b7e1c9a4-3d52-4f06-9a8b-1c2d3e4f5a60", action: "Assign", portfolio: { id: portfolioId, name: "Growth" } },
      adviceRecord: { id: givenId, title: "Investing your savings", givenOn: "2026-12-29", status: "Given", replaced: false, decision: "Accepted" },
      note: null,
      linkedBy: ann,
      linkedAt: "2026-12-29T22:14:00Z",
    },
  },
  {
    id: "6d6d6d6d-0000-4000-8000-0000000000a2",
    portfolio: { id: "6d6d6d6d-0000-4000-8000-000000000002", name: "Balanced" },
    status: "Removed",
    assignedAt: "2026-11-02T03:00:00Z",
    assignedBy: ann,
    removed: null,
    advice: { status: "NoAdvice", recommendation: null, adviceRecord: null, note: "The customer asked for it.", linkedBy: ann, linkedAt: "2026-11-02T03:00:00Z" },
  },
];

function page(items: unknown[]) {
  return json({ items, page: 1, pageSize: 20, totalCount: items.length });
}

/**
 * The reads of one Customer with a Custodial, an External and a closed account, and what moved on them. It answers
 * the reads a ComplianceOfficer holds and those a TenantAdmin holds besides, so that a test can tell the two apart.
 */
export const accountWorld: Handler = (request) => {
  if (request.method !== "GET") {
    return undefined;
  }
  const url = new URL(request.url);
  const path = url.pathname.replace(/^\/api/, "");
  const accountId = url.searchParams.get("accountId");
  const ofAccount = (path.match(/^\/accounts\/([^/]+)/) ?? [])[1];
  const theAccount = accounts.find((item) => item.id === ofAccount);

  if (path === "/users/me") {
    return undefined;
  }
  if (path.startsWith("/tenants/by-code/")) {
    return json(tenant);
  }
  if (path === "/users/customers") {
    return page([customer]);
  }
  if (path === `/users/customers/${customerId}`) {
    return json(customer);
  }
  if (path === "/accounts") {
    return page(accounts);
  }
  if (theAccount && path === `/accounts/${theAccount.id}`) {
    return json(theAccount);
  }
  if (theAccount && path.endsWith("/holdings")) {
    return json({ items: [holding(theAccount.id)] });
  }
  if (theAccount && path.endsWith("/performance")) {
    return json({ ...exampleAccountPerformance(), accountId: theAccount.id });
  }
  if (theAccount && path.endsWith("/valuation")) {
    return json({ status: 404 }, 404);
  }
  if (theAccount && path.includes("/valuations")) {
    return path.endsWith("/valuations") ? page([]) : json({ status: 404 }, 404);
  }
  if (theAccount && path.endsWith("/interest-accruals")) {
    return page([]);
  }
  if (theAccount && path.endsWith("/portfolio/assignments")) {
    return json(theAccount.id === custodialId ? assignments : []);
  }
  // Reads a ComplianceOfficer does not hold.
  if (theAccount && path.endsWith("/portfolio")) {
    return theAccount.id === custodialId
      ? json({ accountId: custodialId, portfolioId, status: "Active", rebalance: null })
      : json({ status: 404 }, 404);
  }
  if (path === `/portfolios/${portfolioId}`) {
    return json(portfolio);
  }
  if (path === `/accounts/${closedId}/closures/${closureId}`) {
    return json({ id: closureId, status: "Completed", advisoryFeeCollected: 0, advisoryFeeWaived: 0 });
  }
  if (theAccount && path.endsWith("/deposit-instructions")) {
    return json({ status: 404 }, 404);
  }
  if (path === "/orders") {
    return page(accountId === custodialId ? [order] : []);
  }
  if (path === "/adjustment-requests") {
    return page([]);
  }
  // The five reads of the role.
  if (path === "/transactions") {
    return page(accountId === externalId ? [buy] : accountId === custodialId ? [fill] : []);
  }
  if (path === `/transactions/${buyId}`) {
    return json(buy);
  }
  if (path === `/transactions/${fillId}`) {
    return json(fill);
  }
  if (path === `/transactions/${splitId}`) {
    return json(split);
  }
  if (path === `/transactions/${feeCollectionId}`) {
    return json(feeCollection);
  }
  if (path === "/withdrawals") {
    return page(accountId === custodialId ? [withdrawal] : []);
  }
  if (path === `/withdrawals/${withdrawalId}`) {
    return json(withdrawal);
  }
  if (path === "/in-kind-transfers") {
    return page(accountId === custodialId ? [transfer] : []);
  }
  if (path === "/dealing-instructions") {
    return page([]);
  }
  if (path === `/in-kind-transfers/${transferId}`) {
    return json(transfer);
  }
  if (path === "/nominated-bank-accounts") {
    return page(url.searchParams.get("customerId") === customerId ? [bankAccount] : []);
  }
  if (path === `/users/customers/${customerId}/advice-review`) {
    return json(nothingToReview);
  }
  // The counts of the shell of the role (adviser-portal-nav-groups NG7).
  if (["/screening-hits", "/review-reasons", "/monitoring-alerts", "/advice-review-reasons"].includes(path)) {
    return page([]);
  }
  return undefined;
};

/** The current user, then the world: what `renderPortal` needs to sign `me` in. */
export function signedIn(me: ReturnType<typeof officer>): Handler {
  return (request) => {
    if (request.method === "GET" && new URL(request.url).pathname === "/api/users/me") {
      return json(me);
    }
    return accountWorld(request);
  };
}
