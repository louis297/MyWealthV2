import { describe, expect, it } from "vitest";

// adviser-portal-fund-update UP38, UP39: what the pages of this cut say and work out, read from their sources without their comments.

const sources = Object.entries(
  import.meta.glob<string>(["./*.{ts,tsx}", "!./*.test.{ts,tsx}", "../reports/FundUpdateGenerate.tsx"], { query: "?raw", import: "default", eager: true }),
).map(([file, text]) => [file, text.replace(/\/\*[\s\S]*?\*\//g, "").replace(/^\s*\/\/.*$/gm, "").replace(/\s+/g, " ")]);
const found = (pattern: RegExp) => sources.flatMap(([file, text]) => [...text.matchAll(pattern)].map((match) => `${file}: ${match[0]}`));

describe("the pages of the fund updates (adviser-portal-fund-update UP38, UP39)", () => {
  it("reads the sources of the cut", () => {
    expect(sources.map(([file]) => file)).toEqual(
      expect.arrayContaining([
        "./FundUpdatesLandingPage.tsx", "./ReleasedFundUpdatesPage.tsx", "./FundUpdatesPage.tsx", "./QuarterEndsTab.tsx", "./QuarterEndPage.tsx", "./QuarterEndReturns.tsx",
        "./QuarterEndAssets.tsx", "./FundUpdateDocuments.tsx", "./FundUpdateRelease.tsx", "./FundReturnsTab.tsx", "./PricingErrorSentences.tsx", "./FundUpdateTextsTab.tsx",
        "./FundUpdateTextsFormPage.tsx", "./KeyPersonnelFields.tsx", "./TargetMixTab.tsx", "./TargetMixFormPage.tsx", "./MixRowsTable.tsx", "./targetMixDraft.ts",
        "./fundUpdateText.ts", "./releasedFundUpdate.ts", "./fundUpdatesApi.ts", "../reports/FundUpdateGenerate.tsx",
      ]),
    );
  });

  it("work out no figure but the width of a share bar and the sum of the targets that are typed", () => {
    const figure = [
      "\\w*[pP]ercent\\w*", "price", "publishedPrice", "correctPrice", "netAssetValue", "averageNetAssetValue", "totalValue", "total", "value", "managementFee", "expenses",
      "amount", "returnAfter\\w+", "otherCharges", "unitsAtEnd", "accruedTax", "dayCount", "days", "incompleteDays", "weeks", "months", "category", "min", "max", "deviation",
    ].join("|");
    expect(found(new RegExp(`\\b(?:${figure})!?\\)?\\s+[-+*/]\\s+[\\w(]`, "g"))).toEqual(["./QuarterEndAssets.tsx: percent / 1"]);
    expect(found(new RegExp(`[\\w)]\\s+[-+*/]\\s+\\(?(?:\\w+[!?]?\\.)*(?:${figure})\\b`, "g"))).toEqual([]);
    expect(found(/Math\.\w+|\.toFixed\(|\.reduce(?:<\w+>)?\(|\bsumAmounts\b|new Date\(|toLocale\w*\(/g)).toEqual([
      // The key of a person in the form, which is no figure.
      "./KeyPersonnelFields.tsx: Math.max",
      "./targetMixDraft.ts: .reduce<number>(",
    ]);
  });

  it("draw no pie, no risk scale and no graph", () => {
    expect(found(/ValueChart|<svg|<canvas|recharts|conic-gradient/gi)).toEqual([]);
    expect(found(/<ShareBar/g)).toEqual(["./QuarterEndAssets.tsx: <ShareBar"]);
  });

  it("claim nothing for a fund, a document or a release", () => {
    expect(found(/\bcompliant\b|\bregistered\b|\bpublicly available\b|\bPIEs?\b/gi)).toEqual([]);
  });

  it("name the Act only in the statement of the firm, and the Regulations nowhere", () => {
    expect(found(/[^.>"\s][^.>"]*\bAct\b[^.<"]*/g)).toEqual([
      './FundUpdateTextsFormPage.tsx: Statement about the Act',
      './FundUpdateTextsFormPage.tsx: Our firm states that it prepares the fund updates of this fund in accordance with the Financial Markets Conduct Act 2013',
      './FundUpdateTextsTab.tsx: Statement about the Act',
      './FundUpdateTextsTab.tsx: Your firm states that it prepares the fund updates of this fund in accordance with the Financial Markets Conduct Act 2013',
      './FundUpdateTextsTab.tsx: A document leaves the sentence about the Act out',
    ]);
    expect(found(/\bRegulations?\b|\bstatutory\b|\brequired by law\b|\bdisclose\b/gi)).toEqual([]);
  });
});
