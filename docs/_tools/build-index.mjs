// Builds docs/index.md: every doc under docs/, newest first, by the date in its front matter.
// Run from anywhere: node docs/_tools/build-index.mjs
import { readFileSync, readdirSync, writeFileSync } from "node:fs";
import { dirname, join, relative, sep } from "node:path";
import { fileURLToPath } from "node:url";

const docsRoot = join(dirname(fileURLToPath(import.meta.url)), "..");
const indexName = "index.md";
const skipDirs = new Set(["_templates", "_tools"]);

function listDocs(dir) {
  return readdirSync(dir, { withFileTypes: true }).flatMap((entry) => {
    const path = join(dir, entry.name);
    if (entry.isDirectory()) return skipDirs.has(entry.name) ? [] : listDocs(path);
    return entry.name.endsWith(".md") ? [path] : [];
  });
}

function frontMatter(text) {
  const match = text.match(/^---\r?\n([\s\S]*?)\r?\n---/);
  const fields = {};
  if (!match) return fields;
  for (const line of match[1].split(/\r?\n/)) {
    const field = line.match(/^([a-z_]+):\s*(.*)$/);
    if (field) fields[field[1]] = field[2].trim().replace(/^(["'])(.*)\1$/, "$2");
  }
  return fields;
}

const rows = listDocs(docsRoot)
  .map((path) => relative(docsRoot, path).split(sep).join("/"))
  .filter((path) => path !== indexName)
  .map((path) => {
    const fields = frontMatter(readFileSync(join(docsRoot, path), "utf8"));
    const updated = fields.updated || fields.last_updated || fields.date || fields.created || "";
    if (!updated) throw new Error(`${path} has no updated, last_updated, date or created in its front matter`);
    const folder = path.includes("/") ? path.slice(0, path.lastIndexOf("/")) : ".";
    return { path, folder, updated, status: fields.status || "", title: fields.title || path };
  })
  .sort((a, b) => b.updated.localeCompare(a.updated) || a.path.localeCompare(b.path));

const cell = (text) => text.replace(/\|/g, "\\|");
const newest = rows[0].updated;

const lines = [
  "---",
  "title: Docs index",
  "status: draft",
  "language: en",
  "created: 2026-12-07",
  `updated: ${newest}`,
  "---",
  "",
  "# Docs index",
  "",
  "Every doc under `docs/`, newest first. The date is `updated` (or `last_updated`) in the doc's front matter.",
  "",
  "This file is generated. Do not edit it by hand. After a docs change, run `node docs/_tools/build-index.mjs` and commit this file with the change.",
  "",
  "| Updated | Doc | Status | Folder |",
  "| --- | --- | --- | --- |",
  ...rows.map((r) => `| ${r.updated} | [${cell(r.title)}](${r.path}) | ${r.status} | ${r.folder} |`),
  "",
];

writeFileSync(join(docsRoot, indexName), lines.join("\n"));
console.log(`Wrote docs/${indexName}: ${rows.length} docs, newest ${newest}.`);
