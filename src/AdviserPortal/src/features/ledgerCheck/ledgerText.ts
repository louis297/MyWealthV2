import type { LedgerFigure } from "@/features/ledgerCheck/ledgerApi";
import { typeWords } from "@/features/transactions/transactionTypes";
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

const counted = (count: number, one: string) => `${count} ${one}${count === 1 ? "" : "s"}`;

/** "Read 2026-11-29 15:10. 4 holdings, 4 accounts and 1 unit register checked." (adviser-portal-managed-funds FU41) */
export function readLine(readAt: string, checked: { holdings: number; accounts: number; unitRegisters: number }) {
  return `Read ${readAt}. ${counted(checked.holdings, "holding")}, ${counted(checked.accounts, "account")} and ${
    counted(checked.unitRegisters, "unit register")} checked.`;
}

/** The label the transactions list shows for a type: the type as it is, or its words (adviser-portal-fund-dealing UD25). */
export const typeLabel = typeWords;

const guid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

/** A value of the page address is sent only when it is a GUID. */
export function guidOrUndefined(value: string | null) {
  return value && guid.test(value) ? value : undefined;
}

/** The UTC date of an instant, `yyyy-MM-dd`: the UTC day of a step. */
export function utcDay(iso: string) {
  return new Date(iso).toISOString().slice(0, 10);
}

const reach = (day: string) => `Correct it before you close through ${day} UTC or a later day.`;
const notKnownAndRefused = "The cost of this holding is not known, and new entries on it are refused.";

export const faultCustodial = "A fault on a Custodial account is not expected. Report it to the platform team.";
export const rowDiffersSentence =
  "The Holdings row is not the sum of its legs. This is not expected. Report it to the platform team.";
export const costDiffersSentence =
  "The stored cost of a sale or a transfer out is not its cost in date order. No quantity and no cash is wrong. The platform team puts it right with a ledger repair: ask them, and name this account and this instrument.";
export const cashCustodial = "Not expected on a Custodial account. Report it to the platform team.";
/** adviser-portal-managed-funds FU41. */
export const unitRegistersDiffer =
  "The unit register of a fund and the holdings of its unit do not agree for these accounts. The price of the fund is held until they do. Tell the platform team: nothing on this page repairs it.";
export const noCashBelowZero = "No cash balance was below 0.";
export const firstStepOnly = "Only the first step below 0 of each account is shown. Check again after a correction.";

export function faultClosed(closedThrough: string) {
  return `${notKnownAndRefused} The fault is in the closed period (closed through ${closedThrough} UTC). It cannot be corrected until the close date is moved back.`;
}

export function faultOpen(bookedAt: string) {
  return `${notKnownAndRefused} Reverse the transaction at the fault and enter it again with the right date, or enter the transaction that is missing before it. ${reach(utcDay(bookedAt))}`;
}

export function cashClosed(closedThrough: string) {
  return `In the closed period (closed through ${closedThrough} UTC). It cannot be corrected until the close date is moved back.`;
}

export function cashOpen(bookedAt: string) {
  return `Enter the deposit or the transfer in that is missing before this step, or reverse this transaction and enter it again with the right date. ${reach(utcDay(bookedAt))}`;
}

/** LC10: the faults and the cash steps of the open period; a count of 0 is left out. */
export function beforeYouClose(faults: number, cash: number) {
  const parts = [
    faults > 0 ? `${faults} ${faults === 1 ? "fault" : "faults"}` : null,
    cash > 0 ? `${cash} ${cash === 1 ? "cash balance" : "cash balances"} below 0` : null,
  ].filter((part): part is string => part !== null);
  if (parts.length === 0) {
    return null;
  }
  const many = parts.length > 1 || faults > 1 || cash > 1;
  return many
    ? `${parts.join(" and ")} are in the open period. Correct them before you close a period that holds them. After a close they cannot be corrected until the close date is moved back, and the date cannot always be moved back.`
    : `${parts[0]} is in the open period. Correct it before you close a period that holds it. After a close it cannot be corrected until the close date is moved back, and the date cannot always be moved back.`;
}

export const recordsNote =
  "A ledger replay works the cost of one holding out again in date order and restates the cost of the sales and transfers out that differ. Each row is one replay. No quantity and no cash is changed by it.";
export const noRecord = "No ledger replay has changed the ledger of your firm.";
export const noRecordForFilter = "No ledger replay for this filter.";
export const recordsNotFound = "The account or the instrument was not found.";
export const recordsForbidden = "Only a firm administrator can see ledger replay records.";
export const noLegRestated = "No leg was restated. The Holdings row was written again from the legs.";
export const recordNotFound = "This record was not found.";

export function causeLabel(cause: string) {
  switch (cause) {
    case "Repair":
      return "Ledger repair";
    case "Entry":
      return "Entry";
    case "Reversal":
      return "Reversal";
    default:
      return cause;
  }
}

/** LC13: a repair is the platform team's whatever `ranBy` holds; an entry or a reverse names its person. */
export function byText(record: { cause: string; ranBy: { name: string } | null }) {
  if (record.cause === "Repair") {
    return "The platform team";
  }
  return record.ranBy?.name ?? "The platform";
}
