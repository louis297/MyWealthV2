import { screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { gridOf, quarterFigures, renderQuarter, sectionOf, tableIn } from "@/test/fundUpdates";
import { F } from "@/test/managedFunds";

const returnsOf = (overrides: Record<string, unknown>) => quarterFigures({ returns: { ...quarterFigures().returns, ...overrides } });
const year = { from: "2027-04-01", to: "2028-03-31", afterTaxPercent: 3.18 as number | null, beforeTaxPercent: 3.3 };

describe("The fund and its returns (adviser-portal-fund-update UP12)", () => {
  it("shows the values and the two first days of the fund, with the link to the valuation", async () => {
    renderQuarter();

    const fund = await sectionOf("The fund");
    expect(gridOf(fund)).toEqual([
      ["Total value of the fund", "838,687 NZD"],
      ["Net asset value", "838,687.04 NZD"],
      ["The date the fund started", "2027-02-01"],
      ["First price day", "2027-02-03Every return since the fund started runs from this day."],
    ]);
    expect(within(fund).getByRole("link", { name: "838,687.04 NZD" })).toHaveAttribute("href", `${F}/valuations/2028-03-31`);
  });

  it("marks a valuation that is not complete", async () => {
    renderQuarter(quarterFigures({ fund: { ...quarterFigures().fund, valuationComplete: false } }));

    expect(within(await sectionOf("The fund")).getByText("Incomplete")).toBeInTheDocument();
  });

  it("shows the past year in a column of its own, and no column of five years for a fund without them", async () => {
    renderQuarter();

    const returns = await sectionOf("Returns");
    expect(tableIn(returns)).toEqual([
      ["", "Past year2027-04-01 to 2028-03-31"],
      ["After fund charges and tax", "3.18%"],
      ["After fund charges, before tax", "3.30%"],
      ["Market index", "Not available"],
    ]);
    expect(within(returns).getByText("Tax is counted from 2027-12-29.")).toBeInTheDocument();
    expect(returns).not.toHaveTextContent(/Not applicable|Not worked out/);
  });

  it("shows the average of five years when the read has it", async () => {
    renderQuarter(returnsOf({ taxFrom: null, fiveYears: { from: "2023-04-01", to: "2028-03-31", afterTaxPercent: -0.5, beforeTaxPercent: 0.25 } }));

    const returns = await sectionOf("Returns");
    expect(tableIn(returns)).toEqual([
      ["", "Past year2027-04-01 to 2028-03-31", "Average a year over the past 5 years"],
      ["After fund charges and tax", "3.18%", "-0.50%"],
      ["After fund charges, before tax", "3.30%", "0.25%"],
      ["Market index", "Not available", "Not available"],
    ]);
    expect(within(returns).queryByText(/^Tax is counted from/)).not.toBeInTheDocument();
  });

  it("says that a past year is not applicable to a younger fund", async () => {
    renderQuarter(returnsOf({ pastYear: null }));

    const returns = await sectionOf("Returns");
    expect(tableIn(returns)).toEqual([
      ["", "Past year"], ["After fund charges and tax", "Not applicable"], ["After fund charges, before tax", "Not applicable"], ["Market index", "Not available"],
    ]);
    expect(within(returns).getByText("Not applicable: the fund has not existed for the whole year.")).toBeInTheDocument();
  });

  it.each([
    ["NoTaxSettings", "Not worked out: the fund has no tax settings for this period."],
    ["NotAttributed", "Not worked out yet: the income of the fund is not attributed through the end of the period."],
  ])("says why no return after tax is worked out: %s", async (afterTaxStatus, words) => {
    renderQuarter(returnsOf({ afterTaxStatus, taxFrom: null, pastYear: { ...year, afterTaxPercent: null } }));

    const returns = await sectionOf("Returns");
    expect(tableIn(returns)[1]).toEqual(["After fund charges and tax", "Not worked out"]);
    expect(within(returns).getByText(words)).toBeInTheDocument();
  });

  it.each([
    ["a year", { annualised: true, dayCount: 424 }, "424 days", "4.06% a year", "4.16% a year"],
    ["over the period", { annualised: false, dayCount: 210 }, "210 days", "4.06% over the period", "4.16% over the period"],
  ])("shows the return since the fund started, %s", async (_case, overrides, days, afterTax, beforeTax) => {
    renderQuarter(quarterFigures({ sinceStart: { firstPriceDay: "2027-02-03", afterTaxPercent: 4.06, beforeTaxPercent: 4.16, ...overrides } }));

    const since = await sectionOf("Since the fund started");
    expect(within(since).getByText(`From the first price day, 2027-02-03: ${days}`)).toBeInTheDocument();
    expect(gridOf(since)).toEqual([["After tax", afterTax], ["Before tax", beforeTax]]);
  });

  it("shows the last ten years in its place when they are what the read has", async () => {
    renderQuarter(quarterFigures({ sinceStart: null, lastTenYears: { from: "2018-04-01", to: "2028-03-31", afterTaxPercent: null, beforeTaxPercent: 5.1 } }));

    const since = await sectionOf("Since the fund started");
    expect(within(since).getByText("Average a year over the last 10 years, 2018-04-01 to 2028-03-31")).toBeInTheDocument();
    expect(gridOf(since)).toEqual([["After tax", "Not worked out"], ["Before tax", "5.10%"]]);
    expect(since).not.toHaveTextContent(/first price day/);
  });

  it("shows each year to 31 March in the order of the read, or that there is none", async () => {
    const { unmount } = renderQuarter(quarterFigures({
      yearlyReturns: [{ yearEnd: "2027-03-31", afterTaxPercent: null, beforeTaxPercent: -2 }, { yearEnd: "2028-03-31", afterTaxPercent: 3.18, beforeTaxPercent: 3.3 }],
    }));

    expect(tableIn(await sectionOf("Each year to 31 March"))).toEqual([
      ["Year to", "After tax", "Before tax"], ["2027-03-31", "Not worked out", "-2.00%"], ["2028-03-31", "3.18%", "3.30%"],
    ]);
    unmount();
    renderQuarter(quarterFigures({ yearlyReturns: [] }));
    const none = await sectionOf("Each year to 31 March");
    expect(within(none).getByText("The fund has not existed for a whole year to 31 March.")).toBeInTheDocument();
    expect(within(none).queryByRole("table")).not.toBeInTheDocument();
  });
});

describe("The fund charges (adviser-portal-fund-update UP13)", () => {
  it("shows the period, the three amounts and the five percentages", async () => {
    renderQuarter();

    const charges = await sectionOf("Fund charges");
    expect(within(charges).getByText("2027-04-01 to 2028-03-31, 366 days")).toBeInTheDocument();
    expect(gridOf(charges)).toEqual([
      ["Average net asset value", "980,000.00 NZD"], ["Management fee accrued", "9,842.17260274 NZD"], ["Expenses accrued", "7,351.00000000 NZD"],
    ]);
    expect(tableIn(charges)).toEqual([
      ["", "% of the average net asset value"],
      ["Total fund charges", "1.76%"],
      ["Total management and administration charges", "1.75%"],
      ["Manager's basic fee", "1.00%"],
      ["Other management and administration charges", "0.74%"],
      ["Total performance-based fees", "0.00%"],
    ]);
    expect(within(charges).getByText("Each percentage is rounded by itself.")).toBeInTheDocument();
    expect(charges).not.toHaveTextContent(/An estimate|Incomplete/);
  });

  it("says that they are an estimate, that the period is not complete, and that a percentage is not available", async () => {
    const none = {
      totalPercent: null, managementAndAdministrationPercent: null, managersBasicFeePercent: null, otherManagementAndAdministrationPercent: null, performanceBasedFeesPercent: null,
    };
    renderQuarter(quarterFigures({ fundCharges: { ...quarterFigures().fundCharges, estimate: true, complete: false, ...none } }));

    const charges = await sectionOf("Fund charges Incomplete");
    expect(within(charges).getByText("An estimate: the charges of this period as a rate for a year.")).toBeInTheDocument();
    expect(tableIn(charges).slice(1).map(([, percent]) => percent)).toEqual(Array.from({ length: 5 }, () => "Not available"));
    expect(screen.queryByRole("heading", { name: "Fund charges" })).not.toBeInTheDocument();
  });
});
