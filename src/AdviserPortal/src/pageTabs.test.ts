import { describe, expect, it } from "vitest";

// adviser-portal-page-structure PS2: one shared component draws the page tabs, PageTabs of the shared page
// components. Feature code draws no tab row of its own: it imports no tabs of the ui kit, uses no NavLink, draws no
// navigation element and no tab role. The tests of a feature are not read.

const sources = import.meta.glob<string>(["./features/**/*.tsx", "!./features/**/*.test.tsx"], {
  query: "?raw",
  import: "default",
  eager: true,
});

/** What draws a tab row or a navigation: the tabs of the ui kit, a NavLink, a nav element, a tab role. */
const tabRow = /@\/components\/ui\/tabs|\bNavLink\b|<nav\b|role=["']tab(?:list)?["']/g;

function lineOf(text: string, index: number): number {
  return text.slice(0, index).split("\n").length;
}

/** Each place of a source that draws a tab row of its own, as "file:line". */
function tabRowsDrawn(file: string, text: string): string[] {
  return [...new Set([...text.matchAll(tabRow)].map((match) => `${file}:${lineOf(text, match.index)}`))];
}

describe("feature code draws no tab row of its own (PS2)", () => {
  it("reads the feature sources", () => {
    expect(Object.keys(sources).length).toBeGreaterThan(100);
    expect(Object.keys(sources).some((file) => file.endsWith(".test.tsx"))).toBe(false);
  });

  it("finds a tab row drawn in a source", () => {
    const text = [
      'import { Tabs, TabsList } from "@/components/ui/tabs";',
      '<nav aria-label="Kinds">',
      '<NavLink to="/a" end>A</NavLink>',
      '<div role="tablist">',
      '<PageTabs label="Kinds" tabs={tabs} />',
      '<Link to="/a">A</Link>',
    ].join("\n");
    expect(tabRowsDrawn("x.tsx", text)).toEqual(["x.tsx:1", "x.tsx:2", "x.tsx:3", "x.tsx:4"]);
  });

  it("finds no tab row in feature code", () => {
    const found = Object.entries(sources).flatMap(([file, text]) => tabRowsDrawn(file, text));
    expect(found).toEqual([]);
  });
});
