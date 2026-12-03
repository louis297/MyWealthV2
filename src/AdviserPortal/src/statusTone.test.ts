import { describe, expect, it } from "vitest";

// adviser-portal-page-pass PP1: every StatusBadge of feature code passes a tone, so that no status is grey without
// anyone choosing it. The tests of a feature are not read.

const sources = import.meta.glob<string>(["./features/**/*.tsx", "!./features/**/*.test.tsx"], {
  query: "?raw",
  import: "default",
  eager: true,
});

/** The feature folders the page pass has not reached yet. Each pass removes its folders. */
const notPassedYet = [
  "accountValuation",
  "accounts",
  "adjustmentRequests",
  "advisers",
  "advisoryFees",
  "bankReconciliations",
  "corporateActions",
  "custodianReconciliations",
  "custodyMovements",
  "customers",
  "fees",
  "inKindTransfers",
  "interest",
  "ledgerCheck",
  "migrationBatches",
  "nominatedBankAccounts",
  "periodClose",
  "portfolios",
  "profile",
  "rebalances",
  "reports",
  "statementLines",
  "tradeSettlements",
  "transactions",
  "withdrawals",
];

function folderOf(file: string): string {
  return file.split("/")[2];
}

/** Each `<StatusBadge … />` of a source with no `tone` attribute, as "file:line". */
function badgesWithNoTone(file: string, text: string): string[] {
  const found: string[] = [];
  for (const match of text.matchAll(/<StatusBadge\b/g)) {
    const start = match.index;
    const end = text.indexOf("/>", start);
    const element = text.slice(start, end === -1 ? undefined : end);
    if (!/\btone=/.test(element)) {
      found.push(`${file}:${text.slice(0, start).split("\n").length}`);
    }
  }
  return found;
}

describe("every status badge passes a tone (PP1)", () => {
  it("reads the feature sources", () => {
    expect(Object.keys(sources).length).toBeGreaterThan(100);
    expect(Object.keys(sources).some((file) => file.endsWith(".test.tsx"))).toBe(false);
  });

  it("lists only folders that exist", () => {
    const folders = new Set(Object.keys(sources).map(folderOf));
    expect(notPassedYet.filter((folder) => !folders.has(folder))).toEqual([]);
  });

  it("finds no StatusBadge with no tone in a passed folder", () => {
    const found = Object.entries(sources)
      .filter(([file]) => !notPassedYet.includes(folderOf(file)))
      .flatMap(([file, text]) => badgesWithNoTone(file, text));
    expect(found).toEqual([]);
  });
});
