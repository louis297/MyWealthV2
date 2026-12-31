import { describe, expect, it } from "vitest";

// adviser-portal-fund-income FI32: what the pages of the tax of a fund say, read from their sources without their comments. FU31 keeps
// the word "PIE" out of the pages of the fund itself (features/managedFunds/managedFundWords.test.ts).

const sources = Object.entries(
  import.meta.glob<string>(["./*.{ts,tsx}", "!./*.test.{ts,tsx}"], { query: "?raw", import: "default", eager: true }),
).map(([file, text]) => [file, text.replace(/\/\*[\s\S]*?\*\//g, "").replace(/^\s*\/\/.*$/gm, "").replace(/\s+/g, " ")]);
const found = (pattern: RegExp) => sources.flatMap(([file, text]) => [...text.matchAll(pattern)].map((match) => `${file}: ${match[0]}`));

describe("the pages of the tax of a fund (adviser-portal-fund-income FI32)", () => {
  it("reads the sources of the feature", () => {
    expect(sources.map(([file]) => file)).toEqual(
      expect.arrayContaining([
        "./FundTaxListPage.tsx", "./FundTaxPage.tsx", "./FundTaxOverviewTab.tsx", "./TaxSettingsGrid.tsx", "./FundTaxSettingsFormPage.tsx",
        "./FundIncomeTab.tsx", "./FundIncomePage.tsx", "./FundIncomeLines.tsx", "./fundTaxText.ts",
      ]),
    );
  });

  it("works out no amount: every figure is a field of a read", () => {
    const figure =
      "(?:assessableIncome|deductions|taxableAmount|notIncomeAmount|imputationCredits?|foreignTax(?:Credits)?|sourceAmount|grossAmount|openingValue|amount|quantity|fairDividendRate|rate|incompleteLines|daysInTaxYear)";
    expect(found(new RegExp(`\\.${figure}\\)?\\s+[-+*/]\\s+[\\w(]`, "g"))).toEqual([]);
    expect(found(new RegExp(`[\\w)]\\s+[-+*/]\\s+\\(?(?:\\w+\\.)+${figure}\\b`, "g"))).toEqual([]);
    expect(found(/Math\.\w+|\.toFixed\(|\.reduce\(|\bsumAmounts\b/g)).toEqual([]);
  });

  it("says multi-rate PIE in the label of the grid and in the sentence of the form only, as what the firm states", () => {
    const stated = ["Your firm states that the fund is a multi-rate PIE from", "Whether the fund is a multi-rate PIE is your firm's to settle with its tax adviser"];
    for (const sentence of stated) {
      expect(sources.filter(([, text]) => text.includes(sentence))).toHaveLength(1);
    }
    const left = sources.flatMap(([file, text]) =>
      [...stated.reduce((words, sentence) => words.replace(sentence, ""), text).matchAll(/.{0,40}\bPIE\b.{0,40}/gi)].map((match) => `${file}: ${match[0]}`),
    );
    expect(left).toEqual([]);
  });

  it("claims nothing about the law", () => {
    expect(found(/\b(?:registered|licen[sc]ed|compliant|complies|by law)\b/gi)).toEqual([]);
  });

  it("shows a date as the server sent it, and says once on a page that it is a UTC date", () => {
    expect(found(/new Date\(|toLocale\w*\(|Intl\./g)).toEqual([]);
    expect(found(/Every date on this page is a UTC date\./g).sort()).toEqual([
      "./FundTaxListPage.tsx: Every date on this page is a UTC date.",
      "./FundTaxPage.tsx: Every date on this page is a UTC date.",
    ]);
  });
});
