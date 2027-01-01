import type { RouteObject } from "react-router";
import { accountDealingRoutes, dealingInstructionRoutes } from "@/features/unitDealing/unitDealingRoutes";
import type { CurrentUser } from "@/features/session/sessionSlice";
import { accountPageRoute } from "@/test/accountPage";
import { feeUser, type Handler, json, renderFees, stubBrowser } from "@/test/fees";
import { forbidden, fundId, fundName, page, pathOf, unit } from "@/test/managedFunds";

export const accountId = "acacacac-0000-0000-0000-000000000001";
export const customerId = "cccccccc-0000-0000-0000-000000000001";
export const instructionId = "d1d1d1d1-0000-0000-0000-000000000001";
/** The base of the routes and of the calls of the account. */
export const A = `/accounts/${accountId}`;

/** An Open Custodial account of a Customer, in the base currency of the fund. */
export const dealingAccount = (overrides: Record<string, unknown> = {}) => ({
  id: accountId, tenantId: "22222222-2222-2222-2222-222222222222", customerId, customerName: "Mia Robinson", managedFundId: null, managedFundName: null,
  name: "Mia units", type: "Brokerage", custodyMode: "Custodial", currency: "NZD", depositReference: "K7M3Q9PXB", cashBalance: 2500, reservedCash: 0,
  availableCash: 2500, unsettledCash: 0, withdrawableCash: 2500, reservedUnits: [] as unknown[], status: "Open", isActive: true, closure: null,
  valuedThrough: null, rowVersion: "AAAA", ...overrides,
});

export const unitHolding = (overrides: Record<string, unknown> = {}) => ({
  id: "h-1", accountId, instrumentId: unit.instrumentId, symbol: "EXBF", name: fundName, quantity: 1250.5, cost: 1300, costCurrency: "NZD",
  reservedQuantity: 0, unsettledQuantity: 0, ...overrides,
});

/** fund-dealing R43. */
export const dealingFund = (overrides: Record<string, unknown> = {}) => ({
  managedFundId: fundId, name: fundName, baseCurrency: "NZD", instrumentId: unit.instrumentId, symbol: "EXBF",
  lastPrice: { date: "2026-12-24", price: 1.0432 }, heldDate: null, nextPricingDay: "2026-12-29", nextCutOffAt: "2026-12-29T02:00:00Z", cutOffTime: "02:00",
  minimumApplicationAmount: 0, minimumHoldingUnits: 0, priceDecimals: 4, unitDecimals: 4,
  latestFundUpdate: null as string | null, ...overrides,
});

export const otherFund = (overrides: Record<string, unknown> = {}) =>
  dealingFund({ managedFundId: "f0f0f0f0-0000-0000-0000-000000000002", name: "Example Growth Fund", symbol: "EXGF", instrumentId: "i-2", ...overrides });

type Answers = Record<string, unknown | ((request: Request) => Response | Promise<Response>)>;

/** The reads of an account that deals in units; `answers` adds to them or replaces them, by "METHOD /path" or "/path" for a GET. */
export function dealingReads(answers: Answers = {}): Handler {
  const world: Answers = {
    [A]: dealingAccount(),
    [`${A}/holdings`]: { items: [unitHolding()] },
    [`${A}/portfolio`]: () => json({ status: 404 }, 404),
    "/dealing-funds": page([dealingFund()]),
    "/dealing-instructions": page([]),
    "/currencies": [{ code: "NZD", name: "New Zealand dollar", decimalPlaces: 2 }, { code: "USD", name: "US dollar", decimalPlaces: 2 }],
    ...answers,
  };
  return (request) => {
    const answer = world[`${request.method} ${pathOf(request)}`] ?? (request.method === "GET" ? world[pathOf(request)] : undefined);
    if (typeof answer === "function") {
      return (answer as (request: Request) => Response | Promise<Response>)(request);
    }
    return answer instanceof Response ? answer.clone() : answer === undefined ? undefined : json(answer);
  };
}

const accountRoute: RouteObject = { ...accountPageRoute, children: [...(accountPageRoute.children ?? []), ...accountDealingRoutes] } as RouteObject;

