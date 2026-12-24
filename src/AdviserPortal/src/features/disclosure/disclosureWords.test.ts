import { describe, expect, it } from "vitest";
import { whatTheCountMeans } from "@/features/disclosure/customerDisclosureParts";

// adviser-portal-disclosure DS31, advice-disclosure R41: no page says that a disclosure is complete, compliant, valid or in
// time, no state is drawn in a tone, and no page ticks for a person what the Customer was given.

const sources = import.meta.glob<string>(["./*.{ts,tsx}", "!./*.test.{ts,tsx}", "../advice/RecordDisclosure.tsx"], {
  query: "?raw",
  import: "default",
  eager: true,
});

const forbidden = /\b(?:(?:in)?complete|compliant|valid|in time)\b/gi;
/** A value of the server, compared and never shown. */
const serverValue = /[!=]== "(?:Complete|Incomplete)"/g;
const toned = /status-(?:progress|attention|done|failed)|\btone=|\bStatusBadge\b|\bAttentionText\b/g;
/** A box that starts ticked, or a draft that starts with something ticked. */
const ticked = /\bdefaultChecked\b|\bchecked(?:=\{true\}|(?=\s*\/?>))|\bsections: \[[^\]]|\badviser: true\b/g;

/** The words a page can show: the source without the values it compares and without the one sentence that denies a claim. */
const shown = (text: string) => text.replaceAll(serverValue, "").replaceAll(whatTheCountMeans, "");

function found(pattern: RegExp, read: (text: string) => string = (text) => text) {
  return Object.entries(sources).flatMap(([file, text]) => [...read(text).matchAll(pattern)].map((match) => `${file}: ${match[0]}`));
}

describe("the words of the disclosure pages (adviser-portal-disclosure DS31)", () => {
  it("reads the sources of the feature", () => {
    for (const file of [
      "./CustomerDisclosurePage.tsx",
      "./DisclosureLineFormPage.tsx",
      "./DisclosureLinePage.tsx",
      "./DisclosureSection.tsx",
      "./DisclosureStatementPage.tsx",
      "./AdviserStatementSection.tsx",
      "./disclosureLabels.ts",
      "../advice/RecordDisclosure.tsx",
    ]) {
      expect(Object.keys(sources)).toContain(file);
    }
  });

  it("finds a forbidden word, a tone and a tick in a source, and tells a value of the server from a word", () => {
    expect("The disclosure is Incomplete, not valid and not given in time.".match(forbidden)).toEqual(["Incomplete", "valid", "in time"]);
    expect(shown('state === "Complete" ? "Complete" : "Not all given"').match(forbidden)).toEqual(["Complete"]);
    expect('<StatusBadge status="Given" tone="done" />'.match(toned)).toEqual(["StatusBadge", "tone="]);
    expect('<input type="checkbox" checked /> <Tick checked={true} />'.match(ticked)).toHaveLength(2);
    expect('{ sections: ["Fees"], adviser: true }'.match(ticked)).toHaveLength(2);
    expect("{ sections: [], adviser: false } <Tick checked={draft.adviser} />".match(ticked)).toBeNull();
  });

  it("never says complete, incomplete, compliant, valid or in time, but to say that the count does not mean it", () => {
    expect(found(forbidden, shown)).toEqual([]);
    expect(whatTheCountMeans).toMatch(/It does not say that the customer was given it in time/);
  });

  it("draws nothing in a tone", () => {
    expect(found(toned)).toEqual([]);
  });

  it("ticks nothing for the person", () => {
    expect(found(ticked)).toEqual([]);
  });
});
