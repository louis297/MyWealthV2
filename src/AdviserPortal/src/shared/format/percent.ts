// adviser-portal-performance "Figures": a return on a page has a sign and two decimals. Stubs of the red step.

/** "+4.39%", "-0.41%", "0.00%". */
export function formatReturn(value: number): string {
  return String(value);
}

/** The return to date of a day, in percent: `(index − 1) × 100`, rounded to 4 decimals, half away from 0. */
export function returnToDate(index: number): number {
  return index;
}
