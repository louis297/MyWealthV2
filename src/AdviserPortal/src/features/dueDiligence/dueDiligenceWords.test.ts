import { describe, expect, it } from "vitest";

// adviser-portal-due-diligence DD28 and roadmap P9: no page says that a Customer "is verified", "is compliant",
// "passed" or "cleared" anything. "verified" is said only with who and when ("verified by"), as what a person states
// ("you verified", "they verified"), as "Not verified", as what is still to do ("has to be verified again", "has to
// be stated above and verified"), or as the column Verified; the rest are comments and the names of fields and ids.
// adviser-portal-due-diligence-reliance point 2: "Another firm verified" is the method a person records, and RL14
// checks that it is said with who stated it.

const sources = import.meta.glob<string>(["./*.{ts,tsx}", "!./*.test.{ts,tsx}"], {
  query: "?raw",
  import: "default",
  eager: true,
});

function allowed(text: string, index: number, word: string) {
  const before = text.slice(Math.max(0, index - 12), index);
  const after = text.slice(index + word.length, index + word.length + 14);
  return (
    /(?:not |you |they |who |be |above and |other firm |\.|"|-)$/i.test(before) ||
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

  // "marks no one as a beneficial owner" is the sentence of the form of a party, which says what the platform does not do.
  it("never works out a beneficial owner or says that the parties behind a Customer are complete (adviser-portal-due-diligence-entities EN21)", () => {
    const found = Object.entries(sources).flatMap(([file, text]) =>
      [
        ...text.matchAll(
          /\b(?:is|are|(?<!no one )as) (?:a |the )?beneficial owners?\b|\b(?:all|every) (?:the )?(?:parties|beneficial owners|people behind)\b(?! of)|\bparties are complete\b|\bfound everyone\b/gi,
        ),
      ].map((match) => `${file}: …${text.slice(Math.max(0, match.index - 20), match.index + 40)}…`),
    );
    expect(found).toEqual([]);
  });
});

describe("the words of the identity checks (adviser-portal-due-diligence-identity-checks IC17)", () => {
  it("never says that a provider or the platform verified a person, or that a payer or a link matches", () => {
    const found = Object.entries(sources).flatMap(([file, text]) =>
      [
        ...text.matchAll(
          /\b(?:provider|platform|source|check)s? (?:has |have |had )?verified\b|\bverified by (?:the )?(?:provider|platform|identity check)\b|\bpayer(?: name| account)? (?:is )?match(?:es|ed|ing)?\b|\blink (?:was |is )?matched\b/gi,
        ),
      ].map((match) => `${file}: …${text.slice(Math.max(0, match.index - 20), match.index + 40)}…`),
    );
    expect(found).toEqual([]);
  });

  it("puts the sentence that an open link stops nothing beside every Open of a link", () => {
    const text = sources["./VerificationLinkLines.tsx"];
    const opens = [...text.matchAll(/status="Open"/g)];
    expect(opens.length).toBeGreaterThan(0);
    for (const open of opens) {
      expect(text.slice(open.index, open.index + 200)).toContain("openLinkStopsNothing");
    }
  });
});

describe("the words of an end and of a file (adviser-portal-due-diligence-file DF11)", () => {
  it("never says delete, destroy or expires of a record, and says Records kept until", () => {
    const found = Object.entries(sources).flatMap(([file, text]) =>
      [...text.matchAll(/\b(?:deleted?|destroy(?:ed)?|expires)\b/gi)]
        // The column Expires of a document is the expiry of the document, not of a record.
        .filter((match) => !text.slice(Math.max(0, match.index - 11), match.index + match[0].length + 12).includes("<TableHead>Expires</TableHead>"))
        .filter((match) => !/\.(?:delete|destroy)\b|method: "DELETE"|DELETE"/i.test(text.slice(Math.max(0, match.index - 10), match.index + match[0].length + 2)))
        .map((match) => `${file}: …${text.slice(Math.max(0, match.index - 20), match.index + 30)}…`),
    );
    expect(found).toEqual([]);
    expect(Object.values(sources).join("\n")).toContain("Records kept until");
  });
});
