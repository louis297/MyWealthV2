import { describe, expect, it } from "vitest";

// adviser-portal-due-diligence-reliance RL14: no page says that a party "is verified by" another firm as a fact, that
// the other firm is approved, checked or supervised, or that either firm met a requirement of the law (R4, R29; roadmap
// P1, P9). A page says that a person of the firm recorded that another firm verified. No page shows a number of days
// or a deadline for verification records (R17). "not that the other firm is supervised" says what the platform does
// not check.

const reliance = import.meta.glob<string>(["./*.{ts,tsx}", "!./*.test.{ts,tsx}"], { query: "?raw", import: "default", eager: true });
const dueDiligence = import.meta.glob<string>(["../dueDiligence/*.{ts,tsx}", "!../dueDiligence/*.test.{ts,tsx}"], {
  query: "?raw",
  import: "default",
  eager: true,
});
const sources = { ...reliance, ...dueDiligence };

function around(text: string, index: number) {
  return text.slice(Math.max(0, index - 30), index + 40);
}

describe("the words of the reliance pages (adviser-portal-due-diligence-reliance RL14)", () => {
  it("reads the sources of both features", () => {
    expect(Object.keys(sources)).toContain("./RelianceArrangementPage.tsx");
    expect(Object.keys(sources)).toContain("../dueDiligence/RelianceLines.tsx");
    expect(Object.keys(sources)).toContain("../dueDiligence/RelianceReceiptForm.tsx");
  });

  it("never says that a party is verified by another firm, or that the other firm is approved, checked or supervised", () => {
    const found = Object.entries(sources).flatMap(([file, text]) => [
      ...[...text.matchAll(/\b(?:is|was|been) verified by (?:another|the other|a) firm\b/gi)].map((match) => `${file}: …${around(text, match.index)}…`),
      ...[...text.matchAll(/\b(?:another|other) firm (?:is|was|has been) (?:approved|checked|supervised|compliant)\b/gi)]
        .filter((match) => !/not that the $/i.test(text.slice(Math.max(0, match.index - 13), match.index)))
        .map((match) => `${file}: …${around(text, match.index)}…`),
      ...[...text.matchAll(/\b(?:approved|checked|supervised) (?:firm|by the platform)\b/gi)].map((match) => `${file}: …${around(text, match.index)}…`),
    ]);
    expect(found).toEqual([]);
  });

  it("says that a person of the firm recorded it, that the platform checks nothing about the other firm, and that the firm stays responsible", () => {
    const text = Object.values(sources).join("\n");
    expect(text).toContain("a person of your firm recorded that another firm verified this party. Your firm decides and rates this customer itself.");
    expect(text).toContain("The platform checks nothing about the other firm.");
    expect(text).toContain("The platform keeps what you state here and checks none of it");
    expect(text).toContain("Your firm stays responsible.");
  });

  it("shows no number of days, deadline or reminder for verification records", () => {
    const files = Object.entries(sources).filter(([file]) => /Reliance|reliance/.test(file));
    expect(files.length).toBeGreaterThan(5);
    const found = files.flatMap(([file, text]) =>
      [...text.matchAll(/\b(?:deadline|overdue|working days?|days? (?:left|ago|since|late)|due by|remind(?:er)? (?:on|in))\b/gi)].map(
        (match) => `${file}: …${around(text, match.index)}…`,
      ),
    );
    expect(found).toEqual([]);
  });
});
