import { cleanup, screen, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import {
  accountId,
  adviceRecord,
  adviceWorld,
  assessment,
  assessmentId,
  disclosure,
  disclosureId,
  me,
  recommendation,
  recordId,
  renderAdvice,
  riskProfile,
  section,
} from "@/test/advice";

// customer-portal-advice C121 to C123: the pages of advice write nothing, say nothing about the advice, and leave nothing
// in the browser. The same of customer-portal-disclosure C136 to C139, whose pages are here too.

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
  [`/advice/disclosures/${disclosureId}`, "Fees for advice"],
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

  it("sends eight reads in all, two of them for what the firm told the customer about itself (C121, C136)", () => {
    const reads = [...sources["./adviceApi.ts"].matchAll(/builder\.query<[^;]*?query: (?:\(\w+\)|\(\)) => [`"]([^`"]+)[`"]/g)].map((match) => match[1]);
    expect(sources["./adviceApi.ts"].match(/builder\.query/g)).toHaveLength(8);
    expect(reads.filter((read) => read.includes("disclosures"))).toEqual(["/users/me/disclosures", "/users/me/disclosures/${encodeURIComponent(id)}"]);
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

describe("what the firm told the customer about itself says no state (customer-portal-disclosure C137)", () => {
  const states = /\b(?:not given|changed|(?:in)?complete|missing|required|up to date)\b/gi;
  /** The two sentences of "Field bindings" that use the words and say no state of this customer. */
  const fixed = [
    "It was told to you and not given in writing. You can read it here, and you can ask your adviser for it in writing.",
    "The firm may have changed its information since: this page shows it as you were given it. If you were not given this, or it is not what you were told, tell your adviser or the firm.",
  ];
  const besideThem = (text: string) => fixed.reduce((rest, sentence) => rest.replace(sentence, ""), text);

  it("holds none of the words in its sources, beside the two fixed sentences", () => {
    const own = Object.entries(sources).filter(([file]) => /disclosure/i.test(file));
    expect(own.map(([file]) => file).sort()).toEqual(["./DisclosurePage.tsx", "./DisclosuresSection.tsx", "./disclosureLabels.ts"]);
    expect("Changed, incomplete, and not given".match(states)).toHaveLength(3);
    expect(own.flatMap(([file, text]) => [...besideThem(text).matchAll(states)].map((match) => `${file}: ${match[0]}`))).toEqual([]);
    expect(own.flatMap(([, text]) => fixed.filter((sentence) => text.includes(sentence)))).toEqual(fixed);
  });

  it("shows none of them on the page of a line and in the section, with everything a line can hold and with nothing", async () => {
    const spoken = disclosure({ inWriting: false, writtenOffered: false });
    const empty = disclosure({ statement: null, advisoryFeeSchedules: undefined, adviser: null, acknowledgement: null });
    for (const line of [spoken, empty]) {
      const world = adviceWorld({ disclosures: [line] });
      renderAdvice(`/advice/disclosures/${disclosureId}`, world);
      const page = (await screen.findByRole("heading", { level: 1, name: "What you were given on 2026-12-23" })).closest("main") as HTMLElement;
      expect(besideThem(page.textContent ?? "")).not.toMatch(states);
      cleanup();

      renderAdvice("/advice", world);
      const told = await section("What the firm told you about itself");
      await within(told).findByRole("link");
      expect(told).not.toHaveTextContent(states);
      cleanup();
    }
  });
});

describe("the pages that show nothing of it (customer-portal-disclosure C139)", () => {
  const netWorth = {
    asOf: "2026-12-28T02:10:00Z",
    currencies: [],
    folded: { currency: "NZD", total: 0, complete: true, currencies: [] },
    breakdowns: { byCustomer: [], byAccountType: [], byCustodyMode: [], topHoldings: [] },
  };

  it.each(["/", "/profile", `/accounts/${accountId}`, `/advice/records/${recordId}`])("asks and says nothing on %s", async (path) => {
    const { requests } = renderAdvice(path, adviceWorld(), {
      [`/users/customers/${me.id}/net-worth`]: () => new Response(JSON.stringify(netWorth), { headers: { "Content-Type": "application/json" } }),
    });

    const main = (await screen.findByRole("heading", { level: 1 })).closest("main") as HTMLElement;
    await vi.waitFor(() => expect(main).not.toHaveTextContent("Loading…"));
    expect(requests.length).toBeGreaterThan(1);
    expect(requests.filter((request) => request.includes("disclosure"))).toEqual([]);
    expect(main).not.toHaveTextContent(/told you about itself|you were given on|disclos/i);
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

  /** Of a line of customer-portal-disclosure C138: its texts, its adviser and its firm. */
  const given = ["insurance, loans", "no fee for the advice", "Disciplinary Committee", "Alex Adviser", "North Advice Limited", "2026-12-23"];

  it("keeps nothing of a fact find, an answer, a record or a line of disclosure in storage, the address, the console or the title", async () => {
    const title = document.title;
    const world = adviceWorld({
      riskProfile: riskProfile(assessment()),
      records: [adviceRecord({ recommendations: [recommendation({ profileMatch: "NotNamed", departureReason: "It is a tenth." })] })],
      disclosures: [
        disclosure({ adviser: { name: "Alex Adviser", version: 2, financialAdviser: true, reliability: "A finding of the Disciplinary Committee." } }),
      ],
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
      for (const value of ["Salary", "95000", "Retire at 65", "In 3 to 5 years", "Balanced", "twenty years", "Investing your savings", "It is a tenth.", ...given]) {
        expect(kept).not.toContain(value);
      }
      expect(document.title).toBe(title);
      cleanup();
    }
  });
});
