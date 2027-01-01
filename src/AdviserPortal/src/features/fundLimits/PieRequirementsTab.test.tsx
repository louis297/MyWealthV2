import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser } from "@/test/fees";
import { L, largeInvestor, largestShare, limitedFund, quarterEnd, quarterEndsCall, renderLimits, requirement } from "@/test/fundLimits";
import { F, page, pathOf, queriesTo, tableRows } from "@/test/managedFunds";

const path = `${L}/pie-requirements`;
const waits = "text-status-attention-foreground";
const block = async (day = "2028-09-30") => (await screen.findByRole("heading", { level: 2, name: `Quarter end ${day}` })).closest("section") as HTMLElement;
const render = (quarters: unknown[], me = feeUser(), fund = limitedFund()) => renderLimits(path, { [F]: fund, [quarterEndsCall]: page(quarters) }, me);

beforeEach(() => {
  vi.useFakeTimers({ toFake: ["Date"] });
  vi.setSystemTime(new Date("2028-10-05T20:00:00Z"));
});
afterEach(() => vi.useRealTimers());

describe("The tab PIE requirements (adviser-portal-fund-limits FL23)", () => {
  it("says what it shows, what failed means, that it changes nothing and that a later assessment can change a past quarter end", async () => {
    render([quarterEnd()]);

    await block();
    for (const words of [
      "For each quarter end since the day from which your firm states this fund as a multi-rate PIE, the platform shows what the check of that day read for two requirements: the number of investors, and the largest investor's share of the units. It measures no other requirement, applies no exception and combines no associated investors. A breach of a PIE requirement that a person recorded is listed on each quarter end it was open on.",
      '"Failed" means that the check of the quarter end read the requirement outside its range, or that a recorded breach was open on that day.',
      "A later assessment can change what a past quarter end reads. The page shows what your firm says now.",
    ]) {
      expect(screen.getByText(words)).toBeInTheDocument();
    }
    const third = screen.getByText(/^This page changes nothing\./);
    expect(third).toHaveTextContent(
      'This page changes nothing. A quarter end that reads "Failed on this quarter end and on the one before" changes no tax settings, stops no income and no tax, and tells nobody. Whether the fund is still a PIE, and from which day, your firm decides. When it has decided, a TenantAdmin states the last PIE day.',
    );
    expect(within(third).getByRole("link", { name: "Tax settings" })).toHaveAttribute("href", `${F}/tax`);
  });

  it("shows a quarter end with its requirements: the measure, the check, the assessment, the state and the breach", async () => {
    const { requests } = render([quarterEnd({ requirements: [requirement(), largestShare({ outcome: "RequirementNotMet" })] })]);

    const quarter = await block();
    expect(within(quarter).getByText("Quarter from 2028-07-01")).toBeInTheDocument();
    expect(within(quarter).getByText("Failed on this quarter end.")).toHaveClass(waits);
    expect(within(quarter).getByRole("link", { name: "Check of 2028-09-30" })).toHaveAttribute("href", `${L}/checks/2028-09-30`);
    expect(within(quarter).queryByText("Disregarded quarter")).not.toBeInTheDocument();
    const table = within(quarter).getByRole("table", { name: "Requirements on 2028-09-30" });
    expect(tableRows(table)).toEqual([
      ["Requirement", "Measured", "Check", "Assessment", "State", "Breach"],
      ["Number of investors", "22At least 20", "Inside", "", "Inside", ""],
      [
        "Largest investor, share of the units", "21.4054%At most 20%", "Outside", "Assessed: the requirement was not met",
        "Failed on this quarter end. The next quarter end is 2028-12-31.", "Breach",
      ],
    ]);
    expect(within(table).getByRole("link", { name: "Breach" })).toHaveAttribute("href", `${L}/breaches/${largeInvestor().id}`);
    expect(requests.map(pathOf)).toEqual([F, quarterEndsCall]);
  });

  it("marks a disregarded quarter and says why a failure on it starts no count", async () => {
    render([quarterEnd({
      quarterEnd: "2028-06-30", quarterStart: "2028-04-01", disregarded: true, state: "Disregarded", requirements: [largestShare({ state: "Disregarded", remedyBy: null })],
    })]);

    const quarter = await block("2028-06-30");
    expect(within(quarter).getByText("Disregarded quarter")).toBeInTheDocument();
    expect(within(quarter).getByText(
      "It starts within six months and a day of the day from which the fund is stated as a multi-rate PIE. A failure on its last day starts no count.",
    )).toBeInTheDocument();
    expect(within(quarter).getAllByText("Failed, in a disregarded quarter")[0]).not.toHaveClass(waits);
  });

  it.each([
    ["Met", "Inside", false],
    ["NotChecked", "Not checked", false],
    ["Excepted", "Failed; assessed: an exception applies", false],
    ["NotRemedied", "Failed on this quarter end and on the one before", true],
  ])("says the state %s in words, of the quarter end and of a requirement", async (state, words, isWaiting) => {
    render([quarterEnd({ state, requirements: [largestShare({ state, remedyBy: null })] })]);

    const shown = within(await block()).getAllByText(words);
    expect(shown).toHaveLength(2);
    expect(shown.map((item) => item.classList.contains(waits))).toEqual([isWaiting, isWaiting]);
  });

  it("says that a requirement with a breach and no outcome is not assessed, and pages", async () => {
    const { requests } = renderLimits(path, { [quarterEndsCall]: page([quarterEnd()], 21) });

    expect(within(await block()).getByText("Not assessed")).toHaveClass(waits);
    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    await waitFor(() => expect(queriesTo(requests, quarterEndsCall)).toEqual([{ page: "1", pageSize: "20" }, { page: "2", pageSize: "20" }]));
  });

  it("says that no quarter end is checked yet, and from which day the fund is stated when that is to come", async () => {
    const { unmount } = render([]);
    expect(await screen.findByText("No quarter end of this fund is checked yet.")).toBeInTheDocument();
    expect(screen.queryByText(/^Your firm states it as a multi-rate PIE from/)).not.toBeInTheDocument();
    unmount();

    render([], feeUser(), limitedFund({ multiRatePieFrom: "2028-11-01" }));
    expect(await screen.findByText("Your firm states it as a multi-rate PIE from 2028-11-01.")).toBeInTheDocument();
  });

  it("says that the quarter ends could not be read", async () => {
    renderLimits(path, { [quarterEndsCall]: () => new Response("", { status: 500 }) });

    expect(await screen.findByText("The quarter ends could not be read.")).toBeInTheDocument();
  });
});

