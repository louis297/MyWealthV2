import { addDays } from "@/shared/time/days";
import { formatInstant } from "@/shared/time/instant";

/** adviser-portal-period-close "Dates and times": the close date is a UTC date; the first open instant is an instant. */

/** The first open instant (period-close R5, `ClosedPeriod.OpensAt`): 00:00 UTC of the day after the close date. */
export function opensAt(closedThrough: string): string {
  return `${addDays(closedThrough, 1)}T00:00:00Z`;
}

/** The first open instant in browser local time, `yyyy-MM-dd HH:mm`. */
export function opensAtText(closedThrough: string): string {
  return formatInstant(opensAt(closedThrough));
}

/** period-close R8: a later date, or any date when there is none, is a close; an earlier one, or none, a reopening. */
export function changeKind(current: string | null | undefined, typed: string | null): "Close" | "Reopen" | null {
  const from = current ?? null;
  if (typed === from) {
    return null;
  }
  if (typed === null) {
    return "Reopen";
  }
  return from === null || typed > from ? "Close" : "Reopen";
}
