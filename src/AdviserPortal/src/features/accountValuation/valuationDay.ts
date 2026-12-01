import { addDays, utcDate } from "@/shared/time/days";
import { formatInstant } from "@/shared/time/instant";

/** adviser-portal-valuation-of-a-day "Dates and times": the day of the page. */

const isoDate = /^\d{4}-\d{2}-\d{2}$/;

/** True for a real `yyyy-MM-dd` date: 2026-02-30 is not one. */
function isDate(value: string) {
  return isoDate.test(value) && new Date(`${value}T00:00:00Z`).toISOString().slice(0, 10) === value;
}

/** VD2: a `date` that is a real `yyyy-MM-dd` date, or today (UTC). */
export function pageDay(value: string | null, now: Date = new Date()): string {
  return value !== null && isDate(value) ? value : utcDate(now);
}

/** VD3: the end of the day, 00:00 UTC of the next date (`LedgerDay.End`), in browser local time. */
export function dayEndText(date: string): string {
  return formatInstant(`${addDays(date, 1)}T00:00:00Z`);
}

/** VD3: the check before sending, or null when the day can be read. */
export function dayRefusal(date: string, now: Date = new Date()): string | null {
  if (!date) {
    return "Choose a day.";
  }
  const today = utcDate(now);
  return date > today ? `Choose ${today} or earlier. Days are UTC days, and it is ${today} in UTC now.` : null;
}

/** VD4: which read shows a day. */
export type DayRead = "stored" | "ledger";

/**
 * VD4 (stored days SD4): the stored valuation for a stored day of an account of either custody mode with no
 * `read=ledger`; else the valuation read. The choice reads `valuedThrough` alone, not the custody mode.
 */
export function whichRead(
  account: { custodyMode: string; valuedThrough?: string | null },
  day: string,
  ledger: boolean,
): DayRead {
  const valuedThrough = account.valuedThrough ?? null;
  return !ledger && valuedThrough !== null && day <= valuedThrough ? "stored" : "ledger";
}

/** VD8: the sentence under the totals when `complete` is false. */
export function unvaluedSentence(count: number): string {
  return count === 1
    ? "1 holding is not valued. Holdings and Total leave it out."
    : `${count} holdings are not valued. Holdings and Total leave them out.`;
}

/** VD10: the reason under "Not valued" for a line that is not `Valued`; a status the portal does not know is shown as received. */
export function notValuedReason(status: string, quoteCurrency: string, accountCurrency: string): string {
  switch (status) {
    case "NoPrice":
      return "No price on or before this day.";
    case "StalePrice":
      return "The latest price is more than 4 days old.";
    case "PriceBeforeCorporateAction":
      return "The latest price is from before a share split or bonus issue that the quantity already follows.";
    case "NegativeQuantity":
      return "The quantity is below 0 on this day.";
    case "NoRate":
      return `No ${quoteCurrency} to ${accountCurrency} exchange rate on or before this day.`;
    case "StaleRate":
      return "The latest exchange rate is more than 4 days old.";
    default:
      return status;
  }
}

/** VD12: the note under the table for the lines whose cost is not known (cost-on-a-past-day R10). */
export function faultNote(symbols: string[]): string {
  return `The cost of ${symbols.join(", ")} is not known: the history of the holding cannot be followed in date order. Ask the platform team to run the ledger check.`;
}
