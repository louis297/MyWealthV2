import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { appRoutes } from "@/app/router";
import { adviser } from "@/test/advice";
import { givenId } from "@/test/adviceRecords";
import * as world from "@/test/complianceOfficer";
import { renderPortal } from "@/test/dueDiligence";
import { feeUser, json, requestsTo } from "@/test/fees";
import { formatInstant } from "@/shared/time/instant";

const holdings = (accountId: string) => `/accounts/${accountId}/holdings`;
const history = (accountId: string) => `/accounts/${accountId}/portfolio/assignments`;

function rows(table: HTMLElement) {
  return within(table)
    .getAllByRole("row")
    .map((row) => [...row.querySelectorAll("th,td")].map((cell) => cell.textContent));
}

describe("the block Portfolio and advice of the tab Holdings (adviser-portal-advice-records AR26)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  it("shows a ComplianceOfficer every assignment from one call, with a link to the advice and none to a portfolio", async () => {
    const { requests } = renderPortal(world.officer(), appRoutes, holdings(world.custodialId), world.signedIn(world.officer()));

    const table = await screen.findByRole("table", { name: "Assignments" }, { timeout: 5000 });
    expect(screen.getByRole("heading", { name: "Portfolio and advice" })).toBeInTheDocument();
    expect(rows(table)).toEqual([
      ["Portfolio", "Assigned", "Ended", "Advice"],
      ["Growth", `${formatInstant("2026-12-29T22:14:00Z")} by Ann Adviser`, "—", "Follows the advice namedInvesting your savings of 2026-12-29"],
      ["Balanced", `${formatInstant("2026-11-02T03:00:00Z")} by Ann Adviser`, "Not recorded", "No advice namedThe customer asked for it."],
    ]);
    expect(within(table).getAllByRole("link").map((link) => link.getAttribute("href"))).toEqual([
      `/customers/${world.customerId}/advice/records/${givenId}`,
    ]);
    expect(within(table).queryByRole("button")).not.toBeInTheDocument();
    for (const name of ["Link advice", "Earlier assignments"]) {
      expect(screen.queryByRole("button", { name })).not.toBeInTheDocument();
    }
    expect(requestsTo(requests, "GET", history(world.custodialId))).toHaveLength(1);
    expect(requestsTo(requests, "GET", `/accounts/${world.custodialId}/portfolio`)).toHaveLength(0);
  });

  it("says that an account follows no portfolio, and shows no block for an External account", async () => {
    const signedIn = world.signedIn(world.officer());
    const { router, requests } = renderPortal(world.officer(), appRoutes, holdings(world.custodialId), (request) =>
      request.url.endsWith(history(world.custodialId)) ? json([]) : signedIn(request),
    );

    expect(await screen.findByText("This account follows no portfolio.", {}, { timeout: 5000 })).toBeInTheDocument();
    await router.navigate(holdings(world.externalId));
    await screen.findByRole("heading", { name: "Share trading" });
    await waitFor(() => expect(screen.queryByRole("heading", { name: "Portfolio and advice" })).not.toBeInTheDocument());
    expect(requestsTo(requests, "GET", history(world.externalId))).toHaveLength(0);
  });

  it.each([
    ["a TenantAdmin", feeUser()],
    ["an Adviser", adviser()],
  ])("shows %s no such block, and sends no such call", async (_who, me) => {
    const { requests } = renderPortal(me, appRoutes, holdings(world.custodialId), world.signedIn(me));

    await screen.findByRole("table", { name: "Holdings" }, { timeout: 5000 });
    await waitFor(() => expect(requestsTo(requests, "GET", `/accounts/${world.custodialId}/portfolio`)).toHaveLength(1));
    expect(screen.queryByRole("heading", { name: "Portfolio and advice" })).not.toBeInTheDocument();
    expect(requestsTo(requests, "GET", history(world.custodialId))).toHaveLength(0);
  });
});
