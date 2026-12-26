import { screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { accountId, me } from "@/test/advice";
import { dealt, instruction, redemption, renderUnits, shareHolding, type UnitWorld } from "@/test/units";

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

    expect(within(section).queryAllByText("The newest 20 are shown. Ask your adviser about an older one.")).toHaveLength(times);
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

/** The word, the tone and all the words of the status of a row, and its result. */
function outcomeOf(cells: HTMLElement[]) {
  const badge = cells[4].querySelector("[data-tone]");
  return { badge: badge?.textContent, tone: badge?.getAttribute("data-tone"), status: wordsOf(cells[4]), result: wordsOf(cells[5]) };
}

describe("an instruction that waits and one that is dealt (customer-portal-fund-units C145)", () => {
  it("shows no result while it waits, and the units, the price and the amount when it is dealt", async () => {
    const { rows } = await sectionOf({
      instructions: [
        instruction(),
        redemption(),
        instruction({ id: "d-3", ...dealt }),
        redemption({ id: "d-4", ...dealt, units: 12345.5, price: 1.085, amount: 13394.87 }),
      ],
    });

    const waits = { badge: "Waiting for its price", tone: "progress", status: "Waiting for its price", result: "" };
    const done = { badge: "Done", tone: "done", status: "Done" };
    expect(rows.map(outcomeOf)).toEqual([
      waits,
      waits,
      { ...done, result: "9,245.5621 units at 1.0816, 10,000.00 NZD" },
      { ...done, result: "12,345.5000 units at 1.0850, 13,394.87 NZD" },
    ]);
  });

  it.each([
    ["an application waits", [instruction(), instruction({ id: "d-3", ...dealt })], 1],
    ["only a redemption waits", [redemption(), instruction({ id: "d-3", ...dealt })], 0],
  ])("while %s, says where its money is only for an application", async (_case, instructions, times) => {
    const { section, table } = await sectionOf({ instructions });

    const lines = within(section).queryAllByText("The money of an application that waits stays in this account and is set aside for it.");
    expect(lines).toHaveLength(times);
    expect(lines.every((line) => table.compareDocumentPosition(line) & Node.DOCUMENT_POSITION_FOLLOWING)).toBe(true);
  });
});

describe("a dealt redemption whose money has not arrived (customer-portal-fund-units C146)", () => {
  it("says when the money can be withdrawn, and says it of nothing else", async () => {
    const { rows } = await sectionOf({
      instructions: [
        redemption({ ...dealt, settled: false }),
        redemption({ id: "d-3", ...dealt, settled: true }),
        instruction({ id: "d-4", ...dealt, settled: false }),
        redemption({ id: "d-5", settled: false }),
      ],
    });

    expect(rows.map((cells) => outcomeOf(cells).status)).toEqual([
      "Done. The money can be withdrawn once the fund has paid it.",
      "Done",
      "Done",
      "Waiting for its price",
    ]);
    expect(outcomeOf(rows[0])).toMatchObject({ tone: "done", result: "9,245.5621 units at 1.0816, 10,000.00 NZD" });
  });
});

describe("the cash of a redemption the fund has not paid yet (customer-portal-fund-units C146)", () => {
  const cash = { cashBalance: 14894.87, availableCash: 14894.87, unsettledCash: 13394.87, withdrawableCash: 1500 };

  it.each([
    ["with a redemption the fund has not paid", [redemption({ ...dealt, settled: false })], "From sales and redemptions, not settled yet"],
    ["with a redemption the fund has paid", [redemption(dealt)], "From sales, not settled yet"],
    ["with no redemption", [], "From sales, not settled yet"],
  ])("is named beside the cash from sales on an account %s", async (_account, instructions, label) => {
    const { atRest } = renderUnits({ cash, instructions });
    await atRest();

    expect(screen.getByText(/^From sales.*not settled yet$/)).toHaveTextContent(label);
  });
});

describe("a rejected and a cancelled instruction (customer-portal-fund-units C147)", () => {
  it("says why an instruction was not carried out, and that one was cancelled, with no result", async () => {
    const { rows } = await sectionOf({
      instructions: [
        instruction({ status: "Rejected", rejectedReason: "NoUnits" }),
        redemption({ status: "Rejected", rejectedReason: "NoUnits" }),
        instruction({ id: "d-3", status: "Cancelled" }),
      ],
    });

    expect(rows.map(outcomeOf)).toEqual([
      { badge: "Not carried out", tone: "failed", status: "Not carried out The amount was too small for one unit.", result: "" },
      { badge: "Not carried out", tone: "failed", status: "Not carried out The account held no units.", result: "" },
      { badge: "Cancelled", tone: "neutral", status: "Cancelled", result: "" },
    ]);
  });

  it("shows no name of a person and no memo, whatever the server sends", async () => {
    const people = { enteredBy: { id: "p-1", name: "Avery Adviser" }, cancelledBy: { id: "p-1", name: "Avery Adviser" }, memo: "Agreed by phone" };
    const { section } = await sectionOf({
      instructions: [{ ...instruction({ status: "Cancelled" }), ...people }, { ...redemption({ status: "Rejected", rejectedReason: "NoUnits" }), ...people }],
    });

    for (const text of ["Avery Adviser", "Agreed by phone", me.name]) {
      expect(section).not.toHaveTextContent(text);
    }
  });
});

describe("the table of applications and redemptions in a window of 1,280 px (customer-portal-fund-units C144)", () => {
  it("wraps its long texts, so that the result stays in view", async () => {
    const { section } = await sectionOf({
      instructions: [redemption({ ...dealt, settled: false }), instruction({ status: "Rejected", rejectedReason: "NoUnits" })],
    });

    const long = [
      within(section).getAllByText("North Balanced Fund (NBF)")[0],
      within(section).getByText("The money can be withdrawn once the fund has paid it."),
      within(section).getByText("The amount was too small for one unit."),
      within(section).getByText("9,245.5621 units at 1.0816, 10,000.00 NZD"),
    ];
    for (const text of long) {
      expect(text.closest(".whitespace-normal")).toBeInTheDocument();
    }
  });
});
