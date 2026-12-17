import { screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { admin, approved, customerId, renderDueDiligence, reviewRead, world } from "@/test/dueDiligence";
import { stubBrowser } from "@/test/fees";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

// adviser-portal-due-diligence-review RV14, due-diligence-review R9 and R28, roadmap P9: a reason says that a fact
// changed or that a day came. No page calls a reason a finding, says that a Customer failed or passed a review, or that
// anything about them is amiss; the one sentence that names it says that a reason does not.

const sources = import.meta.glob<string>(
  [
    "./*.{ts,tsx}",
    "!./*.test.{ts,tsx}",
    "../dueDiligence/DueDiligenceTab.tsx",
    "../dueDiligence/DecisionCard.tsx",
    "../dueDiligence/SubmissionPage.tsx",
    "../customers/CustomersListPage.tsx",
  ],
  { query: "?raw", import: "default", eager: true },
);

/** The one sentence that may name it, because it says that a reason does not. */
const allowed = "does not say that anything is wrong";

describe("the words of the review pages (adviser-portal-due-diligence-review RV14)", () => {
  it("reads the sources of the feature and of the pages it changes", () => {
    expect(Object.keys(sources).length).toBeGreaterThan(6);
    expect(Object.keys(sources)).toContain("./ReviewPage.tsx");
    expect(Object.keys(sources)).toContain("./reviewLabels.ts");
  });

  it("never calls a reason a finding, and never says that a Customer failed or passed, or that something is wrong", () => {
    const found = Object.entries(sources).flatMap(([file, text]) =>
      [
        ...text
          .replaceAll(allowed, "")
          .matchAll(/\b(?:findings?|fail(?:s|ed)?|pass(?:es|ed)?|wrong|suspicious|non-?compliant|red flags?)\b/gi),
      ].map((match) => `${file}: ${match[0]}`),
    );
    expect(found).toEqual([]);
  });
});

describe("the sentence that being due stops nothing (RV14)", () => {
  beforeEach(() => {
    stubBrowser(`/customers/${customerId}/due-diligence/review`);
  });

  it("is on the Review page of a record that is due", async () => {
    renderDueDiligence(admin(), `/customers/${customerId}/due-diligence/review`, world({ record: approved(), review: reviewRead() }));

    expect(
      await screen.findByText(
        "The platform checks every approved record once a day. A reason says that a fact changed or that a day came. It does not say that anything is wrong, and it stops nothing.",
      ),
    ).toBeInTheDocument();
  });
});
