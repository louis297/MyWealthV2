import { screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { dealingFund, fundId, renderUnits, shareHolding, unitHolding } from "@/test/units";

const fundsRead = "GET /dealing-funds?pageSize=100";

/** The first cell of the row of a holding: its symbol, then its lines. */
function symbolCell(symbol: string) {
  const cell = screen.getAllByRole("cell").find((item) => item.firstChild?.textContent === symbol)!;
  return { symbol: cell.firstChild?.textContent, lines: [...cell.querySelectorAll("p")].map((line) => line.textContent) };
}

describe("a holding of units (customer-portal-fund-units C140, C141)", () => {
  it("names the fund and gives its last published price with its currency and its day, under the symbol (C140)", async () => {
    const { sent, atRest } = renderUnits({
      holdings: [shareHolding, unitHolding],
      funds: [dealingFund({ managedFundId: "f-other", instrumentId: "i-other", name: "South Growth Fund" }), dealingFund()],
    });

    await atRest();
    expect(symbolCell("NBF")).toEqual({
      symbol: "NBF",
      lines: ["Units of North Balanced Fund", "Unit price 1.0850 NZD for 2027-02-16"],
    });
    // A holding whose Instrument is in no entry is drawn as today, and a fund that the account does not hold is not named.
    expect(symbolCell("VTI").lines).toEqual([]);
    expect(screen.queryByText(/South Growth Fund/)).not.toBeInTheDocument();
    expect(sent().filter((call) => call.includes("/dealing-funds"))).toEqual([fundsRead]);
  });

  it("says that no unit price is published yet, and gives no figure (C141)", async () => {
    const { atRest } = renderUnits({ funds: [dealingFund({ lastPrice: null })] });

    await atRest();
    const { lines } = symbolCell("NBF");
    expect(lines).toEqual(["Units of North Balanced Fund", "No unit price is published yet."]);
    expect(lines.join()).not.toMatch(/\d/);
  });

  it.each([
    ["an account held elsewhere", { account: { custodyMode: "External" } }],
    ["an account with no holding", { holdings: [] }],
  ])("does not ask for the funds on %s", async (_case, world) => {
    const { sent, atRest } = renderUnits(world);

    await atRest();
    expect(screen.queryByText(/Units of/)).not.toBeInTheDocument();
    expect(sent()).not.toContain(fundsRead);
  });
});

describe("the units set aside for a redemption that waits (customer-portal-fund-units C142)", () => {
  const setAside = /set aside/;

  it("shows them on the row of their fund, with at least 4 decimals", async () => {
    const { atRest } = renderUnits({
      holdings: [unitHolding, { ...unitHolding, id: "h-2", instrumentId: "i-2", symbol: "SGF" }],
      funds: [dealingFund(), dealingFund({ managedFundId: "f-2", instrumentId: "i-2", symbol: "SGF", name: "South Growth Fund" })],
      account: { reservedUnits: [{ managedFundId: "f-2", symbol: "SGF", units: 12345.5 }] },
    });

    await atRest();
    expect(symbolCell("SGF").lines).toContain("12,345.5000 units are set aside for a redemption that waits.");
    expect(symbolCell("NBF").lines).toHaveLength(2);
    expect(screen.getAllByText(setAside)).toHaveLength(1);
  });

  it.each([
    ["none are set aside", { reservedUnits: [] }],
    ["the entry of the fund is 0", { reservedUnits: [{ managedFundId: fundId, symbol: "NBF", units: 0 }] }],
  ])("shows no line while %s", async (_case, account) => {
    const { atRest } = renderUnits({ account });

    await atRest();
    expect(screen.getByText("Units of North Balanced Fund")).toBeInTheDocument();
    expect(screen.queryByText(setAside)).not.toBeInTheDocument();
  });
});

describe("the lines of a holding of units in a narrow window (customer-portal-fund-units C140, C142)", () => {
  it("wrap, so that the quantity stays in view", async () => {
    const { atRest } = renderUnits({ account: { reservedUnits: [{ managedFundId: fundId, symbol: "NBF", units: 5000 }] } });

    await atRest();
    const cell = screen.getByText("Units of North Balanced Fund").closest("td")!;
    const lines = [...cell.querySelectorAll("p")];
    expect(lines).toHaveLength(3);
    for (const line of lines) {
      expect(line).toHaveClass("whitespace-normal");
    }
  });

  it("keep the day of the price in one piece", async () => {
    const { atRest } = renderUnits();

    await atRest();
    expect(symbolCell("NBF").lines).toContain("Unit price 1.0850 NZD for 2027-02-16");
    expect(screen.queryByText("2027-02-16")).toHaveClass("whitespace-nowrap");
  });
});

describe("the sentence under the table of holdings (customer-portal-fund-units C143)", () => {
  const sentence =
    "The price of a day is worked out two days after it. Units are issued and redeemed by the fund, through your adviser.";

  it("says when a price is known and who issues units, once, when the account holds units", async () => {
    const { atRest } = renderUnits({ holdings: [shareHolding, unitHolding] });

    await atRest();
    const line = screen.getByText(sentence);
    const table = screen.getByText("Units of North Balanced Fund").closest("table")!;
    expect(table.compareDocumentPosition(line) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(line.closest("section")).toBe(table.closest("section"));
  });

  it("is not there on an account with no unit", async () => {
    const { atRest } = renderUnits({ holdings: [shareHolding] });

    await atRest();
    expect(screen.getByText("VTI")).toBeInTheDocument();
    expect(screen.queryByText(/worked out two days/)).not.toBeInTheDocument();
  });
});
