import { fundLimitsRoute } from "@/features/fundLimits/fundLimitRoutes";
import { managedFundRoutes } from "@/features/managedFunds/managedFundRoutes";
import type { CurrentUser } from "@/features/session/sessionSlice";
import { feeUser, renderFees, stubBrowser } from "@/test/fees";
import { F, forbidden, fund, fundReads, unit } from "@/test/managedFunds";

// adviser-portal-fund-limits "Tests": the reads of the limits of a fund, on the days of the worked example (fund-limits §1.1).

/** The fund of the worked example, whose limits are checked through 2028-05-14: three breaches are open. */
export const limitedFund = (overrides: Record<string, unknown> = {}) =>
  fund({
    startDate: "2027-07-01", valuedThrough: "2028-05-14", multiRatePieFrom: "2027-12-29", incomeThrough: "2028-05-14", attributedThrough: "2028-05-14",
    unit: { ...unit, pricedThrough: "2028-05-12", dealtThrough: "2028-05-14" },
    limitsCheckedThrough: "2028-05-14", openLimitBreaches: 3, unassessedLimitBreaches: 2, pieRequirements: { quarterEnd: "2028-03-31", state: "Disregarded" },
    ...overrides,
  });

/** The base of the routes of the limits of the fund. */
export const L = `${F}/limits`;

/** Renders the page Fund limits and the pages of the limits of a fund at `path`, with the reads of the fund answered. */
export function renderLimits(path: string, answers: Parameters<typeof fundReads>[0] = {}, me: CurrentUser = feeUser()) {
  stubBrowser(path);
  return renderFees(me, [fundLimitsRoute, managedFundRoutes, forbidden], path, fundReads({ [F]: limitedFund(), ...answers }));
}

/** The list of the breaches of the fund. */
export const breachesCall = `${F}/limit-breaches`;

/** fund-limits §8.1: the breach of the worked example, ended and assessed, as the list has it. */
export const breachRow = (overrides: Record<string, unknown> = {}) => ({
  id: "b1b1b1b1-0000-4000-8000-000000000001", source: "Measured", group: "InvestmentPolicy", kind: "MixRange" as string | null,
  category: "AustralasianEquities" as string | null, title: null as string | null, status: "Ended", endReason: "BackInside" as string | null,
  firstDay: "2028-05-08", lastDay: "2028-05-11" as string | null, days: 4 as number | null, firstMeasured: 50.19 as number | null,
  lastMeasured: 50.53 as number | null, peakMeasured: 50.7 as number | null, min: 35 as number | null, max: 50 as number | null,
  foundAt: "2028-05-10T02:31:07Z", assessed: true, outcome: "Material" as string | null, awareOn: "2028-05-10" as string | null, ...overrides,
});

const open = { status: "Open", endReason: null, assessed: false, outcome: null, awareOn: null };

/** fund-limits §1.1: the two requirements of the investors, outside from the first day of the tax settings. */
export const fewInvestors = (overrides: Record<string, unknown> = {}) =>
  breachRow({
    id: "b1b1b1b1-0000-4000-8000-000000000002", group: "PieRequirement", kind: "MinimumInvestors", category: null, ...open, firstDay: "2027-12-29",
    lastDay: "2028-05-14", days: 138, firstMeasured: 5, lastMeasured: 9, peakMeasured: 4, min: 20, max: null, foundAt: "2027-12-31T02:12:00Z", ...overrides,
  });
export const largeInvestor = (overrides: Record<string, unknown> = {}) =>
  fewInvestors({
    id: "b1b1b1b1-0000-4000-8000-000000000003", kind: "MaximumInvestorInterest", firstMeasured: 40, lastMeasured: 49.2206, peakMeasured: 50, min: null,
    max: 20, ...overrides,
  });

/** fund-limits §1.1: a breach that a person recorded and nobody ended. */
export const recordedBreach = (overrides: Record<string, unknown> = {}) =>
  breachRow({
    id: "b1b1b1b1-0000-4000-8000-000000000004", source: "Recorded", group: "PieRequirement", kind: null, category: null,
    title: "Shareholding in KORU Limited above 20%", ...open, firstDay: "2028-05-02", lastDay: null, days: 15, firstMeasured: null, lastMeasured: null,
    peakMeasured: null, min: null, max: null, foundAt: "2028-05-16T01:20:00Z", ...overrides,
  });

/** fund-limits §8.1: the assessment of the worked example. */
export const assessment = (overrides: Record<string, unknown> = {}) => ({
  id: "a1a1a1a1-0000-4000-8000-000000000001", outcome: "Material", awareOn: "2028-05-10", cause: "KORU rose by 3.5% in four days.",
  reason: "The fund was above its range for Australasian equities for four days.", correctionSteps: "2,000 KORU shares were sold on 12 May 2028." as string | null,
  preventionSteps: "The holding is reviewed when it is within one percentage point of the range." as string | null, timeframe: null as string | null,
  reportedOn: null as string | null, by: { id: "u-1", name: "Alex Admin" }, at: "2028-05-15T01:12:40Z", current: true, ...overrides,
});

/** fund-limits §8.1: a breach read by itself. `row` is the breach as the list has it. */
export const breachOf = (row: { id: string }, overrides: Record<string, unknown> = {}) => ({
  ...row, description: null as string | null, netAssetValueOnFirstDay: 871159.75 as number | null, currency: "NZD", recordedBy: null as unknown,
  withdrawn: null as unknown, assessments: [] as unknown[], rowVersion: "AAAB", ...overrides,
});
export const endedBreach = (overrides: Record<string, unknown> = {}) => breachOf(breachRow(), { assessments: [assessment()], ...overrides });
export const openRecorded = (overrides: Record<string, unknown> = {}) =>
  breachOf(recordedBreach(), {
    description: "The fund holds 21% of the shares of KORU Limited.", recordedBy: { id: "u-1", name: "Alex Admin" }, ...overrides,
  });

/** The call and the route of a breach. */
export const breachCall = (breach: { id: string }) => `${breachesCall}/${breach.id}`;
export const breachPath = (breach: { id: string }) => `${L}/breaches/${breach.id}`;

/** The list of the checks of the fund. */
export const checksCall = `${F}/limit-checks`;

/** fund-limits R31: the check of 2028-05-08 of the worked example, as the list has it. */
export const checkRow = (overrides: Record<string, unknown> = {}) => ({
  date: "2028-05-08", complete: true, lineCount: 8, outsideCount: 3, notCheckedCount: 0, unitsOnIssue: 812400, investorCount: 9,
  largestInvestorPercent: 49.2206 as number | null, unknownPercent: 0 as number | null, ...overrides,
});
