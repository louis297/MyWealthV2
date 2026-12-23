import { describe, expect, it } from "vitest";

// adviser-portal-advice AV17, roadmap P6: no page of the tab Advice says that advice, a portfolio or a profile is right
// for a Customer or that a questionnaire measures anything, and no part, departure or mark is drawn in a tone.
// adviser-portal-advice-records AR24: the same for the advice records and the Assign control, with one tone: what a
// record in preparation still needs, which a person can finish (page pass "Tones").

const sources = import.meta.glob<string>(["./*.{ts,tsx}", "!./*.test.{ts,tsx}", "../portfolios/AssignmentAdvice.tsx", "../adviceReview/*.{ts,tsx}", "!../adviceReview/*.test.{ts,tsx}"], {
  query: "?raw",
  import: "default",
  eager: true,
});

const forbidden = /\b(?:(?:un)?suitable|suitability|(?:in)?appropriate|compliant|recommended for|valid|risk ratings?)\b/gi;
/** goal-projections R43: words that a projection is never given. */
const foretelling = /\b(?:forecasts?|predictions?|expected return|on track)\b/gi;
/** A choice or an order of anything by the profiles a portfolio is stated for. */
const byProfile = /\.(?:filter|sort|toSorted|find|some)\([^\n]*suitedProfiles|suitedProfiles[^\n;]*\.(?:filter|sort|toSorted|find|some|includes)\(/g;
const toned = /status-(?:progress|attention|done|failed)|tone=["{]+(?!neutral)|\bAttentionText\b/g;

function found(pattern: RegExp) {
  return Object.entries(sources).flatMap(([file, text]) => [...text.matchAll(pattern)].map((match) => `${file}: ${match[0]}`));
}

describe("the words of the tab Advice (adviser-portal-advice AV17)", () => {
  it("reads the sources of the feature", () => {
    expect(Object.keys(sources).length).toBeGreaterThan(8);
    for (const file of ["./AssessmentFormPage.tsx", "./AdviceRecordFormPage.tsx", "../portfolios/AssignmentAdvice.tsx", "../adviceReview/adviceReviewLabels.ts"]) {
      expect(Object.keys(sources)).toContain(file);
    }
  });

  it("finds a forbidden word and a tone in a source", () => {
    expect("This portfolio is Suitable, and the profile valid.".match(forbidden)).toEqual(["Suitable", "valid"]);
    expect("Unsuitable, or recommended for you".match(forbidden)).toEqual(["Unsuitable", "recommended for"]);
    expect("items.filter((item) => item.suitedProfiles.length > 0)".match(byProfile)).toHaveLength(1);
    expect('<StatusBadge tone="attention" /><p className="text-status-attention-foreground">'.match(toned)).toHaveLength(2);
    expect('<StatusBadge tone="neutral" />'.match(toned)).toBeNull();
  });

  it("never says suitable, appropriate, compliant, recommended for, valid or risk rating", () => {
    expect(found(forbidden)).toEqual([]);
  });

  it("calls a projection a projection or an estimate, never a forecast or an expected return (goal-projections R43)", () => {
    expect(Object.keys(sources)).toContain("./GoalProjections.tsx");
    expect(found(foretelling)).toEqual([]);
  });

  it("draws nothing in a tone of attention or of success but what a record still needs", () => {
    // advice-review §9: a Customer who is due and an open reason wait for a person of the firm, so they have a tone too.
    const mayBeToned = ["./AdviceRecordPage.tsx: ", "../adviceReview/"];
    expect(found(toned).filter((match) => !mayBeToned.some((start) => match.startsWith(start)))).toEqual([]);
    expect(sources["./AdviceRecordPage.tsx"].match(/data-tone=/g)).toEqual(["data-tone="]);
  });

  it("chooses, filters and orders no portfolio by a risk profile (adviser-portal-advice-records AR24)", () => {
    expect(found(byProfile)).toEqual([]);
  });
});
