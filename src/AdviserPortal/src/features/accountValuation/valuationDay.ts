/** adviser-portal-valuation-of-a-day "Dates and times": the day of the page. */

/** VD2: a `date` that is a real `yyyy-MM-dd` date, or today (UTC). */
export function pageDay(_value: string | null, _now: Date = new Date()): string {
  return "";
}

/** VD3: the end of the day, 00:00 UTC of the next date, in browser local time. */
export function dayEndText(_date: string): string {
  return "";
}

/** VD3: the check before sending, or null when the day can be read. */
export function dayRefusal(_date: string, _now: Date = new Date()): string | null {
  return null;
}
