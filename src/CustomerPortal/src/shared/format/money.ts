/** "1,250.5 NZD": the value as sent, grouped. The Customer Portal has no currency catalog (bff-customer-portal R20). */
export function formatMoney(value: number, currency: string, decimalPlaces?: number): string {
  return `${formatNumber(value, decimalPlaces)} ${currency}`;
}

/** "1,250.5": a figure as sent, grouped. Unknown places → the value as sent, grouped. */
export function formatNumber(value: number, decimalPlaces?: number): string {
  return new Intl.NumberFormat("en-US", {
    minimumFractionDigits: decimalPlaces ?? 0,
    maximumFractionDigits: 10,
  }).format(value);
}

export function minorDigits(_currency: string): number {
  return 0;
}

export function formatAmount(value: number, _currency: string): string {
  return formatNumber(value);
}
