import { describe, expect, it } from "vitest";

// adviser-portal-fund-charges FC20: the words of the pages of the charges of a fund, read from their sources.

const sources = Object.entries(
  import.meta.glob<string>(["./*.{ts,tsx}", "!./*.test.{ts,tsx}"], { query: "?raw", import: "default", eager: true }),
);
const found = (pattern: RegExp) => sources.flatMap(([file, text]) => [...text.matchAll(pattern)].map((match) => `${file}: ${match[0]}`));

describe("the pages of the charges of a fund (adviser-portal-fund-charges FC20)", () => {
  it("reads the sources of the feature", () => {
    expect(sources.map(([file]) => file)).toEqual(
      expect.arrayContaining(["./FundChargesTab.tsx", "./FundExpensePage.tsx", "./FundChargePaymentPage.tsx", "./FundChargeAccrualsPage.tsx", "./fundChargeText.ts"]),
    );
  });

  it("claims nothing about a charge, and names no total fund charges", () => {
    expect(found(/\b(fair|fairly|reasonable|reasonably)\b/gi)).toEqual([]);
    expect(found(/total fund charges?/gi)).toEqual([]);
  });

  it("works out no amount: every figure is a field of a read", () => {
    const figure = "(?:amount|dailyAmount|accruedAmount|paidAmount|payableAmount|averageBase|base|ratePercent|days)";
    expect(found(new RegExp(`\\.${figure}\\)?\\s*(?:[-+*/]|\\?\\?)\\s*[\\w(]`, "g"))).toEqual([]);
    expect(found(new RegExp(`[\\w)]\\s*[-+*/]\\s*\\(?\\w+\\.${figure}\\b`, "g"))).toEqual([]);
    expect(found(/\bMath\.|\.toFixed\(|\.reduce\(|\bsumAmounts\b/g)).toEqual([]);
  });

  it("shows a date as the server sent it", () => {
    expect(found(/new Date\(|toLocale\w*\(|Intl\./g)).toEqual([]);
  });
});
