import type { LedgerCheck, LedgerCheckAccount, LedgerCheckHolding, LedgerReplay, LedgerReplayItem } from "@/features/ledgerCheck/ledgerApi";

/** The examples of ledger-check §1.1 and ledger-replay §1.1, as the portal tests read them (adviser-portal-ledger-check). */

export const tenantId = "22222222-2222-2222-2222-222222222222";
export const tenantPath = "/tenants/by-code/north-advisory";
export const checkPath = `/tenants/${tenantId}/ledger-check`;

export const e1 = { id: "a1111111-1111-1111-1111-111111111111", name: "E1", customerId: "c1", managedFundId: null, managedFundName: null, custodyMode: "External", currency: "USD" };
export const e2 = { id: "a2222222-2222-2222-2222-222222222222", name: "E2", customerId: "c1", managedFundId: null, managedFundName: null, custodyMode: "External", currency: "USD" };
export const e3 = { id: "a3333333-3333-3333-3333-333333333333", name: "E3", customerId: "c1", managedFundId: null, managedFundName: null, custodyMode: "External", currency: "USD" };
export const m1 = { id: "a5555555-5555-5555-5555-555555555555", name: "M1", customerId: "c2", managedFundId: null, managedFundName: null, custodyMode: "Custodial", currency: "USD" };

export const aaa = { id: "d1111111-1111-1111-1111-111111111111", symbol: "AAA", name: "Alpha Corp", quoteCurrency: "USD" };
export const bbb = { id: "d2222222-2222-2222-2222-222222222222", symbol: "BBB", name: "Bravo Corp", quoteCurrency: "USD" };
export const ccc = { id: "d3333333-3333-3333-3333-333333333333", symbol: "CCC", name: "Charlie Corp", quoteCurrency: "USD" };
export const ddd = { id: "d4444444-4444-4444-4444-444444444444", symbol: "DDD", name: "Delta Corp", quoteCurrency: "USD" };

export function tenant(closedThrough: string | null = null) {
  return {
    id: tenantId,
    name: "North Advisory",
    code: "north-advisory",
    reportingCurrency: "NZD",
    allowedCustodyModes: ["External", "Custodial"],
    clientMoneyCurrencies: [],
    isActive: true,
    rowVersion: "AAAA",
    created: "2026-09-14T00:00:00+00:00",
    closedThrough,
  };
}

/** E2 / BBB: a cost that differs by 86.25 (example 2). */
export function costDiffers(overrides: Partial<LedgerCheckHolding> = {}): LedgerCheckHolding {
  return {
    account: e2,
    instrument: bbb,
    status: "CostDiffers",
    legs: { quantity: 230, cost: 1581.25 },
    projection: { quantity: 230, cost: 1581.25 },
    projectionAgrees: true,
    walk: { quantity: 230, cost: 1495 },
    costDifference: 86.25,
    differingLegs: 2,
    leftOutLegs: 2,
    fault: null,
    steps: [
      {
        sequence: 1,
        transactionId: "t2000001-0000-0000-0000-000000000001",
        bookedAt: "2026-03-02T01:00:00Z",
        type: "Buy",
        releases: false,
        quantity: 100,
        cost: 1000,
        expectedCost: null,
        differs: false,
        quantityAfter: 100,
        costAfter: 1000,
      },
      {
        sequence: 2,
        transactionId: "t2000002-0000-0000-0000-000000000002",
        bookedAt: "2026-03-10T01:00:00Z",
        type: "Sell",
        releases: true,
        quantity: -40,
        cost: -400,
        expectedCost: -520,
        differs: true,
        quantityAfter: 160,
        costAfter: 2077.1429,
      },
    ],
    ...overrides,
  };
}

