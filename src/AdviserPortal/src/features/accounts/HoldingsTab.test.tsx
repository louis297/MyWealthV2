import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { appRoutes } from "@/app/router";
import { adviser } from "@/test/advice";
import { givenId } from "@/test/adviceRecords";
import * as world from "@/test/complianceOfficer";
import { renderPortal } from "@/test/dueDiligence";
import { feeUser, json, requestsTo } from "@/test/fees";
import { formatInstant } from "@/shared/time/instant";
import { fundAccount, fundId, page, pathOf } from "@/test/managedFunds";
import { A, accountId, dealingAccount, dealingFund, otherFund, renderDealing, unitHolding } from "@/test/unitDealing";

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

describe("the units of a managed fund on the tab Holdings (adviser-portal-fund-dealing UD1 to UD3)", () => {
  const tab = `${A}/holdings`;
  const held = () => screen.findByRole("table", { name: "Holdings" }, { timeout: 5000 });
  const sentence = "Units of a managed fund are issued and cancelled by the fund. They cannot be bought, sold or transferred.";
  const other = unitHolding({ id: "h-2", instrumentId: "i-9", symbol: "AIA", name: "Auckland Airport", quantity: 10 });

  it.each([
    ["a TenantAdmin", feeUser()],
    ["an Adviser", adviser()],
  ])("offers %s Apply for units, and Redeem on the row of a holding of units, with what is reserved", async (_who, me) => {
    renderDealing(tab, {
      [A]: dealingAccount({ reservedUnits: [{ managedFundId: fundId, symbol: "EXBF", units: 250.25 }] }),
      [tab]: { items: [unitHolding(), other] },
    }, me);

    const table = await held();
    expect(await screen.findByRole("link", { name: "Apply for units" })).toHaveAttribute("href", `${A}/apply`);
    const links = within(table).getAllByRole("link", { name: "Redeem" });
    expect(links.map((link) => link.getAttribute("href"))).toEqual([`${A}/redeem?fund=${fundId}`]);
    expect(links[0].closest("tr")).toHaveTextContent("EXBF");
    expect(links[0].closest("tr")).toHaveTextContent("250.2500 units reserved for a redemption");
    expect(within(table).getByText("AIA").closest("tr")).not.toHaveTextContent("reserved");
    expect(screen.getByText(sentence)).toBeInTheDocument();
  });

  it("shows no Apply for units with no fund in the currency of the account, and no sentence with no unit held", async () => {
    const { requests } = renderDealing(tab, { "/dealing-funds": page([otherFund({ baseCurrency: "USD" })]), [tab]: { items: [other] } });

    await held();
    await waitFor(() => expect(requestsTo(requests, "GET", "/dealing-funds")).toHaveLength(1));
    expect(screen.queryByText("Apply for units")).not.toBeInTheDocument();
    expect(screen.queryByText(sentence)).not.toBeInTheDocument();
    expect(screen.queryByText("Redeem")).not.toBeInTheDocument();
  });

  it("disables Apply for units on an account that follows a portfolio (UD2)", async () => {
    renderDealing(tab, {
      [`${A}/portfolio`]: { accountId, portfolioId: "p-1", status: "Active", rebalance: null },
      "/portfolios/p-1": { id: "p-1", name: "Growth", baseCurrency: "NZD", isActive: true, lines: [], rowVersion: "AAAA" },
    });

    expect(await screen.findByText("An account that follows a portfolio cannot apply for units.", {}, { timeout: 5000 })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Apply for units" })).toBeDisabled();
    expect(screen.queryByRole("link", { name: "Apply for units" })).not.toBeInTheDocument();
  });

  it.each([
    ["an External account", dealingAccount({ custodyMode: "External" })],
    ["an account of a fund", fundAccount({ id: accountId })],
  ])("offers nothing on %s, and reads no fund that deals", async (_case, account) => {
    const { requests } = renderDealing(tab, { [A]: account, "/dealing-funds": page([dealingFund({ latestFundUpdate: "2026-12-31" })]) });

    await held();
    expect(screen.queryByText(/^(Apply for units|Redeem|Fund updates)$/)).not.toBeInTheDocument();
    expect(requests.map(pathOf)).not.toContain("/dealing-funds");
  });
});

describe("the fund updates of a holding of units (adviser-portal-fund-update UP36)", () => {
  const tab = `${A}/holdings`;
  const released = page([dealingFund({ latestFundUpdate: "2026-12-31" }), otherFund()]);
  const ofTwoFunds = { items: [unitHolding(), unitHolding({ id: "h-2", instrumentId: "i-2", symbol: "EXGF", name: "Example Growth Fund" })] };
  const closed = dealingAccount({ status: "Closed", isActive: false, reservedUnits: [{ managedFundId: fundId, symbol: "EXBF", units: 250.25 }] });

  it.each([
    ["a TenantAdmin", dealingAccount(), feeUser(), true],
    ["an Adviser", dealingAccount(), adviser(), true],
    ["a ComplianceOfficer, with no action", dealingAccount(), world.officer(), false],
    ["a TenantAdmin of a Closed account, with no action", closed, feeUser(), false],
  ])("is a link on the row of a fund that has a released one, for %s", async (_who, account, me, deals) => {
    const { requests } = renderDealing(tab, { [A]: account, [tab]: ofTwoFunds, "/dealing-funds": released }, me);

    const link = await screen.findByRole("link", { name: "Fund updates" }, { timeout: 5000 });
    expect(link).toHaveAttribute("href", `/fund-updates/${fundId}`);
    expect(link.closest("tr")).toHaveTextContent("EXBF");
    expect(requestsTo(requests, "GET", "/dealing-funds")).toHaveLength(1);
    // Who sees the actions and the reserved units does not change.
    expect(screen.queryAllByRole("link", { name: "Apply for units" })).toHaveLength(deals ? 1 : 0);
    expect(screen.queryAllByRole("link", { name: "Redeem" })).toHaveLength(deals ? 2 : 0);
    expect(screen.queryByText(/reserved for a redemption/)).not.toBeInTheDocument();
    expect(screen.queryAllByText(/^Units of a managed fund are issued and cancelled/)).toHaveLength(deals ? 1 : 0);
  });

  it("is not there while no fund update is released", async () => {
    renderDealing(tab, {}, feeUser());

    await screen.findByRole("link", { name: "Redeem" }, { timeout: 5000 });
    expect(screen.queryByRole("link", { name: "Fund updates" })).not.toBeInTheDocument();
  });
});
