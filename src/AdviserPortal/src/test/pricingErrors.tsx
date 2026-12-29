import { F, fund, unit } from "@/test/managedFunds";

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
