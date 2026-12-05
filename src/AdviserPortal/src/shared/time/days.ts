/** The UTC date of an instant as `yyyy-MM-dd`. */
export function utcDate(now: Date = new Date()): string {
  return now.toISOString().slice(0, 10);
}

/** A `yyyy-MM-dd` date moved by whole days, in UTC. */
export function addDays(date: string, days: number): string {
  const [year, month, day] = date.split("-").map(Number);
  return new Date(Date.UTC(year, month - 1, day + days)).toISOString().slice(0, 10);
}

/** The last final day (valuation-run R4): the UTC date minus two days. */
export function lastFinalDay(now: Date = new Date()): string {
  return addDays(utcDate(now), -2);
}

/** The last day of the month of a `yyyy-MM-dd` date. */
export function lastOfMonth(date: string): string {
  const [year, month] = date.split("-").map(Number);
  return new Date(Date.UTC(year, month, 0)).toISOString().slice(0, 10);
}

/** A `yyyy-MM-dd` date moved by whole months, its day kept within the month it lands in: 29 February less 12 months is 28 February. */
export function addMonths(date: string, months: number): string {
  const [year, month, day] = date.split("-").map(Number);
  const first = new Date(Date.UTC(year, month - 1 + months, 1)).toISOString().slice(0, 10);
  const last = Number(lastOfMonth(first).slice(8, 10));
  return `${first.slice(0, 8)}${String(Math.min(day, last)).padStart(2, "0")}`;
}
