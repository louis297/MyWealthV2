import type { TargetMixRow } from "@/features/managedFunds/managedFundsApi";
import { assetCategories } from "@/features/portfolios/assetCategories";
import { formatAmount } from "@/shared/format/money";

// adviser-portal-fund-update "The form of a mix" (UP30 to UP32). The sum of the targets is the one place of the cut that adds numbers,
// and they are those that a person types (point 11). The server still decides.

/** A line of the form as it is typed. */
export type MixLine = { category: string; target: string; min: string; max: string };

/** fund-update R7 and fund-limits R5, in the server's words. */
const rowsMessage =
  "Rows must list each asset category at most once, each with a whole percentage from 1 to 100, and the percentages must add up to 100.";
const rangeMessage =
  "A range needs both Min and Max, each a whole percentage from 0 to 100, with Min not above Percent and Percent not above Max. Only a row with a range may have a Percent of 0.";

/** One line for each of the nine asset categories, filled with the rows of a mix. */
export function linesOf(rows: TargetMixRow[]): MixLine[] {
  const text = (value: number | null | undefined) => (value === null || value === undefined ? "" : String(value));
  return assetCategories.map((category) => {
    const row = rows.find((item) => item.category === category);
    return { category, target: text(row?.percent), min: text(row?.min), max: text(row?.max) };
  });
}

/** What was typed: null for an empty field, NaN for what is no number. */
const typed = (text: string) => (text.trim() === "" ? null : Number(text));
const isWhole = (value: number | null): value is number => value !== null && Number.isInteger(value) && value >= 0 && value <= 100;

const sumOf = (targets: (number | null)[]) => targets.reduce<number>((sum, target) => sum + (target !== null && Number.isFinite(target) ? target : 0), 0);

/** "90%": the sum of the targets that are typed. */
export const sumText = (lines: MixLine[]) => `${formatAmount(sumOf(lines.map((line) => typed(line.target))))}%`;

/**
 * The rows that the lines stand for, or why the server would refuse them, in its order. A line with no target, or a target of 0, and no
 * range is no row.
 */
export function rowsOf(lines: MixLine[]): { rows: TargetMixRow[] } | { refused: string } {
  const asked = lines
    .map((line) => ({ category: line.category, percent: typed(line.target) ?? 0, min: typed(line.min), max: typed(line.max) }))
    .filter((row) => row.percent !== 0 || row.min !== null || row.max !== null);
  const hasRangeOrNone = asked.every(({ percent, min, max }) =>
    (min === null && max === null) || (isWhole(min) && isWhole(max) && !(percent < min) && !(percent > max)));
  if (!hasRangeOrNone) {
    return { refused: rangeMessage };
  }
  return asked.every((row) => isWhole(row.percent)) && sumOf(asked.map((row) => row.percent)) === 100 ? { rows: asked } : { refused: rowsMessage };
}
