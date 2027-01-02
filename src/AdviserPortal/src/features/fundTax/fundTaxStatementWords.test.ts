import { describe, expect, it } from "vitest";

// adviser-portal-fund-tax-statements TS40: what the pages of this cut say and work out, read from their sources without their comments.
// fundTaxWords.test.ts holds the words of every page of the tax of a fund (FI32, FT39).

const sources = Object.entries(
  import.meta.glob<string>(
    [
      "./*.{ts,tsx}", "!./*.test.{ts,tsx}", "../interest/CustomerIrdNumber.tsx", "../interest/TaxDetailsSection.tsx", "../accounts/AccountFundTax.tsx",
      "../reports/FundTax*.tsx", "!../reports/*.test.tsx",
    ],
    { query: "?raw", import: "default", eager: true },
  ),
).map(([file, text]) => [file, text.replace(/\/\*[\s\S]*?\*\//g, "").replace(/^\s*\/\/.*$/gm, "").replace(/\s+/g, " ")]);
// The form "Record the payment" is of another cut, and fundTaxWords.test.ts reads its sums (FT39).
const sums = "./fundTaxPaymentSums.ts";
const found = (pattern: RegExp) => sources.flatMap(([file, text]) => [...text.matchAll(pattern)].map((match) => `${file}: ${match[0]}`));

describe("the pages of the tax year of a fund (adviser-portal-fund-tax-statements TS40)", () => {
  it("reads the sources of the cut", () => {
    expect(sources.map(([file]) => file)).toEqual(
      expect.arrayContaining([
        "./FundTaxYearsTab.tsx", "./FundTaxYearPage.tsx", "./FundTaxYearUnitHolders.tsx", "./CertificateDialog.tsx", "./InlandRevenueFilesList.tsx",
        "./MakeInlandRevenueFile.tsx", "./QuarterReturnFigures.tsx", "./PositionsTable.tsx", "./inlandRevenuePositions.ts", "./ExitNotice.tsx", "./FundIrdNumber.tsx",
        "./CustomerFundTaxYear.tsx", "./AccountFundTaxSummaries.tsx", "../interest/CustomerIrdNumber.tsx", "../interest/TaxDetailsSection.tsx",
        "../accounts/AccountFundTax.tsx", "../reports/FundTaxStatementGenerate.tsx", "../reports/FundTaxStatementBatchGenerate.tsx", "../reports/FundTaxReturnGenerate.tsx",
      ]),
    );
  });

  it("work out no figure: every one is a field of a read", () => {
    const figure = [
      "certificateCount", "holdersWithoutIrdNumber", "totalIncome", "taxPaid", "totalTaxCreditsUsed", "attributedIncome", "netTax", "creditsAttributed", "grossTax",
      "zeroRated\\w+", "exitedInvestorsTaxPayment", "exitPayment", "\\w*[cC]reditsUsed", "\\w*[cC]reditsNotUsed", "units\\w+", "rateAtYearEnd", "ratePercent",
      "totalInvestmentAssetValue", "grossIncome", "deductibleExpenses", "netIncome", "combinedIncome", "taxable(?:Income|Loss)", "incomeNotAttributed",
      "unattributedAmount", "incomeOfExitedInvestors", "total(?:Income|Loss)ToAttribute", "income", "loss", "taxLiability", "netTaxLiability", "\\w+TaxCredit",
      "imputationCredit", "taxPayable", "lines", "investorNumbersMissing",
    ].join("|");
    expect(found(new RegExp(`\\.(?:${figure})\\)?\\s+[-+*/]\\s+[\\w(]`, "g"))).toEqual([]);
    expect(found(new RegExp(`[\\w)]\\s+[-+*/]\\s+\\(?(?:\\w+\\??\\.)+(?:${figure})\\b`, "g"))).toEqual([]);
    expect(found(/Math\.\w+|\.toFixed\(|\.reduce\(|\bsumAmounts\b|new Date\(|toLocale\w*\(/g).filter((place) => !place.startsWith(sums))).toEqual([]);
  });

  it("say of no file that it was filed, but that the platform does not know it", () => {
    expect(found(/[^.>`"]*\b(?:filed|lodged|submitted)\b[^.]*\./gi).map((match) => match.replace(/: +/, ": ")).sort()).toEqual([
      "./InlandRevenueFilesList.tsx: It does not say that the file was filed.",
      "./MakeInlandRevenueFile.tsx: The record does not say that it was filed.",
    ]);
  });

  it("claim nothing for a file, a fund or a document", () => {
    expect(found(/\bcompliant\b|\bis a PIE\b|\binvestor statement/gi)).toEqual([]);
  });
});
