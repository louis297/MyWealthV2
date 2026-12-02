const months = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];

/** The minor unit of a currency from the browser (`Intl`); the portal cannot read the currencies (C29). */
export function minorDigits(currency: string) {
  try {
    return new Intl.NumberFormat("en-US", { style: "currency", currency }).resolvedOptions().minimumFractionDigits ?? 2;
  } catch {
    return 2;
  }
}

/** "1,000,000.00": the number of an amount with the currency's minor unit, up to 4 decimals. */
export function formatMinorNumber(amount: number, currency: string) {
  const digits = minorDigits(currency);
  return new Intl.NumberFormat("en-US", { minimumFractionDigits: digits, maximumFractionDigits: Math.max(digits, 4) }).format(amount);
}

/** "1,000,000.00 NZD". */
export function formatMinor(amount: number, currency: string) {
  return `${formatMinorNumber(amount, currency)} ${currency}`;
}

/**
 * customer-portal-advisory-fees C63: an amount of up to 8 decimals rounded half away from zero to the currency's
 * minor unit, as "98.55 NZD". The rounding is done in units of 0.00000001 to avoid binary float drift.
 */
export function formatRoundedMinor(amount: number, currency: string) {
  const digits = minorDigits(currency);
  const units = Math.round(Math.abs(amount) * 1e8);
  const step = 10 ** (8 - digits);
  const rounded = (Math.sign(amount) * Math.floor((units + step / 2) / step) * step) / 1e8;
  return `${new Intl.NumberFormat("en-US", { minimumFractionDigits: digits, maximumFractionDigits: digits }).format(rounded)} ${currency}`;
}

/** "8 Feb" from a `yyyy-MM-dd` date, with the year when it is not the year of today: "8 Feb 2028". */
export function dayInSentence(date: string, now: Date = new Date()) {
  const [year, month, day] = date.slice(0, 10).split("-").map(Number);
  if (!(month >= 1 && month <= 12 && day)) {
    return date;
  }
  const text = `${day} ${months[month - 1]}`;
  return year === now.getFullYear() ? text : `${text} ${year}`;
}
