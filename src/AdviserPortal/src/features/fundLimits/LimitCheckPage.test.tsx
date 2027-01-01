import { screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { breachRow, checkLine, checksCall, L, limitCheck, limitedFund, renderLimits } from "@/test/fundLimits";
import { F, pathOf, tableRows } from "@/test/managedFunds";

const day = "2028-05-08";
const pathTo = (date: string) => `${L}/checks/${date}`;
const render = (check: Record<string, unknown> = {}, answers: Record<string, unknown> = {}, date = day) =>
  renderLimits(pathTo(date), { [`${checksCall}/${date}`]: limitCheck({ date, ...check }), ...answers });
const grid = async () => {
  const main = (await screen.findByText("Investors with 5% or more", { selector: "dt" })).closest("dl") as HTMLElement;
  return Object.fromEntries([...main.children].map((item) => [item.querySelector("dt")!.textContent, item.querySelector("dd")!.textContent]));
};
const lines = () => screen.findByRole("table", { name: "Lines" });

describe("The check of a day (adviser-portal-fund-limits FL19)", () => {
  it("shows the figures of the day, with links to the fund valuation and to the target mix", async () => {
    const { requests } = render();

    expect(await grid()).toEqual({
      "Units on issue": "812,400.0000", Investors: "9", "Largest investor": "49.2206%", "Investors with 5% or more": "2", "Assets measured": "872,640.00 NZD",
      "In no category": "0.00%", "Target mix read": "From 2028-04-17",
    });
    expect(screen.getByRole("heading", { level: 2, name: `Check of ${day}` })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "872,640.00 NZD" })).toHaveAttribute("href", `${F}/valuations/${day}`);
    expect(screen.getByRole("link", { name: "From 2028-04-17" })).toHaveAttribute("href", `${F}/fund-updates/target-mix`);
    expect(screen.getByRole("link", { name: "All checks" })).toHaveAttribute("href", `${L}/checks`);
    expect(screen.queryByText(/^A limit of this day could not be checked/)).not.toBeInTheDocument();
    expect(requests.map(pathOf).filter((call) => call !== "/currencies")).toEqual([F, `${checksCall}/${day}`]);
  });

  it("says what a check has not: no unit, no mix and no target mix", async () => {
    render({ unitsOnIssue: 0, investorCount: 0, largestInvestorPercent: null, investorsAtFivePercent: 0, mixTotal: null, unknownPercent: null, targetMix: null, lines: [], largeInvestors: [] });

    expect(await grid()).toMatchObject({ "Largest investor": "No unit on issue", "Assets measured": "No mix was worked out", "In no category": "", "Target mix read": "None" });
  });

  it("names the first target mix of a fund, which has no day", async () => {
    render({ targetMix: { id: "m-0", effectiveFrom: null } });

    expect((await grid())["Target mix read"]).toBe("The first target mix");
  });

  it("says of a check that is not complete that an open breach stays as it was", async () => {
    render({ complete: false });

    expect(await screen.findByText("A limit of this day could not be checked. A breach that was open stays as it was.")).toBeInTheDocument();
  });

  it.each([
    ["a day between", day, ["2028-05-07", "2028-05-09"]],
    ["the start day of the fund", "2027-07-01", [null, "2027-07-02"]],
    ["the last day that is checked", "2028-05-14", ["2028-05-13", null]],
  ])("links the neighbouring days that are checked: %s", async (_case, date, [before, after]) => {
    render({}, {}, date);
    await lines();

    const hrefOf = (name: string) => screen.queryByRole("link", { name })?.getAttribute("href") ?? null;
    expect([hrefOf("Day before"), hrefOf("Day after")]).toEqual([before && pathTo(before), after && pathTo(after)]);
  });

  it("says that a day has no check, with the link to the tab", async () => {
    renderLimits(pathTo("2029-01-01"));

    expect(await screen.findByText("This day is not checked.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "All checks" })).toHaveAttribute("href", `${L}/checks`);
  });
});

describe("The lines of a check (adviser-portal-fund-limits FL20, FL21)", () => {
  it("shows each limit with its measure, its range by the ends it has, its status and its breach", async () => {
    render();

    const table = await lines();
    expect(tableRows(table)).toEqual([
      ["Limit", "Group", "Measured", "Range", "Status", "Breach"],
      ["Cash and cash equivalents, share of the assets", "Investment policy limit", "12.22%", "5% to 20%", "Inside", ""],
      ["International fixed interest, share of the assets", "Investment policy limit", "3.06%", "0% to 10%", "Inside", ""],
      ["Australasian equities, share of the assets", "Investment policy limit", "50.19%", "35% to 50%", "Outside", "Breach"],
      ["International equities, share of the assets", "Investment policy limit", "24.85%", "20% to 40%", "Inside", ""],
      ["Listed property, share of the assets", "Investment policy limit", "9.68%", "5% to 15%", "Inside", ""],
      ["Other, share of the assets", "Investment policy limit", "0.00%", "0% to 2%", "Inside", ""],
      ["Number of investors", "PIE requirement", "9", "At least 20", "Outside", "Breach"],
      ["Largest investor, share of the units", "PIE requirement", "49.2206%", "At most 20%", "Outside", "Breach"],
    ]);
    expect(within(table).getAllByRole("link", { name: "Breach" })[0]).toHaveAttribute("href", `${L}/breaches/${breachRow().id}`);
    expect(within(table).getAllByText("Outside")[0]).toHaveAttribute("data-tone", "attention");
    expect(within(table).getAllByText("Inside")[0]).toHaveAttribute("data-tone", "neutral");
  });

  it.each([
    ["ValuationIncomplete", "The fund valuation of this day leaves something out, so a share would be of the wrong whole."],
    ["NoAssets", "The assets of the fund came to 0 or less on this day."],
    ["NoUnits", "No unit was on issue at the end of this day."],
  ])("says why a line is not checked: %s", async (reason, words) => {
    render({ complete: false, lines: [checkLine({ measured: null, status: "NotChecked", reason })] });

    const [, row] = tableRows(await lines());
    expect(row).toEqual(["Cash and cash equivalents, share of the assets", "Investment policy limit", "", "5% to 20%", `Not checked${words}`, ""]);
    expect(screen.getByText("Not checked")).toHaveAttribute("data-tone", "neutral");
  });

  it("says under the lines that a check is no statement about the policy or the Act", async () => {
    render();

    expect(await screen.findByText(
      "A check that reads Inside on every line is no statement that the fund meets its investment policy or the Income Tax Act. The platform measures these lines and nothing else.",
    )).toBeInTheDocument();
    expect(screen.queryByText(/is in no asset category/)).not.toBeInTheDocument();
  });

  it("says what a share in no category can hide", async () => {
    render({ unknownPercent: 4.5 });

    expect(await screen.findByText(
      "4.50% of the assets is in no asset category. A line can read Inside while the fund holds something that nobody categorised.",
    )).toBeInTheDocument();
  });

  it("says of a check with no line why it has none", async () => {
    render({ lines: [] });

    expect(await screen.findByText(
      "No limit was checked on this day: the target investment mix had no range, and the fund was not stated as a multi-rate PIE on it.",
    )).toBeInTheDocument();
    expect(screen.queryByRole("table", { name: "Lines" })).not.toBeInTheDocument();
    expect(screen.queryByText(/^A check that reads Inside/)).not.toBeInTheDocument();
  });
});

describe("The investors with 5% or more (adviser-portal-fund-limits FL22)", () => {
  it("lists them in the order of the read, with the words of the kind of holder", async () => {
    render();

    const table = await screen.findByRole("table", { name: "Investors with 5% or more" });
    expect(tableRows(table)).toEqual([
      ["Customer", "Kind", "Units", "Share"],
      ["Aroha Example", "Individual", "399,868.2100", "49.2206%"],
      ["Example Family Trust", "No due diligence record", "200,000.0000", "24.6184%"],
    ]);
    expect(within(table).getByRole("link", { name: "Aroha Example" })).toHaveAttribute("href", "/customers/c-1");
    expect(screen.getByText(
      "Worked out now from the unit register at the end of this day, with each name as it is today. The units of a Customer are added over every Account. The platform does not combine investors who are associated: that is your firm's to check.",
    )).toBeInTheDocument();
  });

  it("says that nobody held 5% or more", async () => {
    render({ largeInvestors: [] });

    expect(await screen.findByText("No investor held 5% or more.")).toBeInTheDocument();
  });
});

describe("The check of a day of a fund that is closed", () => {
  it("is shown as of any fund", async () => {
    render({}, { [F]: limitedFund({ status: "Closed", isActive: false }) });

    expect(await lines()).toBeInTheDocument();
  });
});
