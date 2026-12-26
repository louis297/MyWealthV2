/** customer-portal-fund-units, "Dates and words": a number of units with the decimals it has, at least 4: "12,345.5000". */
export function formatUnits(units: number): string {
  return new Intl.NumberFormat("en-US", { minimumFractionDigits: 4, maximumFractionDigits: 10 }).format(units);
}
