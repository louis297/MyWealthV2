import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import {
  confirmation,
  confirmationFile,
  dealt,
  instruction,
  redemption,
  renderUnits,
  unitCancellation,
  unitIssue,
  type UnitWorld,
} from "@/test/units";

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

describe("the Unit Confirmation (customer-portal-fund-units C150)", () => {
  const link = { name: "Unit confirmation" };
  /** A world whose dealt application and redemption, and their Transactions, all have the same documents. */
  const worldWith = (documents: ReturnType<typeof confirmation> | { confirmation: null }): Partial<UnitWorld> => ({
    instructions: [redemption({ ...dealt, documents }), instruction({ ...dealt, documents })],
    activity: [unitCancellation({ documents }), unitIssue({ documents })],
  });

  it("is linked on each row of the section and of the activity once it is made, and downloads the file", async () => {
    const createObjectURL = vi.fn((_blob: Blob) => "blob:document");
    Object.defineProperty(URL, "createObjectURL", { configurable: true, value: createObjectURL });
    Object.defineProperty(URL, "revokeObjectURL", { configurable: true, value: vi.fn() });
    const { section, sent } = await activityOf(worldWith(confirmation("Succeeded")));
    const instructions = screen.getByRole("table", { name: "Applications and redemptions" });

    for (const [index, part] of [section, instructions].entries()) {
      for (const row of within(part).getAllByRole("row").slice(1)) {
        expect(within(row).queryAllByRole("button", link)).toHaveLength(1);
      }
      fireEvent.click(within(part).getAllByRole("button", link)[0]);
      await waitFor(() => expect(createObjectURL).toHaveBeenCalledTimes(index + 1));
    }
    expect(sent().filter((call) => call.includes("/reports/"))).toEqual([confirmationFile, confirmationFile]);
  });

  it.each([
    ["is queued", confirmation("Queued")],
    ["is being made", confirmation("Running")],
    ["failed", confirmation("Failed")],
    ["does not exist", { confirmation: null }],
  ])("is neither linked nor named while it %s", async (_case, documents) => {
    const { section } = await activityOf(worldWith(documents));

    expect(within(section).getAllByText(/^Pricing day/)).toHaveLength(2);
    expect(screen.queryByText(/confirmation/i)).not.toBeInTheDocument();
  });
});
