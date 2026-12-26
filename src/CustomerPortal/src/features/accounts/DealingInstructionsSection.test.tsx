import { screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { accountId } from "@/test/advice";
import { instruction, redemption, renderUnits, shareHolding, type UnitWorld } from "@/test/units";

const title = "Applications and redemptions";
const heading = () => screen.queryByRole("heading", { level: 2, name: title });

/** The words of a cell as they are read, with a space between its lines. */
function wordsOf(cell: HTMLElement) {
  const texts: string[] = [];
  const walker = document.createTreeWalker(cell, NodeFilter.SHOW_TEXT);
  while (walker.nextNode()) {
    texts.push(walker.currentNode.textContent!);
  }
  return texts.join(" ");
}

/** The section of a world, with the texts of the cells of its rows. */
async function sectionOf(world: Partial<UnitWorld>) {
  const page = renderUnits(world);
  await page.atRest();
  expect(heading()).toBeInTheDocument();
  const section = heading()!.closest("section")!;
  const table = within(section).getByRole("table", { name: title });
  const rows = within(table).getAllByRole("row").slice(1).map((row) => within(row).getAllByRole("cell"));
  const texts = rows.map((cells) => cells.map(wordsOf));
  return { ...page, section, table, rows, texts };
}

describe("the applications and redemptions of an account (customer-portal-fund-units C144)", () => {
  const sentence =
    "Your adviser enters these for you. Each gets the unit price of its pricing day, which is worked out after that day, so it is not known when the instruction is entered.";

  it("lists them newest first, as the server sends them, with what was asked for", async () => {
    const { section, table, texts, sent } = await sectionOf({
      instructions: [
        instruction(),
        redemption({ enteredAt: "2027-02-15T01:30:12Z", pricingDay: "2027-02-15" }),
        redemption({ id: "d-3", form: "Amount", requestedUnits: null, requestedAmount: 5000, enteredAt: "2027-02-12T01:00:00Z", pricingDay: "2027-02-12" }),
        redemption({ id: "d-4", form: "All", requestedUnits: null, enteredAt: "2027-02-11T01:00:00Z", pricingDay: "2027-02-11" }),
      ],
    });

    expect(within(table).getAllByRole("columnheader").map((header) => header.textContent)).toEqual([
      "Entered", "What", "Asked for", "Pricing day", "Status", "Result",
    ]);
    // The day an instruction was entered is the reader's day; the pricing day is the day the server sent.
    expect(texts.map((cells) => cells.slice(0, 4))).toEqual([
      ["2027-02-17", "Application North Balanced Fund (NBF)", "10,000.00 NZD", "2027-02-17"],
      ["2027-02-15", "Redemption North Balanced Fund (NBF)", "12,345.6789 units", "2027-02-15"],
      ["2027-02-12", "Redemption North Balanced Fund (NBF)", "5,000.00 NZD", "2027-02-12"],
      ["2027-02-11", "Redemption North Balanced Fund (NBF)", "All your units", "2027-02-11"],
    ]);
    const words = within(section).getByText(sentence);
    expect(words.compareDocumentPosition(table) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(sent().filter((call) => call.includes("/dealing-instructions"))).toEqual([
      `GET /dealing-instructions?accountId=${accountId}&pageSize=20`,
    ]);
  });

  it("stands under the holdings, also on an account that holds no unit yet", async () => {
    await sectionOf({ holdings: [shareHolding], instructions: [instruction()] });

    const titles = screen.getAllByRole("heading", { level: 2 }).map((item) => item.textContent);
    expect(titles[titles.indexOf("Holdings") + 1]).toBe(title);
  });

  it.each([
    [21, 1],
    [20, 0],
  ])("of %s, says %s times that the newest 20 are shown", async (totalCount, times) => {
    const { section } = await sectionOf({ instructions: () => Response.json({ items: [instruction()], page: 1, pageSize: 20, totalCount }) });

    expect(within(section).queryAllByText("The newest 20 are shown. Every one that was carried out is in the activity below.")).toHaveLength(times);
  });

  it("is not there on an account with none", async () => {
    const { atRest } = renderUnits();

    await atRest();
    expect(screen.getByText("Units of North Balanced Fund")).toBeInTheDocument();
    expect(heading()).not.toBeInTheDocument();
  });

  it("is neither read nor shown on an account held elsewhere", async () => {
    const { atRest, sent } = renderUnits({ account: { custodyMode: "External" }, instructions: [instruction()] });

    await atRest();
    expect(heading()).not.toBeInTheDocument();
    expect(sent().filter((call) => call.includes("/dealing-instructions"))).toEqual([]);
  });
});
