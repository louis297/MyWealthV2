import { cleanup, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { adviceRecord, adviceWorld, assessment, assessmentId, recommendation, recordId, renderAdvice, riskProfile } from "@/test/advice";

// customer-portal-advice C121 to C123: the pages of advice write nothing, say nothing about the advice, and leave nothing
// in the browser.

const sources = import.meta.glob<string>(["./*.{ts,tsx}", "!./*.test.{ts,tsx}"], { query: "?raw", import: "default", eager: true });

const words = /\b(?:(?:un)?suitable|suitability|(?:in)?appropriate|risk ratings?|score of|valid)\b/gi;
/** goal-projections R43: words that a projection is never given. */
const foretelling = /\b(?:forecasts?|predictions?|expected return|on track)\b/gi;
const tones = /status-(?:progress|attention|done|failed)|\btone=|\bStatusBadge\b|\bErrorNotice\b|\bdestructive\b/g;
const writes = /builder\.mutation|method:|<form\b|<input\b|<textarea\b|\b(?:TextField|SelectField|CheckField)\b/g;

function found(pattern: RegExp) {
  return Object.entries(sources).flatMap(([file, text]) => [...text.matchAll(pattern)].map((match) => `${file}: ${match[0]}`));
}

const pages = [
  ["/advice", "Investing your savings"],
  [`/advice/risk-profile/${assessmentId}`, "Balanced"],
  [`/advice/records/${recordId}`, "Other advice"],
  ["/advice/fact-find/1", "Your money"],
] as const;

describe("the pages of advice (customer-portal-advice C121, C122)", () => {
  it("reads the sources, and each pattern finds what it looks for", () => {
    expect(Object.keys(sources)).toEqual(expect.arrayContaining(["./AdvicePage.tsx", "./AdviceRecordPage.tsx", "./adviceApi.ts", "./adviceLabels.ts"]));
    expect("Unsuitable, and a score of 3".match(words)).toEqual(["Unsuitable", "score of"]);
    expect('<StatusBadge tone="done" />'.match(tones)).toHaveLength(2);
    expect('builder.mutation({ method: "POST" })'.match(writes)).toHaveLength(2);
  });

  it("holds no write and no form (C121)", () => {
    expect(found(writes)).toEqual([]);
  });

  it("holds none of the words and no tone (C122)", () => {
    expect(found(words)).toEqual([]);
    expect(Object.keys(sources)).toContain("./MyProjections.tsx");
    expect(found(foretelling)).toEqual([]);
    expect(found(tones)).toEqual([]);
  });

  it.each(pages)("sends only reads of the customer's own on %s (C121)", async (path, text) => {
    const { requests } = renderAdvice(path);

    const main = (await screen.findAllByText(text))[0].closest("main") as HTMLElement;
    await vi.waitFor(() => expect(main).not.toHaveTextContent("Loading…"));
    expect(requests.filter((request) => !request.startsWith("GET /users/me"))).toEqual([]);
    expect(main.querySelector("form, input, textarea, select")).toBeNull();
    expect(main).not.toHaveTextContent(words);
  });
});

describe("what stays in the browser (customer-portal-advice C123)", () => {
  const printed: unknown[][] = [];

  beforeEach(() => {
    localStorage.clear();
    sessionStorage.clear();
    printed.length = 0;
    for (const method of ["log", "info", "warn", "error", "debug"] as const) {
      vi.spyOn(console, method).mockImplementation((...args: unknown[]) => {
        printed.push(args);
      });
    }
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("keeps nothing of a fact find, an answer or a record in storage, the address, the console or the title", async () => {
    const title = document.title;
    const world = adviceWorld({
      riskProfile: riskProfile(assessment()),
      records: [adviceRecord({ recommendations: [recommendation({ profileMatch: "NotNamed", departureReason: "It is a tenth." })] })],
    });
    for (const [path, text] of pages) {
      const { router } = renderAdvice(path, world);
      await screen.findAllByText(text);

      const kept = [
        ...[localStorage, sessionStorage].flatMap((storage) => Object.keys(storage).map((key) => `${key}=${storage.getItem(key)}`)),
        document.cookie,
        JSON.stringify(router.state.location),
        JSON.stringify(printed),
      ].join("\n");
      for (const value of ["Salary", "95000", "Retire at 65", "In 3 to 5 years", "Balanced", "twenty years", "Investing your savings", "It is a tenth."]) {
        expect(kept).not.toContain(value);
      }
      expect(document.title).toBe(title);
      cleanup();
    }
  });
});
