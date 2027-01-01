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
