import { describe, expect, it } from "vitest";

// adviser-portal-advice AV17, roadmap P6: no page of the tab Advice says that advice, a portfolio or a profile is right
// for a Customer or that a questionnaire measures anything, and no part, departure or mark is drawn in a tone.

const sources = import.meta.glob<string>(["./*.{ts,tsx}", "!./*.test.{ts,tsx}"], {
  query: "?raw",
  import: "default",
  eager: true,
});

const forbidden = /\b(?:suitable|suitability|appropriate|valid|risk ratings?)\b/gi;
const toned = /status-(?:progress|attention|done|failed)|tone=["{]+(?!neutral)|\bAttentionText\b/g;

function found(pattern: RegExp) {
  return Object.entries(sources).flatMap(([file, text]) => [...text.matchAll(pattern)].map((match) => `${file}: ${match[0]}`));
}

describe("the words of the tab Advice (adviser-portal-advice AV17)", () => {
  it("reads the sources of the feature", () => {
    expect(Object.keys(sources).length).toBeGreaterThan(8);
    expect(Object.keys(sources)).toContain("./AssessmentFormPage.tsx");
  });

  it("finds a forbidden word and a tone in a source", () => {
    expect("This portfolio is Suitable, and the profile valid.".match(forbidden)).toEqual(["Suitable", "valid"]);
    expect('<StatusBadge tone="attention" /><p className="text-status-attention-foreground">'.match(toned)).toHaveLength(2);
    expect('<StatusBadge tone="neutral" />'.match(toned)).toBeNull();
  });

  it("never says suitable, appropriate, valid or risk rating", () => {
    expect(found(forbidden)).toEqual([]);
  });

  it("draws nothing in a tone of attention or of success but what a record still needs", () => {
    expect(found(toned).filter((match) => !match.startsWith("./AdviceRecordPage.tsx: "))).toEqual([]);
    expect(sources["./AdviceRecordPage.tsx"].match(/data-tone=/g)).toEqual(["data-tone="]);
  });
});
