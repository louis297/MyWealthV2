import { addMonths, lastOfMonth } from "@/shared/time/days";

/** The quarter ends from the first one on or after a day through the last one on or before another, the newest first. */
export function quarterEndsNewestFirst(from: string, through: string): string[] {
  const lastMonth = Math.ceil(Number(from.slice(5, 7)) / 3) * 3;
  const ends: string[] = [];
  let end = lastOfMonth(`${from.slice(0, 4)}-${String(lastMonth).padStart(2, "0")}-01`);
  while (end <= through) {
    ends.unshift(end);
    end = lastOfMonth(addMonths(end, 3));
  }
  return ends;
}
