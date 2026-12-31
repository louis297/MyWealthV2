import { fundTaxListRoute } from "@/features/fundTax/fundTaxRoutes";
import { managedFundRoutes } from "@/features/managedFunds/managedFundRoutes";
import type { CurrentUser } from "@/features/session/sessionSlice";
import { feeUser, renderFees, stubBrowser } from "@/test/fees";
import { forbidden, fund, fundReads } from "@/test/managedFunds";

// adviser-portal-fund-income "Tests": the reads of the tax of a fund, on the days of the worked example (fund-income §1.1).

/** A fund whose income is worked out through the day it is valued through. */
export const taxedFund = (overrides: Record<string, unknown> = {}) =>
  fund({ startDate: "2027-07-01", multiRatePieFrom: "2027-10-01", incomeThrough: "2027-10-07", valuedThrough: "2027-10-07", ...overrides });

/** Renders `/fund-tax` or a page of the tax of a fund, with the reads of the fund answered; `answers` as for `fundReads`. */
export function renderTax(path: string, answers: Parameters<typeof fundReads>[0] = {}, me: CurrentUser = feeUser()) {
  stubBrowser(path);
  return renderFees(me, [fundTaxListRoute, managedFundRoutes, forbidden], path, fundReads(answers));
}
