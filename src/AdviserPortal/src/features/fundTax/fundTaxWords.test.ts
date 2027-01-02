import { describe, expect, it } from "vitest";

// adviser-portal-fund-income FI32: what the pages of the tax of a fund say, read from their sources without their comments. FU31 keeps
// the word "PIE" out of the pages of the fund itself (features/managedFunds/managedFundWords.test.ts).

const withoutComments = (files: Record<string, string>) =>
  Object.entries(files).map(([file, text]) => [
    file, text.replace(/\/\*[\s\S]*?\*\//g, "").replace(/^\s*\/\/.*$/gm, "").replace(/\s+/g, " "),
  ]);
const sources = withoutComments(
  import.meta.glob<string>(["./*.{ts,tsx}", "!./*.test.{ts,tsx}"], { query: "?raw", import: "default", eager: true }),
);
// adviser-portal-fund-tax FT39: and what the tax of a fund adds to the page of an account and of a customer.
const elsewhere = withoutComments(
  import.meta.glob<string>(["../accounts/FundTaxOfAccount.tsx", "../accounts/AccountFundTax.tsx", "../interest/InvestorRateSection.tsx"], {
    query: "?raw", import: "default", eager: true,
  }),
);
// The names of Inland Revenue's layout hold "PIE" (FI32) and "PIR" (FT39) and stand in one source, which holds nothing else that a page says
// (adviser-portal-fund-tax-statements, point 5).
const layout = "./inlandRevenuePositions.ts";
const ownWords = sources.filter(([file]) => file !== layout);
// FT39: the form "Record the payment" nets the amounts that a person chose, and sets them against the line. Its sums stand in one source.
const sums = "./fundTaxPaymentSums.ts";
const found = (pattern: RegExp, files = sources) => files.flatMap(([file, text]) => [...text.matchAll(pattern)].map((match) => `${file}: ${match[0]}`));

describe("the pages of the tax of a fund (adviser-portal-fund-income FI32)", () => {
  it("reads the sources of the feature", () => {
    expect(sources.map(([file]) => file)).toEqual(
      expect.arrayContaining([
        "./FundTaxListPage.tsx", "./FundTaxPage.tsx", "./FundTaxOverviewTab.tsx", "./TaxSettingsGrid.tsx", "./FundTaxSettingsFormPage.tsx",
        "./FundIncomeTab.tsx", "./FundIncomePage.tsx", "./FundIncomeLines.tsx", "./fundTaxText.ts", layout,
      ]),
    );
  });

  it("works out no amount: every figure is a field of a read", () => {
    const figure =
      "(?:assessableIncome|deductions|taxableAmount|notIncomeAmount|imputationCredits?|foreignTax(?:Credits)?|sourceAmount|grossAmount|openingValue|amount|quantity|fairDividendRate|rate|incompleteLines|daysInTaxYear)";
    expect(found(new RegExp(`\\.${figure}\\)?\\s+[-+*/]\\s+[\\w(]`, "g"))).toEqual([]);
    expect(found(new RegExp(`[\\w)]\\s+[-+*/]\\s+\\(?(?:\\w+\\.)+${figure}\\b`, "g"))).toEqual([]);
    expect(found(/Math\.\w+|\.toFixed\(|\.reduce\(|\bsumAmounts\b/g, sources.filter(([file]) => file !== sums))).toEqual([]);
  });

  it("says multi-rate PIE as what the firm states, in the grid, the form and the sentences of the last PIE day, and PIE in the names of Inland Revenue's layout only", () => {
    const stated = [
      "Your firm states that the fund is a multi-rate PIE from", "Whether the fund is a multi-rate PIE is your firm's to settle with its tax adviser",
      // The dialog of a file names the specification that the file follows (adviser-portal-fund-tax-statements TS11).
      "in the layout of Inland Revenue&apos;s file upload specification for a PIE, version 1.4 of February 2026.",
      // The last PIE day, where the tax pages show it themselves (adviser-portal-fund-limits FL31).
      "Your firm states this fund as a multi-rate PIE through ${fund.multiRatePieTo}. No income is worked out for a later day.",
      "Last PIE day ${fund.multiRatePieTo}.", "The last PIE day goes with them.",
    ];
    for (const sentence of stated) {
      expect(sources.filter(([, text]) => text.includes(sentence))).toHaveLength(1);
    }
    const left = ownWords.flatMap(([file, text]) =>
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

describe("the pages of the tax of the unit holders (adviser-portal-fund-tax FT39)", () => {
  const all = [...sources, ...elsewhere];

  it("reads the sources of the cut", () => {
    expect(all.map(([file]) => file)).toEqual(
      expect.arrayContaining([
        "./FundAttributionsTab.tsx", "./FundAttributionPage.tsx", "./FundTaxQuartersTab.tsx", "./FundTaxQuarterPage.tsx", "./FundTaxLines.tsx",
        "./FundTaxLineWorking.tsx", "./RecordFundTaxPaymentPage.tsx", "./UnitHolderTaxTab.tsx", "./FundTaxTransactionBlocks.tsx",
        "../accounts/FundTaxOfAccount.tsx", "../accounts/AccountFundTax.tsx", "../interest/InvestorRateSection.tsx",
      ]),
    );
  });

  it("works out no figure: every one is a field of a read", () => {
    const figure =
      "(?:(?:una|a)ttributedAmount|taxableAmount|imputationCredits?(?:Used)?|foreignTaxCredits?(?:BroughtForward|Used|CarriedForward|Forfeited)?|netTax|tax|taxPayable|(?:applied)?ratePercent|price|heldBefore|units|unitsOnIssue|unitsCancelled|unitsIssued|amount|lineCount|openFundTaxQuarters|totalCount)";
    expect(found(new RegExp(`\\.${figure}\\)?\\s+[-+*/]\\s+[\\w(]`, "gi"), all)).toEqual([]);
    expect(found(new RegExp(`[\\w)]\\s+[-+*/]\\s+\\(?(?:\\w+\\.)+${figure}\\b`, "gi"), all)).toEqual([]);
    expect(found(/Math\.\w+|\.toFixed\(|\.reduce\(|\bsumAmounts\b|new Date\(|toLocale\w*\(/g, all.filter(([file]) => file !== sums))).toEqual([]);
  });

  it("says investor rate and no word for the rate of the law but in the names of Inland Revenue's layout, and calls nothing late", () => {
    expect(found(/\bPIR\b/gi, all.filter(([file]) => file !== layout))).toEqual([]);
    expect(found(/\b(?:prescribed|payment due|overdue|late)\b/gi, all)).toEqual([]);
  });

  it("says of no rate and of no tax that it is right", () => {
    expect(found(/\b(?:rate|tax|credit|amount|figure)s? (?:is|are|was|were) (?:right|correct|accurate|verified|checked)\b/gi, all)).toEqual([]);
    expect(found(/\b(?:registered|licen[sc]ed|compliant|complies|by law)\b/gi, elsewhere)).toEqual([]);
  });
});
