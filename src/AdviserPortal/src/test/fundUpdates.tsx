import { vi } from "vitest";
import { fundUpdatesRoute } from "@/features/fundUpdates/fundUpdateRoutes";
import { managedFundRoutes } from "@/features/managedFunds/managedFundRoutes";
import type { CurrentUser } from "@/features/session/sessionSlice";
import { feeUser, renderFees, stubBrowser } from "@/test/fees";
import { F, forbidden, fund, fundId, fundReads, unit } from "@/test/managedFunds";

// adviser-portal-fund-update "Tests": the reads of the fund updates of a fund, on the worked example of fund-update §1.1.

/** A fund that is dealt and attributed through the quarter end of the worked example. */
export const updatedFund = (overrides: Record<string, unknown> = {}) =>
  fund({
    startDate: "2027-02-01", valuedThrough: "2028-03-31", multiRatePieFrom: "2027-12-29", incomeThrough: "2028-03-31", attributedThrough: "2028-03-31",
    unit: { ...unit, pricedThrough: "2028-03-31", dealtThrough: "2028-03-31", lastPrice: { date: "2028-03-31", price: 1.0485 } }, ...overrides,
  });

/** The base of the routes of the fund updates of the fund, which is also the base of the calls of its quarter ends. */
export const U = `${F}/fund-updates`;

/** Renders the page Fund updates and the pages of the fund updates of a fund at `path`, with the reads of the fund answered. */
export function renderUpdates(path: string, answers: Parameters<typeof fundReads>[0] = {}, me: CurrentUser = feeUser()) {
  stubBrowser(path);
  return renderFees(me, [fundUpdatesRoute, managedFundRoutes, forbidden], path, fundReads({ [F]: updatedFund(), ...answers }));
}

/** What the browser saves of a download: the names of the files, in order. */
export function savedFiles(): string[] {
  const saved: string[] = [];
  vi.stubGlobal("URL", Object.assign(URL, { createObjectURL: () => "blob:saved", revokeObjectURL: () => undefined }));
  vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(function (this: HTMLAnchorElement) {
    saved.push(this.download);
  });
  return saved;
}

export const pdf = () => new Response(new Uint8Array([37, 80, 68, 70]), { status: 200, headers: { "Content-Type": "application/pdf" } });

/** fund-update R45: a quarter end that is ready and not released, as the list has it. */
export const quarterRow = (overrides: Record<string, unknown> = {}) => ({ quarterEnd: "2028-03-31", ready: true, notReady: null, release: null, ...overrides });

/** fund-update R40: the current release of a quarter end, as the list has it. */
export const currentRelease = (overrides: Record<string, unknown> = {}) => ({
  id: "4e4e4e4e-0000-4000-8000-000000000001", executionId: "e-1", releasedBy: { id: "u-1", name: "Alex Admin" }, releasedAt: "2028-04-03T02:40:00Z", ...overrides,
});

export const returnsCall = `${F}/returns`;

/** fund-update R14: a pricing error that a return read past. */
export const errorOfReturn = (overrides: Record<string, unknown> = {}) => ({
  date: "2027-11-15", publishedPrice: 1.021, correctPrice: 1.0192, errorPercent: 0.18, status: "NotMaterial", ...overrides,
});

/** fund-update R12: the return after tax of the worked example. */
export const afterTax = (overrides: Record<string, unknown> = {}) => ({
  status: "Ok", returnPercent: 3.179, annualisedPercent: null, taxFrom: "2027-12-29", incompleteDays: 0, unitsAtEnd: 0.999586372361, accruedTax: 0.00079968068,
  ...overrides,
});

/** fund-update R12, R13: a return after tax with no figure. */
export const noTaxFigure = (status: string) =>
  afterTax({ status, returnPercent: null, taxFrom: null, unitsAtEnd: null, accruedTax: null });

