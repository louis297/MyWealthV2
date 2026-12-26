import { screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { renderUnits, unitCancellation, unitIssue, type UnitWorld } from "@/test/units";

/** The rows of the activity of a world, each with the label and the lines of its first cell, and its amount. */
async function activityOf(world: Partial<UnitWorld>) {
  const page = renderUnits(world);
  await page.atRest();
  const section = screen.getByRole("heading", { level: 2, name: "Activity" }).closest("section")!;
  const rows = within(section).getAllByRole("row").slice(1).map((row) => {
    const cells = within(row).getAllByRole("cell");
    return {
      label: cells[0].firstChild?.textContent,
      lines: [...cells[0].querySelectorAll("p")].map((line) => line.textContent),
      amount: cells[2].textContent,
    };
  });
  return { ...page, section, rows };
}

describe("the activity of units (customer-portal-fund-units C148, C149)", () => {
  it("says how many units were issued, at which price and of which day, with the cash of the row (C148)", async () => {
    const { rows } = await activityOf({ activity: [unitIssue()] });

    expect(rows).toEqual([
      { label: "Units issued: 9,245.5621 NBF at 1.0816", lines: ["Pricing day 2027-02-15"], amount: "-10,000.00 NZD" },
    ]);
  });

  it("says how many units were redeemed, also when the account holds none any more and when there is no cash (C149)", async () => {
    const { rows } = await activityOf({
      holdings: [],
      activity: [unitCancellation(), unitCancellation({ units: 0.5 }, { id: "t-2", cash: [] })],
    });

    expect(rows).toEqual([
      { label: "Units redeemed: 12,345.6789 NBF at 1.085", lines: ["Pricing day 2027-02-16"], amount: "13,395.06 NZD" },
      { label: "Units redeemed: 0.5000 NBF at 1.085", lines: ["Pricing day 2027-02-16"], amount: "" },
    ]);
  });
});
