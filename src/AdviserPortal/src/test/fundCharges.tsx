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

/** fund-charges R39: the payment of the management fee of a month, as the list has it. */
export const payment = (overrides: Record<string, unknown> = {}) => ({
  id: "p-1", kind: "ManagementFee", fundExpenseId: null, fundExpenseName: null, periodFrom: "2026-11-01", periodTo: "2026-11-30", days: 30,
  accruedAmount: 1068.49315068, averageBase: 1300000.25, currency: "NZD", amount: 1068.49, reference: "FC-000001", status: "AwaitingCash",
  failure: null, paidAt: null, createdAt: "2026-12-03T13:05:00Z", ...overrides,
});

/** The payment of what an expense has accrued. */
export const expensePayment = (overrides: Record<string, unknown> = {}) =>
  payment({
    id: "p-2", kind: "Expense", fundExpenseId: "e-1", fundExpenseName: "Example audit fee", periodFrom: "2026-10-01", periodTo: "2026-12-24", days: 85,
    accruedAmount: 4657.53424655, averageBase: null, amount: 4657.53, reference: "FC-000002", ...overrides,
  });

/** What the item of a payment has beside the fields of the list. */
export const paymentRecord = (item: Record<string, unknown>, overrides: Record<string, unknown> = {}) => ({
  ...item,
  payingAccount: { id: "ba-1", accountName: "Example Balanced Fund", accountNumber: "****1234" },
  payee: { id: "ba-2", accountName: "Example Firm Limited", accountNumber: "****9876" },
  requestedBy: null, transactionId: null, payments: [] as unknown[], rowVersion: "AAAP", ...overrides,
});

/** fund-charges R37: an approved expense with a part of it accrued and a part of that paid. */
export const expense = (overrides: Record<string, unknown> = {}) => ({
  id: "e-1", name: "Example audit fee", currency: "NZD", amount: 5000, from: "2026-10-01", to: "2099-12-31", lastDay: "2099-12-31", days: 92,
  dailyAmount: 54.34782609, status: "Approved", accruedAmount: 4619.56521765, paidAmount: 1000, payableAmount: 3619.56,
  enteredBy: ann, enteredAt: "2026-09-20T01:00:00Z", approvedBy: bo, approvedAt: "2026-09-21T02:00:00Z", stopped: null, memo: null, rowVersion: "AAAE",
  ...overrides,
});

export const proposed = (overrides: Record<string, unknown> = {}) =>
  expense({
    status: "Proposed", from: "2099-10-01", accruedAmount: 0, paidAmount: 0, payableAmount: 0, approvedBy: null, approvedAt: null, ...overrides,
  });