/** E3 / CCC: a fault at step 1 (example 3). */
export function fault(overrides: Partial<LedgerCheckHolding> = {}): LedgerCheckHolding {
  return {
    account: e3,
    instrument: ccc,
    status: "Fault",
    legs: { quantity: 30, cost: 300 },
    projection: { quantity: 30, cost: 300 },
    projectionAgrees: true,
    walk: { quantity: 30, cost: null },
    costDifference: null,
    differingLegs: 0,
    leftOutLegs: 0,
    fault: {
      kind: "ReleaseFromNothing",
      sequence: 1,
      transactionId: "t3000002-0000-0000-0000-000000000002",
      bookedAt: "2026-06-01T01:00:00Z",
    },
    steps: [
      {
        sequence: 1,
        transactionId: "t3000002-0000-0000-0000-000000000002",
        bookedAt: "2026-06-01T01:00:00Z",
        type: "StockOut",
        releases: true,
        quantity: -20,
        cost: 0,
        expectedCost: null,
        differs: false,
        quantityAfter: -20,
        costAfter: null,
      },
      {
        sequence: 2,
        transactionId: "t3000001-0000-0000-0000-000000000001",
        bookedAt: "2026-06-10T01:00:00Z",
        type: "StockIn",
        releases: false,
        quantity: 50,
        cost: 500,
        expectedCost: null,
        differs: false,
        quantityAfter: 30,
        costAfter: null,
      },
    ],
    ...overrides,
  };
}

/** E4 / DDD: no Holdings row, the cost 450.00 too low. */
export function noRow(overrides: Partial<LedgerCheckHolding> = {}): LedgerCheckHolding {
  return costDiffers({
    account: { ...e1, id: "a4444444-4444-4444-4444-444444444444", name: "E4" },
    instrument: ddd,
    projection: null,
    projectionAgrees: true,
    legs: { quantity: 0, cost: -450 },
    walk: { quantity: 0, cost: 0 },
    costDifference: -450,
    differingLegs: 1,
    leftOutLegs: 0,
    ...overrides,
  });
}

/** E3: cash below 0 at the TransferOut K2 (example 3). */
export function cashBelowZero(overrides: Partial<LedgerCheckAccount> = {}): LedgerCheckAccount {
  return {
    account: e3,
    balance: 600,
    firstBelowZero: {
      transactionId: "t3000004-0000-0000-0000-000000000004",
      bookedAt: "2026-06-01T02:00:00Z",
      type: "TransferOut",
      amount: -400,
      balanceAfter: -400,
    },
    ...overrides,
  };
}

export function check(overrides: Partial<LedgerCheck> = {}): LedgerCheck {
  return {
    tenantId,
    accountId: null,
    ledgerReadAt: "2026-11-29T02:10:00Z",
    checked: { holdings: 4, accounts: 4, unitRegisters: 0 },
    agrees: false,
    holdings: [costDiffers(), fault()],
    accounts: [cashBelowZero()],
    unitRegisters: [],
    ...overrides,
  };
}

export function replay(overrides: Partial<LedgerReplay> = {}): LedgerReplay {
  return {
    id: "r1111111-1111-1111-1111-111111111111",
    tenantId,
    account: e2,
    instrument: bbb,
    cause: "Repair",
    causeTransactionId: null,
    replayedAt: "2026-11-29T02:15:00Z",
    ranBy: { id: "s1", name: "Sam System" },
    quantity: 230,
    costCurrency: "USD",
    costBefore: 1581.25,
    costAfter: 1495,
    projectionBefore: { quantity: 230, cost: 1581.25 },
    restatedLegs: 2,
    ...overrides,
  };
}

export function replayItem(overrides: Partial<LedgerReplayItem> = {}): LedgerReplayItem {
  return {
    ...replay(),
    legs: [
      {
        transactionId: "t2000002-0000-0000-0000-000000000002",
        bookedAt: "2026-03-10T01:00:00Z",
        type: "Sell",
        quantity: -40,
        costBefore: -400,
        costAfter: -520,
      },
      {
        transactionId: "t2000007-0000-0000-0000-000000000007",
        bookedAt: "2026-03-27T01:00:00Z",
        type: "Sell",
        quantity: -90,
        costBefore: -618.75,
        costAfter: -585,
      },
    ],
    ...overrides,
  };
}
