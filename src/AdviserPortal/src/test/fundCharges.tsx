import { json } from "@/test/fees";
import { F, page } from "@/test/managedFunds";

// adviser-portal-fund-charges: the reads of the charges of the fund of test/managedFunds.tsx.

export const charges = `${F}/charges`;
export const rates = `${F}/management-fee-rates`;
export const expenses = `${F}/expenses`;
export const payments = `${F}/fund-charge-payments`;
export const accruals = `${F}/fund-charge-accruals`;

export const ann = { id: "a0a0a0a0-0000-0000-0000-000000000001", name: "Ann Other" };
export const bo = { id: "b0b0b0b0-0000-0000-0000-0000000000b0", name: "Bo Second" };

/** fund-charges R36. */
export const rate = (overrides: Record<string, unknown> = {}) => ({
  id: "r-1", effectiveFrom: "2026-09-01", ratePercent: 1, state: "InEffect", rowVersion: "AAAR", ...overrides,
});

export const pendingRate = (overrides: Record<string, unknown> = {}) =>
  rate({ id: "r-2", effectiveFrom: "2027-02-01", ratePercent: 0.95, state: "Pending", rowVersion: "AAR2", ...overrides });

/** fund-charges R38: the accrual of the management fee for a day. Its amount has the 8 decimals the server keeps. */
export const accrual = (overrides: Record<string, unknown> = {}) => ({
  date: "2026-12-24", kind: "ManagementFee", fundExpenseId: null, fundExpenseName: null, base: 1310250.52, ratePercent: 1, managementFeeRateId: "r-1",
  amount: 35.89727452, complete: true, ...overrides,
});

/** The reads of the tab Charges of a fund that has none, over which a test puts its own. */
export const noCharges = {
  [rates]: page([]),
  [expenses]: page([]),
  [payments]: page([]),
  [accruals]: page([]),
};

/** A list that is read again: `lists` in turn, the last one for every later read. */
export const inTurn = (...lists: unknown[][]) => {
  let reads = 0;
  return () => {
    const items = lists[Math.min(reads, lists.length - 1)];
    reads += 1;
    return json({ items, page: 1, pageSize: 100, totalCount: items.length });
  };
};
