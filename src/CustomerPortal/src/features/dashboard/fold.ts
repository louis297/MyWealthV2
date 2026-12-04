import type { FoldedTotal, FoldLine, NetWorth } from "@/features/dashboard/dashboardApi";
import { formatMoney } from "@/shared/format/money";

/** customer-portal-look: why a currency is not converted, in the Customer's words (C46). */
export function notConvertedReason(status: FoldLine["status"]) {
  return status === "StaleRate" ? "exchange rate too old" : "no exchange rate";
}

/** An amount of money that is never wrapped: a no-break space between the number and the code. */
export function unbrokenMoney(value: number, currency: string) {
  return formatMoney(value, currency).replace(" ", " ");
}

/**
 * customer-portal-look, "One value for several currencies": the amounts of an entry, one per line of its fold, in the
 * order sent ("6,000.00 NZD · 1,000.00 USD"). None when the only line is in the reporting currency.
 */
export function entryAmounts(folded: FoldedTotal): string | null {
  const lines = folded.currencies;
  if (lines.length === 0 || (lines.length === 1 && lines[0].currency === folded.currency)) {
    return null;
  }
  return lines.map((line) => unbrokenMoney(line.total, line.currency)).join(" · ");
}

/** customer-portal-look C82: every currency of the read is the reporting currency, so nothing is converted. */
export function onlyReportingCurrency(netWorth: NetWorth) {
  return netWorth.currencies.every((row) => row.currency === netWorth.folded.currency);
}

/** Whether the entry has a value: at least one of its lines is converted. */
export function isConverted(folded: FoldedTotal) {
  return folded.currencies.some((line) => line.status === "Folded");
}

/** "Not counting JPY": the currencies an entry with a value leaves out, or none. */
export function notCounting(folded: FoldedTotal): string | null {
  const left = folded.currencies.filter((line) => line.status !== "Folded");
  return left.length === 0 || !isConverted(folded) ? null : `Not counting ${left.map((line) => line.currency).join(", ")}`;
}
