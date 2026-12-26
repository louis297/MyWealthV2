// adviser-portal-fund-dealing point 3: an estimate is worked out in the portal from the last published price. It is cut, not
// rounded up, so that it never promises more units or more money than a deal at that price would give. Whole numbers of 10^-8
// are used, so that 0.3 at 0.1 is 3 and not 2.9999.

const scale = 8;

/** A figure of the server or of a field, which has at most 8 decimals, as a whole number of 10^-8. */
const whole = (value: number) => BigInt(value.toFixed(scale).replace(".", ""));

const cut = (dividend: bigint, divisor: bigint, decimals: number) => Number((dividend * 10n ** BigInt(decimals)) / divisor) / 10 ** decimals;

/** The units that an amount buys at a price, cut to the decimals of the units of the fund. */
export const unitsFor = (amount: number, price: number, decimals: number): number => cut(whole(amount), whole(price), decimals);

/** The money of a number of units at a price, cut to the decimals of the currency. */
export const moneyFor = (units: number, price: number, decimals: number): number =>
  cut(whole(units) * whole(price), 10n ** BigInt(2 * scale), decimals);
