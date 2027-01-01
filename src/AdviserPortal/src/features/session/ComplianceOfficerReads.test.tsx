import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { appRoutes } from "@/app/router";
import { complianceOfficerPages } from "@/features/session/complianceOfficerPages";
import * as world from "@/test/complianceOfficer";
import { renderPortal } from "@/test/dueDiligence";
import { feeUser, type Handler } from "@/test/fees";

// adviser-portal-compliance-officer-accounts CO8, CR1, CR2: each page of the cut, driven as a ComplianceOfficer over a
// handler that fails every path outside the list of CR1, asks none of them and draws none of the actions that the
// constant of the pages names.

/** CR1: the calls a page of the cut may send for the role, all GET. */
const pageCalls = [
  /^\/users\/me$/,
  /^\/tenants\/by-code\/[^/]+$/,
  /^\/currencies$/,
  // The Customer item and list.
  /^\/users\/customers$/,
  /^\/users\/customers\/[^/]+$/,
  // The five reads: accounts.read, transactions.read, withdrawals.read, nominated-bank-accounts.read and
  // in-kind-transfers.read.
  /^\/accounts$/,
  /^\/accounts\/[^/]+(\/holdings|\/valuation|\/valuations(\/[^/]+)?|\/performance|\/interest-accruals)?$/,
  // adviser-portal-fund-tax FT30, FT32: the tax lines of a Custodial account of a Customer, on its tab Holdings (accounts.read).
  /^\/accounts\/[^/]+\/fund-tax-lines$/,
  // adviser-portal-fund-tax-statements TS31: the tax summaries over those lines, on their page (accounts.read).
  /^\/accounts\/[^/]+\/fund-tax-summaries$/,
  /^\/transactions(\/[^/]+)?$/,
  /^\/withdrawals(\/[^/]+)?$/,
  /^\/in-kind-transfers(\/[^/]+)?$/,
  // dealing-instructions.read (adviser-portal-fund-dealing UD19).
  /^\/dealing-instructions(\/[^/]+)?$/,
  // adviser-portal-fund-update UP36: the fund of a holding of units and its latest fund update, on the tab Holdings.
  /^\/dealing-funds$/,
  /^\/nominated-bank-accounts$/,
  // adviser-portal-advice-records AR26: the assignments of a Custodial account, on its tab Holdings (advice.read).
  /^\/accounts\/[^/]+\/portfolio\/assignments$/,
  // adviser-portal-advice-records AR40: the open reasons about them, in the same block (advice.read).
  /^\/users\/customers\/[^/]+\/advice-review$/,
];

/** Not a page's: the counts of the nav that the shell reads for the role (adviser-portal-nav-groups NG7). */
const shellCalls = [/^\/screening-hits$/, /^\/review-reasons$/, /^\/monitoring-alerts$/, /^\/advice-review-reasons$/];

function allowed(request: Request) {
  const path = new URL(request.url).pathname.replace(/^\/api/, "");
  return request.method === "GET" && [...pageCalls, ...shellCalls].some((pattern) => pattern.test(path));
}

/** The world for the calls of the list; a failure, recorded, for every other. */
function guarded(me: ReturnType<typeof feeUser>) {
  const outside: string[] = [];
  const inner = world.signedIn(me);
  const handler: Handler = (request) => {
    if (!allowed(request)) {
      outside.push(`${request.method} ${new URL(request.url).pathname}${new URL(request.url).search}`);
      return new Response("", { status: 500 });
    }
    return inner(request);
  };
  return { handler, outside };
}

/** The subjects each route of the constant is driven with: every account of the world, every kind of Transaction. */
const subjects: Record<string, string[]> = {
  "/customers/:id/accounts": [world.customerId],
  "/customers/:id/bank-accounts": [world.customerId],
  "/accounts/:id": [world.custodialId, world.externalId, world.closedId],
  "/accounts/:id/holdings": [world.custodialId, world.externalId, world.closedId],
  "/accounts/:id/fund-tax": [world.custodialId, world.externalId],
  "/accounts/:id/activity": [world.custodialId, world.externalId, world.closedId],
  "/accounts/:id/valuation": [world.custodialId, world.externalId],
  "/transactions/:id": [world.buyId, world.fillId, world.splitId, world.feeCollectionId],
  "/withdrawals/:id": [world.withdrawalId],
  "/transfers/:id": [world.transferId],
};

const cases = complianceOfficerPages.flatMap((page) =>
  (subjects[page.route] ?? []).map((id) => ({ name: page.name, path: page.route.replace(":id", id), actions: page.actions })),
);

/** Waits until the page has drawn and its reads have settled. */
async function settled() {
  await screen.findByRole("heading", { level: 1 }, { timeout: 3000 });
  await waitFor(() => expect(screen.queryByText("Loading…")).not.toBeInTheDocument(), { timeout: 3000 });
  await new Promise((resolve) => setTimeout(resolve, 300));
}

describe("the calls of the pages of a ComplianceOfficer (adviser-portal-compliance-officer-accounts CO8, CR1, CR2)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  it("drives every page of the constant", () => {
    expect(complianceOfficerPages.every((page) => (subjects[page.route] ?? []).length > 0)).toBe(true);
    expect(Object.keys(subjects).filter((route) => !complianceOfficerPages.some((page) => page.route === route))).toEqual([]);
  });

  it.each(cases)("$name at $path sends no call outside the list and draws no action", async ({ path, actions }) => {
    const { handler, outside } = guarded(world.officer());
    renderPortal(world.officer(), appRoutes, path, handler);

    await settled();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
    expect(outside).toEqual([]);
    const main = screen.getByRole("main");
    for (const name of actions) {
      expect(within(main).queryByRole("button", { name })).not.toBeInTheDocument();
      expect(within(main).queryByRole("link", { name })).not.toBeInTheDocument();
    }
  });

  it("would see a call outside the list: a TenantAdmin's page of a Custodial account reads the orders and the portfolio", async () => {
    const { handler, outside } = guarded(feeUser());
    renderPortal(feeUser(), appRoutes, `/accounts/${world.custodialId}/holdings`, handler);

    await settled();
    await waitFor(() => expect(outside.some((call) => call.startsWith("GET /api/accounts/") && call.includes("/portfolio"))).toBe(true));
  });
});
