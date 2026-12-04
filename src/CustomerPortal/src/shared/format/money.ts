/** customer-portal-look, "Amounts": the minor unit of a currency from the browser (`Intl`), 2 for a code it does not
 * know. The Customer Portal has no currency catalog (bff-customer-portal R20). */
export function minorDigits(currency: string): number {
  try {
    return new Intl.NumberFormat("en-US", { style: "currency", currency }).resolvedOptions().minimumFractionDigits ?? 2;
  } catch {
    return 2;
  }
}

/** "1,250.00": the number of an amount of money, grouped, with the minor unit of its currency, and more decimals kept
 * up to 4. */
export function formatAmount(value: number, currency: string): string {
  const digits = minorDigits(currency);
  return new Intl.NumberFormat("en-US", {
    minimumFractionDigits: digits,
    maximumFractionDigits: Math.max(digits, 4),
  }).format(value);
}

/** "1,250.00 NZD": an amount of money, then its currency code. */
export function formatMoney(value: number, currency: string): string {
  return `${formatAmount(value, currency)} ${currency}`;
}

/** "1,250.5": a quantity, a price, an average cost or a rate, as sent, grouped. */
export function formatNumber(value: number): string {
  return new Intl.NumberFormat("en-US", { maximumFractionDigits: 10 }).format(value);
}
