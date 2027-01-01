import { describe, expect, it } from "vitest";

// customer-portal-fund-tax C176: what the pages of this cut say, read from their sources without their comments and their imports. The
// one sentence of the cut in ReportsPage.tsx, which holds the words of other reports too, is asserted in FundTaxStatementForm.test.tsx.

const sources = Object.fromEntries(
  Object.entries(
    import.meta.glob<string>(
      ["./Fund*.tsx", "./fundTaxWords.ts", "./DownloadLink.tsx", "../profile/ManagedFundsPart.tsx", "../profile/TaxDetailsSection.tsx", "../reports/NoticesPanel.tsx", "!./*.test.{ts,tsx}"],
      { query: "?raw", import: "default", eager: true },
    ),
  ).map(([file, text]) => [
    file,
    text
      .replace(/\/\*[\s\S]*?\*\//g, "")
      .replace(/^\s*\/\/.*$/gm, "")
      .replace(/^import [\s\S]*?;$/gm, "")
      .replace(/\{" "\}/g, " ")
      .replace(/\s+/g, " "),
  ]),
);

/** Every match, with the file it is in. */
const found = (pattern: RegExp) => Object.entries(sources).flatMap(([file, text]) => [...text.matchAll(pattern)].map((match) => `${file}: ${match[0].trim()}`));

const words = /[^.>"`{}]*\b(?:PIEs?|PIRs?|prescribed|portfolio investment|advice|must|should)\b[^.<"`]*\.?/gi;

describe("the words of the tax of a fund for a Customer (C176)", () => {
  it("reads the sources of the cut, and the pattern finds what it looks for", () => {
    expect(Object.keys(sources).sort()).toEqual([
      "../profile/ManagedFundsPart.tsx",
      "../profile/TaxDetailsSection.tsx",
      "../reports/NoticesPanel.tsx",
      "./DownloadLink.tsx",
      "./FundEntryLines.tsx",
      "./FundTaxQuarters.tsx",
      "./FundTaxSection.tsx",
      "./FundTaxYear.tsx",
      "./FundUpdatesSection.tsx",
      "./fundTaxWords.ts",
    ]);
    expect("A PIE. Your PIR. You must tell. You should tell. The prescribed rate. Our advice.".match(words)).toHaveLength(6);
  });

  it("holds none of the words of the law, of advice and of duty, but the sentence that it is no tax advice", () => {
    expect(found(words)).toEqual(["./FundTaxSection.tsx: It is not tax advice."]);
  });

  it("does not say that a rate is the right one, or what goes in a tax return", () => {
    expect(found(/[^.>"`]*\b(?:right|correct|appl(?:y|ies)|qualif\w+) (?:rate|to you|for you)[^.<"`]*\./gi)).toEqual([
      "../profile/ManagedFundsPart.tsx: This page does not work out which rate applies to you.",
    ]);
    expect(found(/[^.>"`]*\btax return\b[^.<"`]*\./gi)).toEqual([
      "./FundTaxYear.tsx: The Fund Tax Statement of the tax year shows them for your own tax return.",
    ]);
  });

  it("works out no figure: it only takes the sign off one whose label names it", () => {
    expect(found(/Math\.\w+|\.toFixed\(|\.reduce\(|parseFloat/g)).toEqual(["./fundTaxWords.ts: Math.abs"]);
    const figure = "attributed\\w+|grossTax|netTax|tax|\\w*[cC]redits\\w*|zeroRated\\w+|exitPayment|units\\w*|price|amount|rate\\w*|unitPrice";
    expect(found(new RegExp(`\\b(?:${figure}) [-+*/] [\\w(]`, "g"))).toEqual([]);
  });
});
