/** adviser-portal-period-close "Dates and times": the close date is a UTC date; the first open instant is an instant. */

/** The first open instant (period-close R5, `ClosedPeriod.OpensAt`): 00:00 UTC of the day after the close date. */
export function opensAt(_closedThrough: string): string {
  return "";
}

/** period-close R8: a later date, or any date when there is none, is a close; an earlier one, or none, a reopening. */
export function changeKind(_current: string | null | undefined, _typed: string | null): "Close" | "Reopen" | null {
  return null;
}
