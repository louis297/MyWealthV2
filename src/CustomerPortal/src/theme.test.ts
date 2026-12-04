/// <reference types="node" />
import { readFileSync } from "node:fs";
import path from "node:path";
import { describe, expect, it } from "vitest";

// Vitest empties a CSS module, even with ?raw, so the file is read from disk.
const css = readFileSync(path.join(import.meta.dirname, "index.css"), "utf8");

// customer-portal-look C68, C69, C75: the theme tokens of the light and the dark set.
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
  "accent", "accent-foreground", "destructive", "border", "input", "ring", "chart-1", "chart-2",
  "sidebar", "sidebar-foreground", "sidebar-primary", "sidebar-primary-foreground",
  "sidebar-accent", "sidebar-accent-foreground", "sidebar-border", "sidebar-ring",
];

const tones = ["neutral", "progress", "attention", "done", "failed"];

const newColours = tones.flatMap((tone) => [`status-${tone}`, `status-${tone}-foreground`]);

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

/** C75: each text colour and the grounds it is used on. */
const pairs: [string, string][] = [
  ...["foreground", "muted-foreground"].flatMap((text) =>
    ["background", "card", "muted"].map((ground): [string, string] => [text, ground]),
  ),
  ...["primary", "destructive", "status-attention-foreground"].flatMap((text) =>
    ["background", "card"].map((ground): [string, string] => [text, ground]),
  ),
  ["primary-foreground", "primary"],
  ["secondary-foreground", "secondary"],
  ...tones.map((tone): [string, string] => [`status-${tone}-foreground`, `status-${tone}`]),
  ["sidebar-foreground", "sidebar"],
  ["sidebar-primary-foreground", "sidebar-primary"],
  ["sidebar-accent-foreground", "sidebar-accent"],
];

describe("theme tokens", () => {
  for (const [name, tokens] of Object.entries(sets)) {
    it(`gives every colour token a hex value in the ${name} set (C68)`, () => {
      for (const token of [...existingColours, ...newColours]) {
        expect(tokens.get(`--${token}`), `--${token} in the ${name} set`).toMatch(hex);
      }
    });

    it.each(pairs)(`gives %s on %s a contrast of at least 4.5:1 in the ${name} set (C75)`, (text, ground) => {
      const ratio = contrast(tokens.get(`--${text}`)!, tokens.get(`--${ground}`)!);
      expect(ratio, `--${text} on --${ground}`).toBeGreaterThanOrEqual(4.5);
    });

    it(`gives the nav the ground of the page in the ${name} set (C69)`, () => {
      expect(tokens.get("--sidebar")).toBe(tokens.get("--background"));
    });
  }

  it("sets the radius once, for the light set (C68)", () => {
    expect(sets.light.get("--radius")).toBe("0.625rem");
  });

  it("names each new token in @theme so that a utility exists for it (C68)", () => {
    for (const token of newColours) {
      expect(theme.get(`--color-${token}`), `--color-${token}`).toBe(`var(--${token})`);
    }
  });

  it("names Newsreader with its fallbacks as the heading face, and loads it from the portal (C68, C70)", () => {
    expect(theme.get("--font-heading")).toBe("'Newsreader Variable', Georgia, serif");
    expect(css).toContain('@import "@fontsource-variable/newsreader";');
  });

  it("keeps the third to fifth chart colours (C68)", () => {
    for (const tokens of Object.values(sets)) {
      expect(tokens.get("--chart-3")).toBe("oklch(0.439 0 0)");
      expect(tokens.get("--chart-4")).toBe("oklch(0.371 0 0)");
      expect(tokens.get("--chart-5")).toBe("oklch(0.269 0 0)");
    }
  });
});
