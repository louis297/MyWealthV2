import { describe, expect, it } from "vitest";

// customer-portal-look C74, "No colour in feature code": feature code names a theme token, never a colour.
// src/components/ui and src/index.css are where a token gets its value, so they are not read here.

const sources = import.meta.glob<string>(
  ["./features/**/*.{ts,tsx}", "./layouts/**/*.{ts,tsx}", "./shared/**/*.{ts,tsx}", "./components/portal.tsx"],
  { query: "?raw", import: "default", eager: true },
);

const palette =
  "slate|gray|zinc|neutral|stone|red|orange|amber|yellow|lime|green|emerald|teal|cyan|sky|blue|indigo|violet|purple|fuchsia|pink|rose";
const utility =
  "bg|text|border(?:-[xytrbls])?|ring(?:-offset)?|outline|fill|stroke|from|via|to|decoration|divide|accent|caret|shadow|placeholder";

const forbidden = [
  new RegExp(`(?<![\\w-])(?:${utility})-(?:(?:${palette})-\\d{2,3}|white|black)(?![\\w-])`, "g"),
  /#[0-9a-fA-F]{3,8}\b/g,
  /\b(?:rgba?|hsla?|oklch|oklab|lab|lch)\(/g,
];

describe("no colour in feature code (C74)", () => {
  it("reads the feature sources", () => {
    expect(Object.keys(sources).length).toBeGreaterThan(30);
    expect(Object.keys(sources)).toContain("./components/portal.tsx");
    expect(Object.keys(sources)).toContain("./layouts/ShellLayout.tsx");
  });

  it("finds no palette colour and no colour literal", () => {
    const found = Object.entries(sources).flatMap(([file, text]) =>
      forbidden.flatMap((pattern) => [...text.matchAll(pattern)].map((match) => `${file}: ${match[0]}`)),
    );
    expect(found).toEqual([]);
  });
});