describe("A recorded breach on a quarter end, and who reads (adviser-portal-fund-limits FL24)", () => {
  it("shows its title and who recorded it, and no measure and no check", async () => {
    render([quarterEnd({
      requirements: [requirement({
        kind: null, title: "Shareholding in KORU Limited above 20%", breachId: "b4", status: null, measured: null, min: null, outcome: "ExceptionApplies", state: "Excepted",
      })],
    })]);

    expect(tableRows(within(await block()).getByRole("table"))[1]).toEqual([
      "Shareholding in KORU Limited above 20%Recorded by a person", "", "", "Assessed: an exception applies", "Failed; assessed: an exception applies", "Breach",
    ]);
  });

  it.each([["a TenantAdmin", feeUser()], ["a ComplianceOfficer", officer()]])("has no action for %s", async (_who, me) => {
    render([quarterEnd()], me);

    await block();
    expect(screen.getAllByRole("button").map((button) => button.textContent)).toEqual(["Previous", "Next"]);
  });
});

describe("A fund with no tax settings (adviser-portal-fund-limits FL5)", () => {
  it("says so in the place of the quarter ends, links to the checks and sends no read of them", async () => {
    const { requests } = render([], feeUser(), limitedFund({ multiRatePieFrom: null, pieRequirements: null }));

    expect(await screen.findByText(
      "This fund has no tax settings, so the platform checks no requirement of a PIE for it. Every check still counts its investors and its largest investor.",
    )).toBeInTheDocument();
    const links = screen.getAllByRole("link", { name: "Checks" });
    expect(links.map((link) => link.getAttribute("href"))).toEqual([`${L}/checks`, `${L}/checks`]);
    expect(screen.queryByText(/^This page changes nothing/)).not.toBeInTheDocument();
    expect(requests.map(pathOf)).toEqual([F]);
  });
});
