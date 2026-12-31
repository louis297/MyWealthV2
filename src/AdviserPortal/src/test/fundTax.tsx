import { fundTaxListRoute } from "@/features/fundTax/fundTaxRoutes";
import { managedFundRoutes } from "@/features/managedFunds/managedFundRoutes";
import type { CurrentUser } from "@/features/session/sessionSlice";
import { feeUser, renderFees, stubBrowser } from "@/test/fees";
import { F, forbidden, fund, fundReads, page } from "@/test/managedFunds";

// adviser-portal-fund-income "Tests": the reads of the tax of a fund, on the days of the worked example (fund-income §1.1).

/** A fund whose income is worked out through the day it is valued through. */
export const taxedFund = (overrides: Record<string, unknown> = {}) =>
  fund({ startDate: "2027-07-01", multiRatePieFrom: "2027-10-01", incomeThrough: "2027-10-07", valuedThrough: "2027-10-07", ...overrides });

/** The base of the routes of the tax of the fund, and its calls. */
export const T = `${F}/tax`;
export const settingsCall = `${F}/tax-settings`;
export const incomeCall = `${F}/income`;

/** fund-income R28: the tax settings of the fund, in effect, with an income that waits for nothing. */
export const taxSettings = (overrides: Record<string, unknown> = {}) => ({
  id: "5f0c1d7e-0000-4000-8000-000000000001", multiRatePieFrom: "2027-10-01", state: "InEffect", attributionPeriod: "Day", calculationOption: "Quarterly",
  incomeThrough: "2027-10-07", attributedThrough: null, waitingFor: null, statedBy: { id: "u-1", name: "Alex Admin" }, statedAt: "2027-09-20T03:14:00Z",
  multiRatePieTo: null, lastDayStatedBy: null, lastDayStatedAt: null, ended: false, irdNumber: null, rowVersion: "AAAT", ...overrides,
});

/** fund-income R21: a day that waits for two Instruments. */
export const waiting = {
  date: "2027-10-08",
  instruments: [
    { instrumentId: "i-1", symbol: "NEWCO.SIM", name: "Newco Inc" },
    { instrumentId: "i-2", symbol: "OTHER.SIM", name: "Other Limited" },
  ],
};

/** fund-income R29: the income of 2027-10-01 of the worked example, as the list has it. */
export const incomeSummary = (overrides: Record<string, unknown> = {}) => ({
  date: "2027-10-01", taxYear: 2028, assessableIncome: 4215.63196721, deductions: 50.09786301, taxableAmount: 4165.5341042, notIncomeAmount: 0,
  imputationCredits: 1050, foreignTaxCredits: 0, complete: true, incompleteLines: 0, ...overrides,
});

/** The income of 2027-10-06, which has a loss, a dividend that is not income and a foreign tax credit. */
export const lossSummary = (overrides: Record<string, unknown> = {}) =>
  incomeSummary({
    date: "2027-10-06", assessableIncome: 33.97868852, deductions: 50.0630137, taxableAmount: -16.08432518, notIncomeAmount: 2361.6, imputationCredits: 0,
    foreignTaxCredits: 354.24, ...overrides,
  });

/** Renders `/fund-tax` or a page of the tax of a fund, with the reads of the fund answered; `answers` as for `fundReads`. */
export function renderTax(path: string, answers: Parameters<typeof fundReads>[0] = {}, me: CurrentUser = feeUser()) {
  stubBrowser(path);
  return renderFees(me, [fundTaxListRoute, managedFundRoutes, forbidden], path, fundReads({
    [F]: taxedFund(), [settingsCall]: taxSettings(), [incomeCall]: page([]), ...answers,
  }));
}
