import { screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { accountId } from "@/test/advice";
import { chooseOption, openSelect } from "@/test/chooseOption";
import { renderUnits, southFundId, taxSummary, type UnitWorld } from "@/test/units";

// customer-portal-fund-tax "Fund tax" (C164 to C170), with the unit holder B of fund-tax-statements §1.1.

const title = "Fund tax";
const summariesRead = `GET /accounts/${accountId}/fund-tax-summaries?pageSize=20`;
const year2028 = "2028 (1 April 2027 to 31 March 2028)";
const year2029 = "2029 (1 April 2028 to 31 March 2029)";

/** The same fund a year later, with one quarter applied so far, and another fund of the same year. */
const soFar = taxSummary({
  taxYear: 2029,
  final: false,
  through: "2028-06-30",
  certificateReference: "J8N3R5TWD-2029",
  rateChanged: false,
  byRate: [taxSummary().byRate[1]],
  foreignTaxCreditsNotUsed: 26.36,
});
const south = taxSummary({ managedFundId: southFundId, managedFundName: "South Growth Fund", symbol: "SGF" });

async function open(fundTax: UnitWorld["fundTax"], world: Partial<UnitWorld> = {}) {
  const { sent, atRest } = renderUnits({ fundTax, ...world });
  await atRest();
  return { sent };
}

const headings = (level: number, scope: HTMLElement = screen.getByRole("main")) =>
  within(scope).queryAllByRole("heading", { level }).map((heading) => heading.textContent);
const section = () => screen.getByRole("heading", { level: 2, name: title }).closest("section")!;
const block = (fund = "North Balanced Fund (NBF)") =>
  within(section()).getByRole("heading", { level: 3, name: fund }).closest("[data-slot=card]") as HTMLElement;

/** The figures under a heading of a block: each label with its value, then its note when it has one. */
function figures(name: string, scope = block()) {
  const list = within(scope).getByRole("heading", { level: 4, name }).parentElement!.querySelector("dl")!;
  return [...list.querySelectorAll("dt")].map((label) => [
    label.textContent,
    ...[...label.nextElementSibling!.childNodes].map((node) => node.textContent),
  ]);
}

describe("the section Fund tax (C164)", () => {
  it("says what it shows, and links to the rate on the Profile page", async () => {
    const { sent } = await open([taxSummary()]);

    expect(section()).toHaveTextContent(
      'This shows the income that a managed fund attributed to this account, the tax the fund paid for you and the credits it used. It is not tax advice. The rate a fund uses for you is under "Tax details" on your Profile.',
    );
    expect(within(section()).getByRole("link", { name: "Profile" })).toHaveAttribute("href", "/profile");
    expect(headings(2)[headings(2).indexOf(title) + 1]).toBe("Activity");
    expect(sent().filter((call) => call.includes("/fund-tax"))).toEqual([summariesRead]);
  });

  it("shows the blocks of the latest tax year, one per fund, and those of the year that is chosen", async () => {
    await open([soFar, taxSummary(), south]);

    expect(within(section()).getByLabelText("Tax year")).toHaveTextContent(year2029);
    expect(headings(3, section())).toEqual(["North Balanced Fund (NBF)"]);
    expect(block()).toHaveTextContent("J8N3R5TWD-2029");

    await openSelect("Tax year");
    expect(screen.getAllByRole("option").map((option) => option.textContent)).toEqual([year2029, year2028]);
    await chooseOption("Tax year", year2028);
    expect(headings(3, section())).toEqual(["North Balanced Fund (NBF)", "South Growth Fund (SGF)"]);
    expect(block()).toHaveTextContent("J8N3R5TWD-2028");
  });

  it("names the one tax year in a line of text, with no select", async () => {
    await open([taxSummary(), south]);

    expect(within(section()).getByText(`Tax year ${year2028}`)).toBeInTheDocument();
    expect(within(section()).queryByRole("combobox")).not.toBeInTheDocument();
  });

  it("is there for an account that holds no unit now", async () => {
    await open([taxSummary()], { holdings: [] });
    expect(block()).toBeInTheDocument();
  });

  it("says that the latest 20 are read when the account has more", async () => {
    const more = "The latest 20 are read. Ask your adviser about an older tax year.";
    await open(() => Response.json({ items: [taxSummary()], page: 1, pageSize: 20, totalCount: 21 }));
    expect(within(section()).getByText(more)).toBeInTheDocument();
  });

  it("does not say so when it has read all of them", async () => {
    await open([taxSummary()]);
    expect(section()).not.toHaveTextContent("The latest 20 are read.");
  });

  it.each([
    ["is empty", []],
    ["is not found", () => new Response("", { status: 404 })],
    ["fails", () => new Response("", { status: 500 })],
    ["does not arrive", () => Response.error()],
  ])("is not there when the read %s", async (_case, answer) => {
    const { sent } = await open(answer);

    expect(sent()).toContain(summariesRead);
    expect(headings(2)).not.toContain(title);
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });
});

describe("the totals of a final tax year (C165)", () => {
  const statement = "The Fund Tax Statement of this tax year can be made on the Reports page. It covers all your accounts.";

  it("shows each figure of the year in NZD, the rate, the reference and where the statement is made", async () => {
    await open([taxSummary()]);

    expect(within(block()).getByText("Final")).toHaveAttribute("data-tone", "done");
    expect(figures("Total for the year")).toEqual([
      ["Taxable income", "2,915.38 NZD"],
      ["Tax before credits", "720.24 NZD"],
      ["Foreign tax credits used", "350.05 NZD"],
      ["Imputation credits used", "220.03 NZD"],
      ["Net tax paid for you", "150.16 NZD"],
      ["How the tax was taken", "By cancelling 152.4096 units and issuing 9.4721 units."],
      ["Rate at the end of the year", "28 %", "Your rate changed in the year."],
      ["Reference", "J8N3R5TWD-2028", "The same reference is on your Fund Tax Statement."],
    ]);
    expect(block()).toHaveTextContent(statement);
    expect(within(block()).getByRole("link", { name: "Reports" })).toHaveAttribute("href", "/reports");
    expect(block()).not.toHaveTextContent(/Through 20|can still change/);
  });

  it("names a loss and a credit, and shows neither with a sign", async () => {
    await open([taxSummary({ attributedIncome: -915, netTax: -132.04, rateChanged: false, rateAtYearEnd: 10.5 })]);

    const shown = figures("Total for the year");
    expect(shown[0]).toEqual(["Tax loss", "915.00 NZD"]);
    expect(shown[4]).toEqual(["Net tax credited to you", "132.04 NZD"]);
    expect(shown[6]).toEqual(["Rate at the end of the year", "10.5 %"]);
  });

  it.each([
    [470.1273, 0, "By cancelling 470.1273 units."],
    [0, 126.0594, "By issuing 126.0594 units."],
    [0, 0, "No unit was cancelled or issued."],
  ])("says how the tax was taken with %d units cancelled and %d issued", async (unitsCancelled, unitsIssued, words) => {
    await open([taxSummary({ unitsCancelled, unitsIssued })]);
    expect(figures("Total for the year")[5]).toEqual(["How the tax was taken", words]);
  });
});

describe("the totals of a tax year that is not final (C166)", () => {
  it("says through which day it counts, and that the figures can still change", async () => {
    await open([soFar]);

    expect(within(block()).getByText("Year so far")).toHaveAttribute("data-tone", "progress");
    expect(block()).toHaveTextContent(
      "Through 2028-06-30. These figures can still change until the fund has applied the tax of the last quarter of the tax year.",
    );
    expect(headings(4, block())[0]).toBe("Total so far");
    expect(figures("Total so far")[6]).toEqual(["Rate of the latest quarter", "28 %"]);
    expect(block()).not.toHaveTextContent(/Reports page|did not use|Total for the year|Rate at the end/);
  });
});
