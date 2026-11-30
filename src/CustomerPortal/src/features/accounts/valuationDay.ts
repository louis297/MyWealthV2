import { addDays, utcDate } from "@/shared/time/days";
import { formatInstant } from "@/shared/time/instant";

/** customer-portal C54: the day of the Value on a day page, as VD2–VD4 of adviser-portal-valuation-of-a-day. */

const isoDate = /^\d{4}-\d{2}-\d{2}$/;

/** True for a real `yyyy-MM-dd` date: 2026-02-30 is not one. */
function isDate(value: string) {
  return isoDate.test(value) && new Date(`${value}T00:00:00Z`).toISOString().slice(0, 10) === value;
}

/** VD2: a `date` that is a real `yyyy-MM-dd` date, or today (UTC). */
export function pageDay(value: string | null, now: Date = new Date()): string {
  return value !== null && isDate(value) ? value : utcDate(now);
}

/** VD3: the end of the day, 00:00 UTC of the next date, in browser local time. */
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

/** VD4: the stored valuation for a stored day of a Custodial account; else the valuation read. */
export function readsStored(account: { custodyMode: string; valuedThrough?: string | null }, day: string): boolean {
  const valuedThrough = account.valuedThrough ?? null;
  return account.custodyMode === "Custodial" && valuedThrough !== null && day <= valuedThrough;
}
