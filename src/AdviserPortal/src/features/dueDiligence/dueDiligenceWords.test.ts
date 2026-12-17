import { describe, expect, it } from "vitest";

// adviser-portal-due-diligence DD28 and roadmap P9: no page says that a Customer "is verified", "is compliant",
// "passed" or "cleared" anything. "verified" is said only with who and when ("verified by"), as what a person states
// ("you verified", "they verified"), as "Not verified", as what is still to do ("has to be verified again", "has to
// be stated above and verified"), or as the column Verified; the rest are comments and the names of fields and ids.

const sources = import.meta.glob<string>(["./*.{ts,tsx}", "!./*.test.{ts,tsx}"], {
  query: "?raw",
  import: "default",
  eager: true,
});

function allowed(text: string, index: number, word: string) {
  const before = text.slice(Math.max(0, index - 12), index);
  const after = text.slice(index + word.length, index + word.length + 14);
  return (
    /(?:not |you |they |who |be |above and |\.|"|-)$/i.test(before) ||
    /^(?: by|On|By|\.|:|\?|,| \?\?|-)/.test(after) ||
    (before.endsWith("<TableHead>") && after.startsWith("</TableHead>"))
  );
}

describe("the words of the due diligence pages (DD28; adviser-portal-due-diligence-enhanced ED18)", () => {
  it("reads the sources of the feature", () => {
    expect(Object.keys(sources).length).toBeGreaterThan(10);
    expect(Object.keys(sources)).toContain("./DueDiligenceTab.tsx");
  });

  it("says verified only with who and when, and never compliant, passed or cleared", () => {
    const found = Object.entries(sources).flatMap(([file, text]) => [
      ...[...text.matchAll(/\bverified\b/gi)]
        .filter((match) => !allowed(text, match.index, match[0]))
        .map((match) => `${file}: …${text.slice(Math.max(0, match.index - 20), match.index + 30)}…`),
      ...[...text.matchAll(/\b(?:compliant|compliance|passed|cleared)\b/gi)].map((match) => `${file}: ${match[0]}`),
    ]);
    expect(found).toEqual([]);
  });

  it("never says that enhanced due diligence was conducted, or that a source is verified without who and when (ED18)", () => {
    const found = Object.entries(sources).flatMap(([file, text]) => [
      ...[...text.matchAll(/\bconducted\b/gi)].map((match) => `${file}: ${match[0]}`),
      ...[...text.matchAll(/\bsources? (?:of (?:wealth|funds) )?(?:is |are )?verified\b(?! by)/gi)].map(
        (match) => `${file}: ${match[0]}`,
      ),
    ]);
    expect(found).toEqual([]);
  });

  it("sends every call of its own through the BFF /api prefix", () => {
    const calls = Object.entries(sources).flatMap(([file, text]) =>
      [...text.matchAll(/fetch\(\s*([`"'])(.{0,5})/g)].map((match) => `${file}: ${match[2]}`),
    );
    expect(calls.length).toBeGreaterThan(0);
    expect(calls.filter((call) => !call.endsWith("/api$") && !call.endsWith("/api/"))).toEqual([]);
  });
});
