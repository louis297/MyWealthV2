import { describe, expect, it } from "vitest";

// adviser-portal-fund-limits FL33 to FL35: what the pages of this cut work out and say, read from their sources without their comments
// and without the names of their CSS classes.

const withoutComments = (text: string) => text.replace(/\/\*[\s\S]*?\*\//g, "").replace(/^\s*\/\/.*$/gm, "").replace(/\s+/g, " ");
const sources = Object.entries(
  import.meta.glob<string>(["./*.{ts,tsx}", "!./*.test.{ts,tsx}", "../reports/LimitBreachGenerate.tsx"], { query: "?raw", import: "default", eager: true }),
).map(([file, text]) => [file, withoutComments(text).replace(/className=(?:"[^"]*"|\{cn\([^)]*\)\})/g, "")]);
const found = (pattern: RegExp) => sources.flatMap(([file, text]) => [...text.matchAll(pattern)].map((match) => `${file}: ${match[0]}`));

describe("the pages of the limits of a fund", () => {
  it("are read here, each of them", () => {
    expect(sources.map(([file]) => file)).toEqual(
      expect.arrayContaining([
        "./FundLimitsPage.tsx", "./FundLimitsOfFundPage.tsx", "./LimitBreachesTab.tsx", "./LimitBreachPage.tsx", "./LimitBreachAssessments.tsx",
        "./LimitBreachFormPage.tsx", "./LimitBreachAssessmentFormPage.tsx", "./LimitChecksTab.tsx", "./LimitCheckPage.tsx", "./PieRequirementsTab.tsx",
        "./LastPieDaySection.tsx", "./fundLimitText.ts", "./fundLimitsApi.ts", "../reports/LimitBreachGenerate.tsx",
      ]),
    );
  });

  it("work out no figure: every measure, range, number of days and state is a field of a read (FL33)", () => {
    const figure = [
      "measured", "\\w+Measured", "min", "max", "days", "\\w*[pP]ercent\\w*", "units", "unitsOnIssue", "mixTotal", "netAssetValueOnFirstDay", "\\w+Count",
      "investorsAtFivePercent", "openLimitBreaches", "unassessedLimitBreaches", "totalCount",
    ].join("|");
    expect(found(new RegExp(`\\b(?:${figure})!?\\)?\\s+[-+*/]\\s+[\\w(]`, "g"))).toEqual([]);
    expect(found(new RegExp(`[\\w)]\\s+[-+*/]\\s+\\(?(?:\\w+[!?]?\\.)*(?:${figure})\\b`, "g"))).toEqual([]);
    expect(found(/Math\.\w+|\.toFixed\(|\.reduce(?:<\w+>)?\(|\bsumAmounts\b/g)).toEqual([]);
  });

  it("hold no number of a requirement: the 20 investors and the 20% are those of the read (FL33)", () => {
    expect(found(/(?:\bAt least|\bAt most|[<>]=?|={2,3}) ?20\b/g)).toEqual([]);
  });

  it("show no distance of a measure from its range (FL33)", () => {
    expect(found(/\b(?:percentage points?|points? (?:above|below|over|under|outside)|(?:above|below|over|under) (?:its|the) (?:range|limit|maximum|minimum)|distance)\b/gi)).toEqual([]);
  });

  it("say breach and never break, and claim nothing about the fund or the firm (FL34)", () => {
    expect(found(/\bbreaks?\b|\bbroken?\b|\bbreaking\b/gi)).toEqual([]);
    expect(found(/\bis (?:not |no longer )?a PIE\b|\bcomplies\b|\bcompl(?:y|iant)\b|\bregistered\b|\blicen[sc]ed\b/gi)).toEqual([]);
  });

  it("say of a breach that it stops nothing, and of none that it stops or holds something (FL34)", () => {
    expect(found(/\bbreach(?:es)?\b[^.]{0,60}\b(?:stops?|holds?|blocks?|prevents?|suspends?|freezes?|halts?)\b(?: \w+)?/gi).sort()).toEqual([
      "./FundLimitsPage.tsx: breach stops nothing",
      "./LimitBreachesTab.tsx: breach stops nothing",
    ]);
  });

  it("show a date as the server sent it, and say once on a page that it is a UTC date (FL35)", () => {
    expect(found(/new Date\(|toLocale\w*\(|Intl\./g)).toEqual([]);
    expect(found(/Every date on this page is a UTC date\./g).sort()).toEqual([
      "./FundLimitsOfFundPage.tsx: Every date on this page is a UTC date.",
      "./FundLimitsPage.tsx: Every date on this page is a UTC date.",
    ]);
  });
});
