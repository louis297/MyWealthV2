import type { LedgerFigure } from "@/features/ledgerCheck/ledgerApi";
import { formatAmount, formatMoney } from "@/shared/format/money";

/** adviser-portal-ledger-check "Numbers, dates and times" and "Messages". */

export const checkNote =
  "The check works out the cost of every holding again in date order and follows the cash of every account. It changes nothing.";
export const checking = "Checking the ledger…";
export const agreesSentence = "The ledger agrees: no holding differs and no cash balance was below 0.";
export const checkNotFound = "The account was not found.";
export const checkForbidden = "Only a firm administrator can see the ledger check.";
export const checkFailed = "The ledger check could not be read. Try again.";
export const notKnown = "Not known";
export const noRow = "No row";
export const none = "—";
export const rowDiffers = "Holdings row differs from the legs";

/** A cost or a cash amount: at least 2 decimal places, a third and a fourth when they are not 0. */
export function money(value: number, currency: string) {
  return formatMoney(value, currency, 2);
}

/** A quantity: grouped, no trailing zeros. */
export function quantity(value: number) {
  return formatAmount(value);
}

/** A figure pair: quantity, a slash, cost; a `null` cost is "Not known". */
export function figure(value: LedgerFigure, currency: string) {
  return `${quantity(value.quantity)} / ${value.cost === null ? notKnown : money(value.cost, currency)}`;
}

/** `costDifference`: above 0 too high, below 0 too low. */
export function difference(value: number | null, currency: string) {
  if (value === null) {
    return none;
  }
  if (value > 0) {
    return `${money(value, currency)} too high`;
  }
  if (value < 0) {
    return `${money(-value, currency)} too low`;
  }
  return money(0, currency);
}

export function faultLabel(kind: string) {
  switch (kind) {
    case "ReleaseFromNothing":
      return "A sale or a transfer out with nothing held";
    case "NegativeQuantity":
      return "The quantity is below 0";
    case "NegativeCost":
      return "The cost is below 0";
    case "CostWithoutQuantity":
      return "Cost is left with no quantity";
    default:
      return kind;
  }
}

export function faultText(sequence: number, kind: string) {
  return `Fault at step ${sequence}: ${faultLabel(kind)}`;
}

export function leftOutSentence(count: number) {
  return `${count} ${count === 1 ? "leg" : "legs"} of a reversed transaction and its reversal are left out.`;
}

export function stepsButton(count: number) {
  return `Show the ${count} ${count === 1 ? "step" : "steps"}`;
}

/** "Read 2026-11-29 15:10. 4 holdings and 4 accounts checked." */
export function readLine(readAt: string, holdings: number, accounts: number) {
  return `Read ${readAt}. ${holdings} ${holdings === 1 ? "holding" : "holdings"} and ${accounts} ${accounts === 1 ? "account" : "accounts"} checked.`;
}

/** The label the transactions list shows for a type: the type as it is. */
export function typeLabel(type: string) {
  return type;
}

const guid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

/** A value of the page address is sent only when it is a GUID. */
export function guidOrUndefined(value: string | null) {
  return value && guid.test(value) ? value : undefined;
}

