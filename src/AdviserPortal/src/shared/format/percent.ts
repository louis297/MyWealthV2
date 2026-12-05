// adviser-portal-performance "Figures" and "The view Return": a return on a page, and the return to date of a day.
// Each rounds on whole units of its last decimal, so that a value such as 4.445 is not rounded as 4.44499….

/** A value in whole units of `10 ** -decimals`, rounded half away from 0. */
function units(value: number, decimals: number): number {
  const scaled = Math.abs(value) * 10 ** decimals;
  // Drop the float noise of the scaling before rounding: 4.445 × 100 is 444.49999….
  const clean = Number(scaled.toPrecision(15));
  return Math.sign(value) * Math.floor(clean + 0.5);
}

/** "+4.39%", "-0.41%", "0.00%": a sign, two decimals rounded half away from 0, then "%". */
export function formatReturn(value: number): string {
  const hundredths = units(value, 2);
  if (hundredths === 0) {
    return "0.00%";
  }
  const text = new Intl.NumberFormat("en-US", { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(
    Math.abs(hundredths) / 100,
  );
  return `${hundredths > 0 ? "+" : "-"}${text}%`;
}

/**
 * The return to date of a day, in percent: `(index − 1) × 100`, rounded to 4 decimals, half away from 0. It is the one
 * figure the page works out (point 16), by the rule of the report (performance-report R14).
 */
export function returnToDate(index: number): number {
  // An index has 10 decimals: in whole units of 10^-10 the difference from 1 is exact.
  const difference = Math.round(index * 1e10) - 1e10;
  // (index − 1) × 100 in units of 10^-8, rounded to units of 10^-4.
  const tenThousandths = Math.sign(difference) * Math.floor((Math.abs(difference) + 5000) / 10000);
  return tenThousandths / 1e4 + 0;
}
