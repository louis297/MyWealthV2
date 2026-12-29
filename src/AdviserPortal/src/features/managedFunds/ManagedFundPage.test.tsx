import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser, json, problem } from "@/test/fees";
import { F, fund, fundId, fundName, noContent, renderFund, requestsOf, sentTo, unit } from "@/test/managedFunds";

const held = fund({ unit: { ...unit, heldDate: "2026-12-23" } });
const notice =
  "The unit price of 2026-12-23 is held. The fund is not valued, priced or dealt after that day until a person settles it, and the accounts that hold its units are not valued either.";
const header = () => screen.findByRole("heading", { level: 1, name: fundName });

describe("The header of a fund (adviser-portal-managed-funds FU5, FU6, FU32)", () => {
  it("shows the name, the base currency, the status, the start day and the id with its button", async () => {
    renderFund(F);

    const title = await header();
    const block = title.closest("[data-slot=fund-header]") as HTMLElement;
    expect(block).toHaveTextContent("Base currency NZD");
    expect(within(block).getByText("Open")).toHaveAttribute("data-tone", "done");
    expect(block).toHaveTextContent("Start day 2026-09-01");
    expect(block).toHaveTextContent(`Id ${fundId}`);
    expect(within(block).getByRole("button", { name: /copy/i })).toBeInTheDocument();
    expect(screen.getAllByText("Every date on this page is a UTC date.")).toHaveLength(1);
  });

  it("has the tab Overview at its own address", async () => {
    const { router } = renderFund(F);

    await header();
    const tabs = within(screen.getByRole("navigation", { name: "Fund pages" })).getAllByRole("link");
    expect(tabs.map((tab) => [tab.textContent, tab.getAttribute("href")])).toContainEqual(["Overview", F]);
    expect(router.state.location.pathname).toBe(F);
  });

  it("says Not found for an id that is no fund of the firm", async () => {
    renderFund(F, { [F]: () => problem(404, {}) });

    expect(await screen.findByText("Not found")).toBeInTheDocument();
  });

  it.each([
    ["a TenantAdmin, of an Open fund", feeUser(), "Open", ["Edit"], ["Close"]],
    ["a TenantAdmin, of a Closed fund", feeUser(), "Closed", ["Edit"], ["Reopen"]],
    ["a ComplianceOfficer", officer(), "Open", [], []],
  ])("offers %s its actions", async (_who, me, status, links, buttons) => {
    renderFund(F, { [F]: fund({ status, isActive: status === "Open" }) }, me);

    const block = (await header()).closest("[data-slot=fund-header]") as HTMLElement;
    expect(["Edit"].filter((name) => within(block).queryByRole("link", { name }))).toEqual(links);
    expect(["Close", "Reopen"].filter((name) => within(block).queryByRole("button", { name }))).toEqual(buttons);
  });

  it("asks once before a close, and shows a refusal in the dialog", async () => {
    let refuse = true;
    const { requests } = renderFund(F, {
      [`POST ${F}/close`]: () => (refuse ? problem(400, { errors: { "": ["Close the accounts of the fund first."] } }) : noContent()),
    });

    await header();
    fireEvent.click(screen.getByRole("button", { name: "Close" }));
    const dialog = await screen.findByRole("dialog", { name: "Close this fund?" });
    expect(dialog).toHaveTextContent("Its accounts, its records and its history stay.");
    expect(requestsOf(requests, "POST", `${F}/close`)).toHaveLength(0);
    fireEvent.click(within(dialog).getByRole("button", { name: "Close the fund" }));
    expect(await within(dialog).findByText("Close the accounts of the fund first.")).toBeInTheDocument();
    refuse = false;
    fireEvent.click(within(dialog).getByRole("button", { name: "Close the fund" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    const bodies = await Promise.all(requestsOf(requests, "POST", `${F}/close`).map((request) => request.clone().json()));
    expect(bodies).toEqual([{ rowVersion: "AAAF" }, { rowVersion: "AAAF" }]);
  });

  it("reopens without a question and reads the fund again", async () => {
    let closed = true;
    const { requests } = renderFund(F, {
      [F]: () => json(fund(closed ? { status: "Closed", isActive: false } : {})),
      [`POST ${F}/reopen`]: () => {
        closed = false;
        return noContent();
      },
    });

    fireEvent.click(await screen.findByRole("button", { name: "Reopen" }));
    expect(await screen.findByRole("button", { name: "Close" })).toBeInTheDocument();
    expect(await sentTo(requests, "POST", `${F}/reopen`)).toEqual({ rowVersion: "AAAF" });
  });

  it.each([
    ["a TenantAdmin", feeUser()],
    ["a ComplianceOfficer", officer()],
  ])("shows %s the notice of a held price with its link", async (_who, me) => {
    renderFund(F, { [F]: held }, me);

    expect(await screen.findByText(notice)).toHaveClass("text-status-attention-foreground");
    expect(screen.getByRole("link", { name: "Open the price of 2026-12-23" })).toHaveAttribute("href", `${F}/unit-prices/2026-12-23`);
  });

  it("shows no notice while no price is held", async () => {
    renderFund(F);

    await header();
    expect(screen.queryByText(/is held/)).not.toBeInTheDocument();
  });
});

describe("The pages under the tab Unit prices (adviser-portal-fund-pricing-errors PE1)", () => {
  const tabs = ["Overview", "Valuation", "Unit prices", "Register", "Dealing", "Charges", "Settings"];

  it.each([
    ["a TenantAdmin", feeUser(), `${F}/price-checks`],
    ["a ComplianceOfficer", officer(), `${F}/price-checks`],
    ["a TenantAdmin", feeUser(), `${F}/price-checks/2026-12-22`],
    ["a TenantAdmin", feeUser(), `${F}/pricing-errors`],
    ["a TenantAdmin", feeUser(), `${F}/pricing-errors/new`],
    ["a ComplianceOfficer", officer(), `${F}/pricing-errors/7c1e`],
  ])("keep the header and the seven tabs for %s, with Unit prices current: %s", async (_who, me, path) => {
    renderFund(path, {}, me);

    await header();
    const nav = screen.getByRole("navigation", { name: "Fund pages" });
    expect(within(nav).getAllByRole("link").map((tab) => tab.textContent)).toEqual(tabs);
    expect(within(nav).getAllByRole("link", { current: "page" }).map((tab) => tab.textContent)).toEqual(["Unit prices"]);
  });

  it.each([`${F}/pricing-errors/new`, `${F}/pricing-errors/7c1e/edit`])("sends a ComplianceOfficer from the form %s to /forbidden", async (path) => {
    renderFund(path, {}, officer());

    expect(await screen.findByText("Forbidden page")).toBeInTheDocument();
  });
});
