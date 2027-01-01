import { vi } from "vitest";
import { fundUpdatesRoute } from "@/features/fundUpdates/fundUpdateRoutes";
import { managedFundRoutes } from "@/features/managedFunds/managedFundRoutes";
import type { CurrentUser } from "@/features/session/sessionSlice";
import { feeUser, renderFees, stubBrowser } from "@/test/fees";
import { F, forbidden, fund, fundReads, unit } from "@/test/managedFunds";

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
