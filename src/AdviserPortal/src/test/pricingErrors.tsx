import { F, fund, fundAccountId, unit } from "@/test/managedFunds";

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
  fund({ unit: { ...unit, openPricingErrors: 0, ...overrides }, ...ofFund });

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
