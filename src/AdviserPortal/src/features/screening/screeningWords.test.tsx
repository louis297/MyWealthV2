import { screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { admin, customerId, hit, renderDueDiligence, screeningParty, screeningRead, world } from "@/test/dueDiligence";
import { stubBrowser } from "@/test/fees";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

// adviser-portal-due-diligence-screening SC18 and roadmap P9: no page says that a Customer or a party "is" a politically
// exposed person, "is sanctioned", "is clear" or "passed"; a page says what a list returned and what a person decided.

const sources = import.meta.glob<string>(["./*.{ts,tsx}", "!./*.test.{ts,tsx}", "../dueDiligence/DecisionCard.tsx"], {
  query: "?raw",
  import: "default",
  eager: true,
});

describe("the words of the screening pages (adviser-portal-due-diligence-screening SC18)", () => {
  it("reads the sources of the feature", () => {
    expect(Object.keys(sources).length).toBeGreaterThan(5);
    expect(Object.keys(sources)).toContain("./ScreeningPage.tsx");
  });

  it("never says that someone is a politically exposed person, is sanctioned, is clear or passed", () => {
    const found = Object.entries(sources).flatMap(([file, text]) =>
      [
        ...text.matchAll(
          /\b(?:is|are|was) (?:a |an )?(?:politically exposed person|PEP|sanctioned|designated|clear|cleared|on (?:a|the) (?:sanctions )?list)\b|\bpassed\b|\bcleared\b/gi,
        ),
      ].map((match) => `${file}: ${match[0]}`),
    );
    expect(found).toEqual([]);
  });

  it("has no word for the height of a score", () => {
    const found = Object.entries(sources).flatMap(([file, text]) =>
      [...text.matchAll(/\b(?:high|low|strong|weak|likely|unlikely|close|good|poor) (?:score|match)\b|\bscore (?:is )?(?:high|low)\b/gi)].map(
        (match) => `${file}: ${match[0]}`,
      ),
    );
    expect(found).toEqual([]);
  });
});

describe("a score on the Screening page (SC18)", () => {
  beforeEach(() => {
    stubBrowser(`/customers/${customerId}/due-diligence/screening`);
  });

  it.each([0, 40, 100])("shows the score %i as the provider gave it, with no colour", async (score) => {
    renderDueDiligence(
      admin(),
      `/customers/${customerId}/due-diligence/screening`,
      world({ screening: screeningRead({ parties: [screeningParty({ hits: [hit({ score })] })] }) }),
    );

    const card = (await screen.findByText("List entry: Jordan Lee")).closest("[data-hit]") as HTMLElement;
    const line = within(card).getByText(`Score ${score} of 100, as the provider gave it.`);
    expect(line.className).not.toMatch(/status|destructive|red|green|amber|yellow|orange/);
    expect(line.closest("[data-hit]")!.className).not.toMatch(/status|destructive|red|green|amber|yellow|orange/);
  });
});