/** fund-update §8.1: the return of the worked example. */
export const fundReturn = (overrides: Record<string, unknown> = {}) => ({
  managedFundId: fundId, currency: "NZD", status: "Ok", from: "2027-04-01", to: "2028-03-31", dayCount: 366, firstPriceDay: "2027-02-01", dealtThrough: "2028-03-31",
  opening: { date: "2027-03-31", price: 1.015 }, closing: { date: "2028-03-31", price: 1.0485 }, beforeTax: { returnPercent: 3.3005, annualisedPercent: null },
  afterTax: afterTax(), pricingErrors: [] as unknown[], ...overrides,
});

/** fund-update R44: a fund with no return yet. */
export const noReturn = (overrides: Record<string, unknown> = {}) =>
  fundReturn({ status: "NoPrice", from: null, to: null, dayCount: null, opening: null, closing: null, beforeTax: null, afterTax: null, ...overrides });

export const textsCall = `${F}/fund-update-settings`;

/** fund-update R6: the two people of §8.1. */
export const people = [
  {
    name: "Rua Example", position: "Chief investment officer", positionSince: "2026-10-01",
    otherPosition: { title: "Portfolio manager", organisation: "Sample Asset Management Limited", months: 52, current: false },
  },
  { name: "Kit Example", position: "Senior investment analyst", positionSince: "2027-02-01", otherPosition: null },
];

/** fund-update §8.1: the texts of the worked example, as they are read. */
export const updateTexts = (overrides: Record<string, unknown> = {}) => ({
  schemeName: "Demo Wealth Investment Funds", description: "The fund invests in a mix of shares, listed property and cash.",
  riskProfileUrl: "https://demowealth.example.test/risk-profile", offerRegisterUrl: "https://disclose-register.example.test/offers/NBF",
  currencyHedging: null as string | null, notes: null as string | null, keyPersonnel: people as unknown[], statedRiskCategory: null as unknown,
  preparedUnderActStated: false, updatedBy: { id: "u-1", name: "Alex Admin" }, updatedAt: "2028-03-02T01:15:00Z", rowVersion: "AAAX", ...overrides,
});

/** fund-update R46: a fund with no record. */
export const noTexts = () =>
  updateTexts({
    schemeName: null, description: null, riskProfileUrl: null, offerRegisterUrl: null, keyPersonnel: [], updatedBy: null, updatedAt: null, rowVersion: null,
  });

export const mixesCall = `${F}/target-investment-mixes`;

export const mixRow = (category: string, percent: number, min: number | null = null, max: number | null = null) => ({ category, percent, min, max });

/** fund-update §8.1, with the ranges of fund-limits R5: the first target mix of the fund. */
export const firstMix = (overrides: Record<string, unknown> = {}) => ({
  id: "5a5a5a5a-0000-4000-8000-000000000001", effectiveFrom: null as string | null, state: "InEffect", rowVersion: "AAAM",
  rows: [
    mixRow("CashAndCashEquivalents", 10, 0, 20), mixRow("InternationalFixedInterest", 5), mixRow("AustralasianEquities", 45, 35, 55), mixRow("InternationalEquities", 30),
    mixRow("ListedProperty", 10), mixRow("Commodities", 0, 0, 5),
  ],
  ...overrides,
});

export const laterMixId = "5a5a5a5a-0000-4000-8000-000000000002";

/** A target mix that is not in effect yet. */
export const pendingMix = (overrides: Record<string, unknown> = {}) =>
  firstMix({
    id: laterMixId, effectiveFrom: "2028-07-01", state: "Pending", rowVersion: "AAAN",
    rows: [mixRow("CashAndCashEquivalents", 20), mixRow("InternationalEquities", 80, 70, 90)], ...overrides,
  });

/** fund-update §8.2: a mix that has reached its first day. */
export const mixInEffect = "The target investment mix has reached its first day, so it cannot be changed or deleted. Add a new one from a later date instead.";
