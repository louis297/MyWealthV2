// customer-portal-performance "Dates, amounts and words": a return on a page. It rounds on whole units of its last
// decimal, so that a value such as 4.445 is not rounded as 4.44499….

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
