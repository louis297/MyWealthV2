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

/** An instant as an `<input type="datetime-local">` value in browser local time, `yyyy-MM-ddTHH:mm` (the `min`). */
export function localInputValue(iso: string): string {
  return formatInstant(iso).replace(" ", "T");
}

/**
 * CL11: a "Booked at" before the first open instant is refused at the input before a request is sent. The input works
 * in minutes, so the check is exact. The server still decides (period-close R14).
 */
export function bookedAtRefusal(value: string, closedThrough: string | null | undefined): string | null {
  if (!closedThrough || !value) {
    return null;
  }
  const booked = new Date(value);
  if (Number.isNaN(booked.getTime()) || booked.getTime() >= new Date(opensAt(closedThrough)).getTime()) {
    return null;
  }
  return `Booked at must be ${opensAtText(closedThrough)} or later. The period is closed through ${closedThrough} UTC.`;
}

/**
 * CL11: the messages of a 400 under `errors.BookedAt` (period-close R14), and the error without them, so that a form
 * shows them under its input and everything else as before.
 */
export function splitBookedAtErrors<T>(error: T): { error: T; bookedAt: string[] } {
  if (typeof error !== "object" || error === null || !("data" in error)) {
    return { error, bookedAt: [] };
  }
  const data = (error as { data?: { errors?: Record<string, string[]> } }).data;
  if (!data?.errors) {
    return { error, bookedAt: [] };
  }
  const bookedAt: string[] = [];
  const rest: Record<string, string[]> = {};
  for (const [key, values] of Object.entries(data.errors)) {
    if (key.toLowerCase() === "bookedat") {
      bookedAt.push(...values);
    } else {
      rest[key] = values;
    }
  }
  return bookedAt.length === 0 ? { error, bookedAt } : { error: { ...error, data: { ...data, errors: rest } }, bookedAt };
}

/**
 * A Transaction is booked in the closed period when the Tenant has a close date and its `bookedAt` is before the
 * first open instant. The portal works it out from the item and the Tenant item (period-close R31).
 */
export function isBookedInClosedPeriod(bookedAt: string, closedThrough: string | null | undefined): boolean {
  if (!closedThrough) {
    return false;
  }
  const booked = new Date(bookedAt).getTime();
  return !Number.isNaN(booked) && booked < new Date(opensAt(closedThrough)).getTime();
}

/**
 * Stored days SD10 (valuation-run R14): the start of the next valuation run, the first 13:00 UTC that is not before
 * `now`, as an ISO instant.
 */
export function nextValuationRun(now: Date = new Date()): string {
  const run = Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), now.getUTCDate(), 13);
  return new Date(run >= now.getTime() ? run : run + 24 * 60 * 60 * 1000).toISOString();
}

/** Stored days SD10: the start of the next valuation run in browser local time, `yyyy-MM-dd HH:mm`. */
export function nextValuationRunText(now: Date = new Date()): string {
  return formatInstant(nextValuationRun(now));
}
