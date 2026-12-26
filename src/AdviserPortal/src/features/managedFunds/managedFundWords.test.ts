import { describe, expect, it } from "vitest";

// adviser-portal-managed-funds FU31, FU32: the words of the pages of a fund, read from their sources.

const sources = Object.entries(
  import.meta.glob<string>(["./*.{ts,tsx}", "!./*.test.{ts,tsx}"], { query: "?raw", import: "default", eager: true }),
);
const found = (pattern: RegExp) => sources.flatMap(([file, text]) => [...text.matchAll(pattern)].map((match) => `${file}: ${match[0]}`));

describe("the words of the pages of a managed fund", () => {
  it("reads the sources of the feature", () => {
    expect(sources.map(([file]) => file)).toEqual(expect.arrayContaining(["./ManagedFundPage.tsx", "./UnitPricePage.tsx", "./fundText.ts"]));
  });

  it("claims nothing about the fund, and says net asset value in full (FU31)", () => {
    expect(found(/\b(registered|licen[sc]ed|compliant)\b/gi)).toEqual([]);
    expect(found(/\b(PIE|NAV)\b/g)).toEqual([]);
  });

  it("does not say funds for money (FU31)", () => {
    expect(found(/\b(available|cleared|client|insufficient|unsettled|of|transfer|receive|received|pay|paid) funds\b/gi)).toEqual([]);
  });

  it("shows a date as the server sent it, and says once on a page that it is a UTC date (FU32)", () => {
    expect(found(/new Date\(|toLocale\w*Date\w*\(|Intl\.DateTimeFormat|toLocaleString\(/g)).toEqual([]);
    expect(found(/Every date on this page is a UTC date\./g).sort()).toEqual([
      "./ManagedFundPage.tsx: Every date on this page is a UTC date.",
      "./ManagedFundsPage.tsx: Every date on this page is a UTC date.",
    ]);
  });
});