/** Renders the account page with its two forms and the pages of the instructions at `path`. */
export function renderDealing(path: string, answers: Answers = {}, me: CurrentUser = feeUser()) {
  stubBrowser(path);
  return renderFees(me, [accountRoute, dealingInstructionRoutes, forbidden], path, dealingReads(answers));
}

/** fund-dealing R41: an application that waits, as the list has it. */
export const instruction = (overrides: Record<string, unknown> = {}) => ({
  id: instructionId, kind: "Application", status: "Waiting", managedFundId: fundId, managedFundName: fundName, symbol: "EXBF", accountId, accountName: "Mia units",
  customerId, customerName: "Mia Robinson", currency: "NZD", form: null as string | null, requestedAmount: 1000 as number | null, requestedUnits: null as number | null,
  pricingDay: "2026-12-24", cutOffAt: "2026-12-24T02:00:00Z", units: null, price: null, amount: null, enteredAt: "2026-12-23T20:15:00Z", settled: false,
  rejectedReason: null, documents: { confirmation: null }, ...overrides,
});

export const redemption = (overrides: Record<string, unknown> = {}) => instruction({ kind: "Redemption", requestedAmount: null, ...overrides });

/** fund-dealing R42: the same, read by itself. */
export const instructionDetail = (overrides: Record<string, unknown> = {}) => ({
  ...instruction(), firstPricingDay: "2026-12-24", canCancel: true, enteredBy: { id: "ann", name: "Ann Adviser" }, memo: null, allUnits: false, dealtAt: null,
  transactionId: null, dealingSettlementId: null, cancelledBy: null, cancelledAt: null, rowVersion: "AAAI", ...overrides,
});

export const settlementId = "5e5e5e5e-0000-0000-0000-000000000001";

/** fund-dealing R44: the payment of the applications of a pricing day, sent and not received yet. */
export const dealingSettlement = (overrides: Record<string, unknown> = {}) => ({
  id: settlementId, pricingDay: "2026-12-22", direction: "Applications", currency: "NZD", amount: 1500, instructionCount: 2, reference: "DS-0A1B2C3D4E5F",
  status: "AwaitingReceipt", failure: null as string | null, paidAt: "2026-12-24T01:10:00Z" as string | null, receivedAt: null as string | null, ...overrides,
});

export const settlementDetail = (overrides: Record<string, unknown> = {}) => ({
  compensationLines: [],
  ...dealingSettlement(),
  payingAccount: { kind: "ClientMoneyAccount", id: "cma-1", accountName: "Example Trust Account", accountNumber: "••••1234" },
  receivingAccount: { kind: "FundBankAccount", id: "fba-1", accountName: "Example Balanced Fund NZD", accountNumber: "••••9876" },
  instructions: [
    { id: instructionId, accountName: "Mia units", customerName: "Mia Robinson", amount: 1000 },
    { id: "d-2", accountName: "Noa units", customerName: "Noa Clark", amount: 500 },
  ],
  payments: [{ status: "Paid", attempts: 1, lastFailure: null, createdAt: "2026-12-24T01:00:00Z" }],
  rowVersion: "AAAS", ...overrides,
});

/** fund-dealing R45: the Transaction of a dealt application. */
export const unitIssue = (overrides: Record<string, unknown> = {}) => ({
  id: "7e7e7e7e-0000-0000-0000-000000000001", tenantId: "22222222-2222-2222-2222-222222222222", type: "UnitIssue",
  source: { kind: "DealingInstruction", id: instructionId },
  cash: [{
    accountId, accountName: "Mia units", customerId, customerName: "Mia Robinson", managedFundId: null, managedFundName: null, role: "Principal", amount: -1000,
    currency: "NZD", fee: null,
  }],
  security: [], bookedAt: "2026-12-26T13:04:00Z", memo: null, reference: null, originalTransactionId: null, reversedByTransactionId: null, rowVersion: "AAAA",
  unitDealing: {
    managedFundId: fundId, managedFundName: fundName, dealingInstructionId: instructionId, pricingDay: "2026-12-24", unitPrice: 1.0432, units: 958.5889,
    documents: { confirmation: { executionId: "e-1", status: "Succeeded" } },
  },
  ...overrides,
});
