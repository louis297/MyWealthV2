/**
 * adviser-portal-dashboard-work-first "By currency": the share of `value` in `total`, both amounts of one currency
 * that the server sent, as a percentage with one decimal, rounded half away from 0 ("69.4%"). A share above 0 that
 * rounds to 0.0 reads "<0.1%". No share when the total is 0 or below.
 */
export function formatShare(value: number, total: number): string | null {
  if (!(total > 0)) {
    return null;
  }

  // Amounts have at most 4 decimals, so both are whole numbers of ten-thousandths and the division is exact.
  const part = BigInt(Math.round(Math.abs(value) * 10000));
  const whole = BigInt(Math.round(total * 10000));
  const tenths = (part * 2000n + whole) / (whole * 2n);
  if (tenths === 0n) {
    return value > 0 ? "<0.1%" : "0.0%";
  }
  return `${value < 0 ? "-" : ""}${tenths / 10n}.${tenths % 10n}%`;
}

/** The part of a share bar that is filled: `value` over `total`, from 0 to 1. */
export function shareFraction(value: number, total: number): number {
  return total > 0 ? Math.min(Math.max(value / total, 0), 1) : 0;
}
