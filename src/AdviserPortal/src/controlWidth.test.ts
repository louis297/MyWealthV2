import { describe, expect, it } from "vitest";

// adviser-portal-control-widths CW12: feature code names no fixed width. A control has its width through `width` of
// TextField, SelectField or Field, and a Button is as wide as its content. w-full, w-fit, w-auto, min-w-* and max-w-*
// on an element that is not a Button are layout and are not read. The tests of a feature are not read.

const sources = import.meta.glob<string>(["./features/**/*.tsx", "!./features/**/*.test.tsx"], {
  query: "?raw",
  import: "default",
  eager: true,
});

/** The feature folders the passes have not reached yet. Each pass removes its folders. */
const notPassedYet: string[] = [
  "accountClosures",
  "accountValuation",
  "accounts",
  "adjustmentRequests",
  "advisers",
  "advisoryFees",
  "bankReconciliations",
  "corporateActions",
  "custodianReconciliations",
  "custodyMovements",
  "customers",
  "dashboard",
  "fees",
  "inKindTransfers",
  "interest",
  "ledgerCheck",
  "migrationBatches",
  "nominatedBankAccounts",
  "orders",
  "periodClose",
  "portfolios",
  "profile",
  "rebalances",
  "reports",
  "session",
  "statementLines",
  "tradeSettlements",
  "transactions",
  "withdrawals",
];

function folderOf(file: string): string {
  return file.split("/")[2];
}

function lineOf(text: string, index: number): number {
  return text.slice(0, index).split("\n").length;
}

/** A class that sets a fixed width: w-56, w-px, w-[14rem], with any variant before it. */
const fixedWidth = /(?<![\w-])w-(?:\d+(?:\.\d+)?|px|\[[^\]\s]+\])(?![\w-])/g;

/** A width class of any kind, or self-start. */
const buttonWidth = /(?<![\w-])(?:w-[\w.[\]-]+|self-start)(?![\w-])/;

/** The opening tag that starts at `start`: up to its first `>` outside braces and quotes. */
function openingTag(text: string, start: number): string {
  let depth = 0;
  let quote: string | null = null;
  for (let index = start; index < text.length; index++) {
    const char = text[index];
    if (quote) {
      if (char === quote) quote = null;
    } else if (char === '"' || char === "'" || char === "`") {
      quote = char;
    } else if (char === "{") {
      depth++;
    } else if (char === "}") {
      depth--;
    } else if (char === ">" && depth === 0) {
      return text.slice(start, index + 1);
    }
  }
  return text.slice(start);
}

/** Each fixed width of a source, and each Button with a width class or self-start, as "file:line". */
function widthsNamed(file: string, text: string): string[] {
  const found = new Set<string>();
  for (const match of text.matchAll(fixedWidth)) {
    found.add(`${file}:${lineOf(text, match.index)}`);
  }
  for (const match of text.matchAll(/<Button\b/g)) {
    if (buttonWidth.test(openingTag(text, match.index))) {
      found.add(`${file}:${lineOf(text, match.index)}`);
    }
  }
  return [...found];
}

describe("feature code names no fixed width (CW12)", () => {
  it("reads the feature sources", () => {
    expect(Object.keys(sources).length).toBeGreaterThan(100);
    expect(Object.keys(sources).some((file) => file.endsWith(".test.tsx"))).toBe(false);
  });

  it("lists only folders that exist", () => {
    const folders = new Set(Object.keys(sources).map(folderOf));
    expect(notPassedYet.filter((folder) => !folders.has(folder))).toEqual([]);
  });

  it("finds a fixed width and a Button with a width in a source", () => {
    const text = [
      '<div className="w-56">',
      '<span className="min-w-0 max-w-lg w-full">',
      '<TextField className="sm:w-[14rem]" />',
      '<Button type="submit" className="self-start" onClick={() => go(1 > 0)}>Save</Button>',
      '<Button className="w-fit">Pay</Button>',
      '<Button variant="outline">Cancel</Button>',
    ].join("\n");
    expect(widthsNamed("x.tsx", text)).toEqual(["x.tsx:1", "x.tsx:3", "x.tsx:4", "x.tsx:5"]);
  });

  it("finds no fixed width in a passed folder", () => {
    const found = Object.entries(sources)
      .filter(([file]) => !notPassedYet.includes(folderOf(file)))
      .flatMap(([file, text]) => widthsNamed(file, text));
    expect(found).toEqual([]);
  });
});
