/// <reference types="node" />
import { readFileSync } from "node:fs";
import path from "node:path";
import { describe, expect, it } from "vitest";

// Vitest empties a CSS module, even with ?raw, so the file is read from disk.
const css = readFileSync(path.join(import.meta.dirname, "index.css"), "utf8");

// adviser-portal-visual-language VL1, VL2, VL9: the theme tokens of the light and the dark set.
// The test reads index.css and holds no colour value of its own: contrast is worked out from the file.

function block(selector: string): Map<string, string> {
  const escaped = selector.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");
  const match = new RegExp(`^${escaped}\\s*\\{([^}]*)\\}`, "m").exec(css);
  if (!match) {
    throw new Error(`index.css has no block ${selector}`);
  }
  const tokens = new Map<string, string>();
  for (const line of match[1].split(";")) {
    const declaration = /^\s*(--[\w-]+)\s*:\s*(.+?)\s*$/s.exec(line);
    if (declaration) {
      tokens.set(declaration[1], declaration[2]);
    }
  }
  return tokens;
}

const sets = { light: block(":root"), dark: block(".dark") };
const theme = block("@theme inline");

const existingColours = [
  "background", "foreground", "card", "card-foreground", "popover", "popover-foreground",
  "primary", "primary-foreground", "secondary", "secondary-foreground", "muted", "muted-foreground",
  "accent", "accent-foreground", "destructive", "border", "input", "ring", "chart-1",
  "sidebar", "sidebar-foreground", "sidebar-primary", "sidebar-primary-foreground",
  "sidebar-accent", "sidebar-accent-foreground", "sidebar-border", "sidebar-ring",
];

const tones = ["neutral", "progress", "attention", "done", "failed"];

const newColours = [
  ...tones.flatMap((tone) => [`status-${tone}`, `status-${tone}-foreground`]),
  "primary-subtle", "primary-subtle-foreground", "count", "count-foreground",
];

const hex = /^#[0-9A-F]{6}$/;

function luminance(value: string) {
  const [r, g, b] = [1, 3, 5]
    .map((start) => parseInt(value.slice(start, start + 2), 16) / 255)
    .map((channel) => (channel <= 0.03928 ? channel / 12.92 : ((channel + 0.055) / 1.055) ** 2.4));
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

function contrast(a: string, b: string) {
  const [high, low] = [luminance(a), luminance(b)].sort((x, y) => y - x);
  return (high + 0.05) / (low + 0.05);
}

/** VL9: each text colour and the grounds it is used on. */
const pairs: [string, string][] = [
  ...["foreground", "muted-foreground"].flatMap((text) =>
    ["background", "card", "muted"].map((ground): [string, string] => [text, ground]),
  ),
  ...["primary", "destructive", "status-attention-foreground"].flatMap((text) =>
    ["background", "card"].map((ground): [string, string] => [text, ground]),
  ),
  ["primary-foreground", "primary"],
  ...tones.map((tone): [string, string] => [`status-${tone}-foreground`, `status-${tone}`]),
  ["primary-subtle-foreground", "primary-subtle"],
  ["count-foreground", "count"],
  ["sidebar-foreground", "sidebar"],
  ["sidebar-accent-foreground", "sidebar-accent"],
];

describe("theme tokens", () => {
  for (const [name, tokens] of Object.entries(sets)) {
    it(`gives every colour token a hex value in the ${name} set (VL1)`, () => {
      for (const token of [...existingColours, ...newColours]) {
        expect(tokens.get(`--${token}`), `--${token} in the ${name} set`).toMatch(hex);
      }
      expect(tokens.get("--radius")).toBe("0.5rem");
      expect(tokens.get("--text-data")).toBe("0.8125rem");
    });

    it.each(pairs)(`gives %s on %s a contrast of at least 4.5:1 in the ${name} set (VL9)`, (text, ground) => {
      const ratio = contrast(tokens.get(`--${text}`)!, tokens.get(`--${ground}`)!);
      expect(ratio, `--${text} on --${ground}`).toBeGreaterThanOrEqual(4.5);
    });
  }

  it("names each new token in @theme so that a utility exists for it (VL1)", () => {
    for (const token of newColours) {
      expect(theme.get(`--color-${token}`), `--color-${token}`).toBe(`var(--${token})`);
    }
    expect(theme.get("--text-data")).toBe("var(--text-data)");
  });

  it("gives the second chart colour, the second part of a parts bar, a value in each set (VL1, net worth parts NP5)", () => {
    expect(sets.light.get("--chart-2")).toBe("#B8C4CC");
    expect(sets.dark.get("--chart-2")).toBe("#56657A");
  });

  it("gives the axis line of a chart a value in each set, named in @theme (VL1, chart look CH10)", () => {
    expect(sets.light.get("--chart-axis")).toBe("#A9B1BC");
    expect(sets.dark.get("--chart-axis")).toBe("#4A5870");
    expect(theme.get("--color-chart-axis")).toBe("var(--chart-axis)");
  });

  it("gives the reference line and the flow mark of a chart a value in each set, named in @theme (adviser-portal-performance RT19)", () => {
    expect(sets.light.get("--chart-ref")).toBe("#7B8594");
    expect(sets.dark.get("--chart-ref")).toBe("#7C879A");
    expect(theme.get("--color-chart-ref")).toBe("var(--chart-ref)");
  });

  it("keeps the third to fifth chart colours (VL1)", () => {
    for (const tokens of Object.values(sets)) {
      expect(tokens.get("--chart-3")).toBe("oklch(0.439 0 0)");
      expect(tokens.get("--chart-4")).toBe("oklch(0.371 0 0)");
      expect(tokens.get("--chart-5")).toBe("oklch(0.269 0 0)");
    }
  });

  it("gives the nav the same colours in both sets (VL2)", () => {
    for (const token of ["sidebar", "sidebar-foreground", "sidebar-accent", "sidebar-accent-foreground"]) {
      expect(sets.dark.get(`--${token}`), `--${token}`).toBe(sets.light.get(`--${token}`));
    }
  });
});
