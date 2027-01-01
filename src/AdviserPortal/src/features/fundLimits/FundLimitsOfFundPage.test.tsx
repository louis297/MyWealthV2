import { screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser, requestsTo } from "@/test/fees";
import { breachesCall, L, limitedFund, renderLimits } from "@/test/fundLimits";
import { F, fundName, page } from "@/test/managedFunds";

const tabs = [["Breaches", L], ["Checks", `${L}/checks`], ["PIE requirements", `${L}/pie-requirements`]];
const shown = async () => within(await screen.findByRole("navigation", { name: "Limit pages" })).getAllByRole("link");
const header = () => document.querySelector("[data-slot=fund-limits-header]") as HTMLElement;

describe("The limits of a fund (adviser-portal-fund-limits FL4, FL5)", () => {
  it.each([["a TenantAdmin", feeUser()], ["a ComplianceOfficer", officer()]])("shows %s its header with no action and the three tabs, each a route", async (_who, me) => {
    const { requests } = renderLimits(L, { [breachesCall]: page([]) }, me);

    expect((await shown()).map((link) => [link.textContent, link.getAttribute("href")])).toEqual(tabs);
    expect(screen.getByRole("heading", { level: 1, name: `Limits of ${fundName}` })).toBeInTheDocument();
    for (const words of ["Base currency NZD", "Open", "Checked through 2028-05-14"]) {
      expect(within(header()).getByText(words)).toBeInTheDocument();
    }
    expect(header()).toHaveTextContent("3 breach(es) open, 2 not assessed.");
    expect(within(header()).getByRole("link", { name: "The fund" })).toHaveAttribute("href", F);
    expect(within(header()).queryByRole("button")).not.toBeInTheDocument();
    expect(screen.getAllByText("Every date on this page is a UTC date.")).toHaveLength(1);
    expect(screen.queryByRole("navigation", { name: "Fund pages" })).not.toBeInTheDocument();
    expect(requestsTo(requests, "GET", F)).toHaveLength(1);
  });

  it("links the breaches that nobody assessed, the quarter end of a PIE and the last PIE day, each only when there is one", async () => {
    const { unmount } = renderLimits(L, { [F]: limitedFund({ multiRatePieTo: "2029-03-31" }) });
    await shown();
    const waits = within(header()).getByRole("link", { name: "2 not assessed." });
    expect(waits).toHaveAttribute("href", `${L}?assessed=false`);
    expect(waits).toHaveClass("text-status-attention-foreground");
    expect(within(header()).getByRole("link", { name: "PIE requirements on 2028-03-31: Failed, in a disregarded quarter" })).toHaveAttribute("href", `${L}/pie-requirements`);
    expect(within(header()).getByRole("link", { name: "Last PIE day 2029-03-31" })).toHaveAttribute("href", `${F}/tax`);
    unmount();

    renderLimits(L, { [F]: limitedFund({ unassessedLimitBreaches: 0, pieRequirements: null }) });
    await shown();
    expect(header()).toHaveTextContent("3 breach(es) open, 0 not assessed.");
    expect(within(header()).getAllByRole("link").map((link) => link.textContent)).toEqual(["The fund"]);
    expect(header()).not.toHaveTextContent("PIE");
  });

  it.each([
    ["Met", "Inside", false],
    ["NotChecked", "Not checked", false],
    ["Excepted", "Failed; assessed: an exception applies", false],
    ["Disregarded", "Failed, in a disregarded quarter", false],
    ["FirstQuarter", "Failed on this quarter end.", true],
    ["NotRemedied", "Failed on this quarter end and on the one before", true],
  ])("says the state %s of the latest quarter end in words", async (state, words, waits) => {
    renderLimits(L, { [F]: limitedFund({ pieRequirements: { quarterEnd: "2028-03-31", state } }) });
    await shown();

    const link = within(header()).getByRole("link", { name: `PIE requirements on 2028-03-31: ${words}` });
    expect(link.classList.contains("text-status-attention-foreground")).toBe(waits);
  });

  it.each([
    ["a fund that is not checked yet", { limitsCheckedThrough: null }, "Not checked yet"],
    ["a fund with no unit", { limitsCheckedThrough: null, unit: null, status: "Closed", isActive: false }, "Not checked: this fund has no unit."],
  ])("says so for %s, with the three tabs", async (_case, overrides, words) => {
    renderLimits(L, { [F]: limitedFund(overrides) });

    expect(await shown()).toHaveLength(3);
    expect(within(header()).getByText(words)).toBeInTheDocument();
    expect(header()).not.toHaveTextContent("Checked through");
  });

  it.each([
    [L, "Breaches"],
    [`${L}/breaches/new`, "Breaches"],
    [`${L}/breaches/b-1`, "Breaches"],
    [`${L}/breaches/b-1/assess`, "Breaches"],
    [`${L}/checks`, "Checks"],
    [`${L}/checks/2028-05-08`, "Checks"],
    [`${L}/pie-requirements`, "PIE requirements"],
  ])("keeps the header on %s and marks the tab %s", async (path, label) => {
    renderLimits(path);

    expect((await shown()).filter((link) => link.getAttribute("aria-current") === "page").map((link) => link.textContent)).toEqual([label]);
    expect(screen.getByRole("heading", { level: 1, name: `Limits of ${fundName}` })).toBeInTheDocument();
  });

  it.each(["/breaches/new", "/breaches/b-1/assess"])("sends a ComplianceOfficer on the form %s to /forbidden", async (path) => {
    renderLimits(`${L}${path}`, {}, officer());

    expect(await screen.findByText("Forbidden page")).toBeInTheDocument();
  });

  it("says that a fund is not found", async () => {
    renderLimits(L, { [F]: () => new Response("", { status: 404 }) });

    expect(await screen.findByText("Not found")).toBeInTheDocument();
    expect(screen.queryByRole("navigation")).not.toBeInTheDocument();
  });
});
