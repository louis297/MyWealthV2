// adviser-portal-fund-tax FT18, FT19, FT39: the only sums of the pages of the tax of a fund. The form "Record the payment" nets the amounts
// that a person chose and sets them against the line of the bank. The server works out both again, and decides (fund-tax R29, R46).

const centsOf = (amount: number) => Math.round(amount * 100);

/** A signed amount with no sign, where the words say which way it goes. */
export const sizeOf = (amount: number) => Math.abs(amount);

/** What a person typed as an amount, or null when it is no number above 0. */
export function amountOf(text: string): number | null {
  const value = Number(text);
  return text.trim() !== "" && Number.isFinite(value) && value > 0 ? value : null;
}

/** What is settled of a quarter: a size, and whether the fund is owed it. */
export type Settled = { amount: number; isRefund: boolean };

/** The net of the amounts: its size, and whether Inland Revenue pays it. */
export function netOf(settled: Settled[]): Settled {
  const cents = settled.reduce((sum, { amount, isRefund }) => sum + (isRefund ? -centsOf(amount) : centsOf(amount)), 0);
  return { amount: Math.abs(cents) / 100, isRefund: cents < 0 };
}

export const isSameAmount = (one: number, other: number) => centsOf(one) === centsOf(other);

/** The size of the difference of a line from the net. */
export const differenceOf = (line: number, net: number) => Math.abs(centsOf(line) - centsOf(net)) / 100;

/** The line is of less than the quarter by more than a payment may settle beyond its line, so it pays a part. */
export const paysAPart = (line: number, outstanding: number) => centsOf(outstanding) - centsOf(line) > 100;
