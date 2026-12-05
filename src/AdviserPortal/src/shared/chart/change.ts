import { formatMoney, sumAmounts } from "@/shared/format/money";

/**
 * adviser-portal-chart-look "The header": the change from the first day of a chart to a day, as the change line and
 * the tooltip write it. The triangle is apart, so that it can be hidden from a screen reader; with no change there is
 * neither a triangle nor an amount.
 */
export type ChangeParts = { triangle: "▲" | "▼" | null; amount: string | null; since: string };

export function changeParts(
  value: number,
  firstValue: number,
  firstDate: string,
  currency: string,
  decimalPlaces?: number,
): ChangeParts {
  const change = sumAmounts([value, -firstValue]);
  if (change === 0) {
    return { triangle: null, amount: null, since: `No change since ${firstDate}` };
  }
  return {
    triangle: change > 0 ? "▲" : "▼",
    amount: `${change > 0 ? "+" : ""}${formatMoney(change, currency, decimalPlaces)}`,
    since: `since ${firstDate}`,
  };
}

/** The change as one line of text: "▲ +47,700.32 NZD since 2026-09-05". */
export function changeText(parts: ChangeParts): string {
  return [parts.triangle, parts.amount, parts.since].filter(Boolean).join(" ");
}
