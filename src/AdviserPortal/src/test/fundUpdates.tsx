import { screen, within } from "@testing-library/react";
import { vi } from "vitest";
import { fundUpdatesRoute } from "@/features/fundUpdates/fundUpdateRoutes";
import { managedFundRoutes } from "@/features/managedFunds/managedFundRoutes";
import type { CurrentUser } from "@/features/session/sessionSlice";
import { feeUser, renderFees, stubBrowser } from "@/test/fees";
import { F, forbidden, fund, fundId, fundReads, page, tableRows, unit } from "@/test/managedFunds";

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

export const quarterEnd = "2028-03-31";

/** The page of the quarter end of the worked example, which is also its call. */
export const Q = `${U}/${quarterEnd}`;

/** fund-update R45: a release as the page of a quarter end has it. */
export const releaseOf = (overrides: Record<string, unknown> = {}) => ({ ...currentRelease(), current: true, replacedAt: null as string | null, withdrawn: null as unknown, ...overrides });

/** fund-update §8.1: the figures of the worked example. */
export const quarterFigures = (overrides: Record<string, unknown> = {}) => ({
  managedFundId: fundId, name: "North Balanced Fund", symbol: "EXBF", currency: "NZD", quarterEnd, ready: true, notReady: null as string | null,
  fund: { netAssetValue: 838687.04, totalValue: 838687, valuationComplete: true, startDate: "2027-02-01", firstPriceDay: "2027-02-03" },
  returns: {
    afterTaxStatus: "Ok", taxFrom: "2027-12-29" as string | null,
    pastYear: { from: "2027-04-01", to: "2028-03-31", afterTaxPercent: 3.18, beforeTaxPercent: 3.3 } as unknown, fiveYears: null as unknown,
  },
  yearlyReturns: [{ yearEnd: "2028-03-31", afterTaxPercent: 3.18, beforeTaxPercent: 3.3 }] as unknown[],
  sinceStart: { firstPriceDay: "2027-02-03", dayCount: 424, annualised: true, afterTaxPercent: 4.06, beforeTaxPercent: 4.16 } as unknown, lastTenYears: null as unknown,
  fundCharges: {
    from: "2027-04-01", to: "2028-03-31", days: 366, estimate: false, complete: true, averageNetAssetValue: 980000, managementFee: 9842.17260274, expenses: 7351,
    totalPercent: 1.76, managementAndAdministrationPercent: 1.75, managersBasicFeePercent: 1, otherManagementAndAdministrationPercent: 0.74, performanceBasedFeesPercent: 0,
  } as Record<string, unknown>,
  example: {
    amount: 10000, from: "2027-04-01", to: "2028-03-31", returnAfterCharges: 330.05, returnPercent: 3.3, otherCharges: 0, returnAfterTax: 317.9,
  } as Record<string, unknown>,
  actualMix: {
    total: 840102.36, complete: true,
    categories: [
      { category: "CashAndCashEquivalents", value: 116440, percent: 13.86 }, { category: "AustralasianEquities", value: 396000, percent: 47.14 },
      { category: "Other", value: 1302.36, percent: 0.16 }, { category: "Unknown", value: 16600, percent: 1.98 },
    ],
  } as Record<string, unknown>,
  targetMix: { id: firstMix().id, effectiveFrom: null, rows: firstMix().rows } as unknown,
  topAssets: {
    totalPercent: 100.01,
    items: [
      { name: "Koru Holdings", symbol: "KORU", instrumentId: "i-1", country: "NZ", type: "AustralasianEquities", value: 396000, percentOfNetAssetValue: 47.22 },
      { name: "Harbour Growth Fund", symbol: "HGF", instrumentId: "i-2", country: null, type: "DiversifiedFund", value: 159360, percentOfNetAssetValue: 19 },
      { name: "Cash (NZD)", symbol: null, instrumentId: null, country: null, type: "CashAndCashEquivalents", value: 109800, percentOfNetAssetValue: 13.09 },
      { name: "Acme Corporation", symbol: "ACME.SIM", instrumentId: "i-3", country: "US", type: "Unknown", value: 16600, percentOfNetAssetValue: 1.98 },
    ],
  } as Record<string, unknown>,
  riskIndicator: {
    category: 4, annualisedStandardDeviationPercent: 6.84, weeks: 60, from: "2027-02-05", to: "2028-03-31", basis: "FundReturnsShort", stated: null,
  } as Record<string, unknown>,
  marketIndex: null, pricingErrors: [] as unknown[], notes: ["ReturnsFromUnitPrices", "NoMarketIndex"], missing: [] as string[], settings: updateTexts(),
  releases: [] as unknown[], ...overrides,
});

/** fund-update R45: a quarter end that is not ready. Every part from `fund` to `missing` is null. */
export const quarterNotReady = (notReady: string, overrides: Record<string, unknown> = {}) =>
  quarterFigures({
    ready: false, notReady, fund: null, returns: null, yearlyReturns: null, sinceStart: null, lastTenYears: null, fundCharges: null, example: null, actualMix: null,
    targetMix: null, topAssets: null, riskIndicator: null, pricingErrors: null, notes: null, missing: null, ...overrides,
  });

/** Renders the page of the quarter end, for a firm that has no report but what `answers` give. */
export const renderQuarter = (figures: unknown = quarterFigures(), answers: Parameters<typeof fundReads>[0] = {}, me: CurrentUser = feeUser()) =>
  renderUpdates(Q, { [Q]: figures, "/reports": [], "/reports/executions": page([]), ...answers }, me);

/** The section of the page under a heading. */
export const sectionOf = async (name: string | RegExp) => (await screen.findByRole("heading", { name })).closest("section") as HTMLElement;

/** The labels of a grid, each with its value. */
export const gridOf = (of: HTMLElement) => [...of.querySelectorAll("dt")].map((label) => [label.textContent, label.nextElementSibling?.textContent]);

/** The cells of the one table of a section. */
export const tableIn = (of: HTMLElement) => tableRows(within(of).getByRole("table"));

/** The report Fund Update as a firm that has it reads it. */
export const fundUpdateReport = {
  id: "88c655a2-9dd1-4655-9a86-0b0bd8e8470c", code: "fund-update", name: "Fund Update", function: "The figures of a managed fund at a quarter end.", scope: "Tenant", allowedTriggers: ["manual"],
};

/** A document of the quarter end: an execution of the report. */
export const documentOf = (id: string, overrides: Record<string, unknown> = {}) => ({
  id, reportId: fundUpdateReport.id, reportName: "Fund Update", status: "Succeeded", triggerKind: "Manual", created: "2028-04-03T02:31:00Z",
  parameters: { managedFundId: fundId, quarterEnd }, asOf: null, ...overrides,
});

/** The reads of a firm that has the report, with the documents it made. */
export const withDocuments = (documents: unknown[] = []) => ({ "/reports": [fundUpdateReport], "/reports/executions": page(documents) });
