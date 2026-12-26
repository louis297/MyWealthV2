const atLeastFour = new Intl.NumberFormat("en-US", { minimumFractionDigits: 4, maximumFractionDigits: 10 });

/** customer-portal-fund-units, "Dates and words": a number of units with the decimals it has, at least 4: "12,345.5000". */
export function formatUnits(units: number): string {
  return atLeastFour.format(units);
}

/** A unit price with the decimals it has, at least 4: "1.0850". The number as sent has no zeros at its end. */
export function formatUnitPrice(price: number): string {
  return atLeastFour.format(price);
}
