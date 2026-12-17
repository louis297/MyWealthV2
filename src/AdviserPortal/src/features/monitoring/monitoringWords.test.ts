import { describe, expect, it } from "vitest";

// adviser-portal-account-monitoring AM14: no page says that an alert is a finding, that a Customer did something
// "unusual" or "suspicious", or that a closing "cleared" anyone (R7, R24, R29; roadmap P9). "Suspicion record" is the
// name of the record, and "suspects" is said only as what a closing does not say.

const sources = import.meta.glob<string>(["./*.{ts,tsx}", "!./*.test.{ts,tsx}"], {
  query: "?raw",
  import: "default",
  eager: true,
});

describe("the words of the pages of account monitoring (AM14)", () => {
  it("reads the sources of the feature", () => {
    expect(Object.keys(sources)).toContain("./AlertPage.tsx");
    expect(Object.keys(sources)).toContain("./SuspicionRecordPage.tsx");
  });

  it("never says unusual, suspicious activity, cleared, flagged or finding", () => {
    const found = Object.entries(sources).flatMap(([file, text]) =>
      [...text.matchAll(/\b(?:unusual|suspicious|cleared|flagged|findings?)\b/gi)].map(
        (match) => `${file}: …${text.slice(Math.max(0, match.index - 20), match.index + 30)}…`,
      ),
    );
    expect(found).toEqual([]);
  });

  it("says over the list of alerts that an alert stops nothing, and over Decide that the platform sends no report", () => {
    const text = Object.values(sources).join("\n");
    expect(text).toContain("It does not say that anything is wrong, and it stops nothing.");
    expect(text).toContain("The platform sends no report and holds no copy of one.");
    expect(text).toContain("The platform reports nothing to anyone");
  });
});
