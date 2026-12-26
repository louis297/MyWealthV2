import { describe, expect, it } from "vitest";

// adviser-portal-fund-dealing UD29: the words of the pages of the unit dealing, read from their sources.

const sources = Object.entries({
  ...import.meta.glob<string>(["./*.{ts,tsx}", "!./*.test.{ts,tsx}"], { query: "?raw", import: "default", eager: true }),
  ...import.meta.glob<string>(["../managedFunds/FundDealingTab.tsx", "../managedFunds/DealingSettlementPage.tsx"], {
    query: "?raw", import: "default", eager: true,
  }),
});
/** The lines of code, with no comment. */
const lines = sources.flatMap(([file, text]) =>
  text.replace(/\/\*[\s\S]*?\*\//g, "").split("\n").filter((line) => !line.trim().startsWith("//")).map((line) => `${file}: ${line.trim()}`));
const found = (pattern: RegExp) => lines.filter((line) => pattern.test(line));

describe("the words of the pages of the unit dealing (UD29)", () => {
  it("reads the sources of the feature", () => {
    expect(sources.map(([file]) => file)).toEqual(expect.arrayContaining([
      "./ApplicationFormPage.tsx", "./RedemptionFormPage.tsx", "./DealingInstructionPage.tsx", "../managedFunds/DealingSettlementPage.tsx",
    ]));
  });

  it("never says that units are ordered, bought or sold", () => {
    // Of the money of a redemption, of the holdings of the fund, and of an amount: none is about dealing in a unit.
    const allowed = [
      "The money can buy at once when it is dealt",
      "It can buy, and cannot be withdrawn.",
      "Sell holdings of the fund, then have it paid.",
      "The amount buys no unit at the price of the day.",
    ];
    expect(found(/\b(orders?|ordered|buys?|bought|sells?|sold)\b/i).filter((line) => !allowed.some((words) => line.includes(words)))).toEqual([]);
  });

  it("reads no price of a day that is not published", () => {
    expect(found(/workedOutPrice|holdReasons|useGetUnitPrice/)).toEqual([]);
    expect(found(/About \$\{/).every((line) => line.includes("at the last published price. An estimate only:"))).toBe(true);
    expect(found(/About \$\{/)).toHaveLength(2);
  });
});
