/**
 * adviser-portal-dashboard-work-first "By currency": the share of `value` in `total`, both amounts of one currency
 * that the server sent, as a percentage with one decimal, rounded half away from 0 ("69.4%"). A share above 0 that
 * rounds to 0.0 reads "<0.1%". No share when the total is 0 or below.
 */
export function formatShare(_value: number, _total: number): string | null {
  return null;
}

/** The part of a share bar that is filled: `value` over `total`, from 0 to 1. */
export function shareFraction(_value: number, _total: number): number {
  return 0;
}
