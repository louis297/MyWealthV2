import { F, fund, fundAccountId, ofFund, unit } from "@/test/managedFunds";
import { unitIssue } from "@/test/unitDealing";

// adviser-portal-fund-pricing-errors "Tests": the reads of the price check and of the pricing errors of a fund.

export const errorId = "7c1e44b0-0000-4000-8000-000000000001";
export const checksPath = `${F}/price-checks`;
/** The calls of the price check (fund-pricing-errors R7). */
export const checksCall = `${F}/unit-price-checks`;
export const errorsPath = `${F}/pricing-errors`;
/** The route of the page of the error and its call are one path. */
export const errorPath = `${errorsPath}/${errorId}`;

/** The fund with a unit whose fields `overrides` change. */
export const fundWithUnit = (overrides: Record<string, unknown> = {}, ofFund: Record<string, unknown> = {}) =>
  fund({ unit: { ...unit, ...overrides }, ...ofFund });

/** fund-pricing-errors R7: a day whose price would differ now. */
export const check = (overrides: Record<string, unknown> = {}) => ({
  date: "2026-12-22", basis: "NetAssetValue", currency: "NZD", publishedPrice: 1.1059, pricedNetAssetValue: 1107560, checkedNetAssetValue: 1102160,
  checkedPrice: 1.1005, differencePercent: 0.49, thresholdPercent: 0.3, reachesThreshold: true, complete: true, pricingErrorId: null,
  ...overrides,
});

/** fund-pricing-errors R7: a day whose check gives the published price. */
export const sameCheck = (overrides: Record<string, unknown> = {}) =>
  check({ checkedPrice: 1.1059, checkedNetAssetValue: 1107560, differencePercent: 0, reachesThreshold: false, ...overrides });

export const checkDay = "2026-12-22";
export const dayPath = `${checksPath}/${checkDay}`;
export const dayCall = `${checksCall}/${checkDay}`;

/** fund-pricing-errors R7: a line of the day, as it was stored and as it is now. */
export const checkLine = (overrides: Record<string, unknown> = {}) => ({
  kind: "Account", side: "Asset", accountId: fundAccountId, accountName: "Example Balanced Fund NZD", currency: "NZD", storedAmount: 724310.2,
  checkedAmount: 718910.2, storedValue: 724310.2, checkedValue: 718910.2, difference: -5400, ...overrides,
});

/** fund-pricing-errors R7: the check of one day. Its price has 5 decimals, so that a page that ignores `priceDecimals` shows it. */
export const dayCheck = (overrides: Record<string, unknown> = {}) => ({
  ...check(), managedFundId: "f", unitsOnIssue: 1001508.1781, priceDecimals: 5, storedNetAssetValue: 1107561, checkedAt: "2026-12-29T09:00:31Z",
  lines: [checkLine()], ...overrides,
});

/** fund-pricing-errors R41: a pricing error as the list has it. */
export const errorSummary = (overrides: Record<string, unknown> = {}) => ({
  id: errorId, status: "Draft", settled: false, firstDay: "2026-12-21", lastDay: "2026-12-22", dayCount: 2, largestErrorPercent: 0.49,
  reachesThreshold: true, currency: "NZD", dealCount: 5, firmPaymentAmount: 239.3, foundOn: "2026-12-28", enteredAt: "2026-12-28T09:30:05Z", ...overrides,
});

/** The signed-in TenantAdmin of `feeUser`, and the second one. */
export const me = { id: "11111111-1111-1111-1111-111111111111", name: "Pat Admin" };
export const colleague = { id: "22222222-0000-4000-8000-000000000002", name: "Blair Admin" };

const errorDay = (date: string, publishedPrice: number, pricedNetAssetValue: number, unitsOnIssue: number, correctPrice: number, dealCount: number) => ({
  date, publishedPrice, basis: "NetAssetValue", pricedNetAssetValue, unitsOnIssue, priceDecimals: 5, correctNetAssetValue: pricedNetAssetValue - 5400,
  correctPrice, errorPercent: 0.49, thresholdPercent: 0.3, reachesThreshold: true, overstatement: 5400, managementFeeExcess: 0.14794521, dealCount,
});

/** fund-pricing-errors §8.1: a draft of two days, with its deals and lines worked out and nothing posted. */
export const pricingError = (overrides: Record<string, unknown> = {}) => ({
  ...errorSummary(),
  managedFundId: "f",
  cause: "A consolidation was entered three days late.",
  noticeText: "One holding of the fund was counted at too high a value.",
  days: [errorDay("2026-12-21", 1.1059, 1107560, 1001508.1781, 1.1005, 3), errorDay("2026-12-22", 1.1078, 1126950, 1017305.7184, 1.1025, 2)],
  totals: {
    disadvantagedCount: 3, advantagedCount: 2, unaffectedCount: 0, belowMinimumCount: 1, compensation: 112.31, belowMinimumAmount: 2.39,
    unitsIssued: null as number | null, amountPaid: null as number | null, amountOutsidePlatform: null as number | null, fundLoss: 239,
    managementFeeExcess: 0.29589042, minimumCompensationAmount: 5,
  },
  firmPayment: {
    amount: 239.3, reference: "PE-7C1E44B09A3F", status: "None", receivedAt: null as string | null, transactionId: null as string | null,
  },
  proposal: null as unknown,
  approvedBy: null as unknown,
  approvedAt: null as string | null,
  enteredBy: me,
  appliedDay: null as string | null,
  appliedAt: null as string | null,
  correctedOn: null as string | null,
  preventionSteps: null as string | null,
  allowed: ["Change", "Delete", "Propose"],
  rowVersion: "AAAR",
  ...overrides,
});

/** An outcome that `by` proposed. */
export const proposal = (overrides: Record<string, unknown> = {}) => ({
  outcome: "Material", reason: "Both days are above the threshold of the fund.", proposedBy: colleague, proposedAt: "2026-12-28T10:00:12Z", ...overrides,
});

export const proposedError = (overrides: Record<string, unknown> = {}) =>
  pricingError({ status: "Proposed", proposal: proposal(), allowed: ["Withdraw", "Approve"], ...overrides });

export const approvedError = (overrides: Record<string, unknown> = {}) =>
  pricingError({ status: "Approved", proposal: proposal(), approvedBy: me, approvedAt: "2026-12-28T11:00:40Z", allowed: [], ...overrides });

export const appliedError = (overrides: Record<string, unknown> = {}) =>
  approvedError({
    status: "Applied",
    appliedDay: "2026-12-26",
    appliedAt: "2026-12-28T13:00:58Z",
    totals: { ...pricingError().totals, unitsIssued: 88.7397, amountPaid: 14.65, amountOutsidePlatform: 0 },
    firmPayment: { ...pricingError().firmPayment, status: "AwaitingReceipt" },
    ...overrides,
  });

export const notMaterialError = (overrides: Record<string, unknown> = {}) =>
  approvedError({ status: "NotMaterial", settled: true, proposal: proposal({ outcome: "NotMaterial", reason: "It is a rounding." }), ...overrides });

export const linesCall = `${errorPath}/compensation-lines`;
export const dealsCall = `${errorPath}/deals`;

/** A trade document of the server: its state, and the run that made it. */
export const notice = (status: string) => ({ executionId: `x-${status}`, status });

/** fund-pricing-errors R43: a line of an account that got too little, not applied yet. */
export const compensationLine = (overrides: Record<string, unknown> = {}) => ({
  id: "l-1", accountId: "a-1", accountName: "Taylor custodial NZD", customerId: "c-1", customerName: "Taylor Reid", position: "Disadvantaged",
  loss: 14.65, units: 13.311, amount: 14.65, belowMinimum: false, remedy: null as string | null, expectedRemedy: "Payment" as string | null,
  transactionId: null as string | null, dealingSettlementId: null as string | null, settled: null as boolean | null, appliedAt: null as string | null,
  paidOutside: null as unknown, documents: { notice: null as unknown }, rowVersion: "AAAL", ...overrides,
});

/** fund-pricing-errors R43: an application that was dealt at a price of the error. */
export const deal = (overrides: Record<string, unknown> = {}) => ({
  dealingInstructionId: "i-1" as string | null, pricingDay: "2026-12-21", kind: "Application", form: null as string | null, accountId: "a-2",
  accountName: "Sam custodial NZD", customerId: "c-2", customerName: "Sam Patel", publishedPrice: 1.1059, correctPrice: 1.1005, units: 18084.8177,
  amount: 20000, correctUnits: 18173.5574, correctAmount: 20000, unitsShort: 88.7397, cashShort: 0, loss: 97.66, compensationLineId: "l-2",
  fundTaxLineId: null as string | null, ...overrides,
});

const ofCompensation = {
  source: { kind: "PricingErrorCompensation", id: "l-1" },
  pricingErrorCompensation: { ...ofFund, pricingErrorId: errorId, compensationLineId: "l-1", documents: { notice: notice("Succeeded") } },
};

/** fund-pricing-errors R44: the units that an account was short of. It has no cash leg, and its deal names no instruction. */
export const compensationIssue = (overrides: Record<string, unknown> = {}) => {
  const issue = unitIssue();
  const [{ amount: _amount, currency: _currency, fee: _fee, role: _role, ...holder }] = issue.cash;
  return {
    ...issue,
    ...ofCompensation,
    cash: [],
    security: [{ ...holder, instrumentId: "ins-1", symbol: "EXBF", instrumentName: "Example Balanced Fund", quantity: 88.7397, cost: 0, costCurrency: "NZD" }],
    unitDealing: { ...issue.unitDealing, dealingInstructionId: null, units: 88.7397, documents: { confirmation: null } },
    ...overrides,
  };
};

/** fund-pricing-errors R44: the money of an account that holds no unit any more. */
export const unitCompensation = (overrides: Record<string, unknown> = {}) => {
  const issue = unitIssue();
  return { ...issue, ...ofCompensation, type: "UnitCompensation", cash: [{ ...issue.cash[0], amount: 14.65 }], unitDealing: null, ...overrides };
};
