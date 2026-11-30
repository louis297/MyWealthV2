import type { Transaction } from "@/features/transactions/transactionsApi";
import { addDays } from "@/shared/time/days";
import { formatInstant } from "@/shared/time/instant";

/** adviser-portal-outside-date "Booked on its outside date": the date, its name and the record it comes from. */
export type OutsideDate = {
  /** The outside date, a UTC date as `yyyy-MM-dd`. */
  date: string;
  /** "value date", "trade date" or "settlement date". */
  dateName: string;
  /** "the bank's line", "the broker's fill" or "the custodian's movement". */
  record: string;
};

export type OutsideDateItem = Pick<Transaction, "type" | "bookedAt" | "bankReceipt" | "payment" | "execution" | "inKindTransfer">;

/** The detail of the item that holds its outside date, by the table of the spec; null when its type has none. */
function candidate(item: OutsideDateItem): OutsideDate | null {
  switch (item.type) {
    case "TransferIn":
      return item.bankReceipt ? { date: item.bankReceipt.valueDate, dateName: "value date", record: "the bank's line" } : null;
    case "TransferOut":
      return item.payment ? { date: item.payment.valueDate, dateName: "value date", record: "the bank's line" } : null;
    case "Buy":
    case "Sell":
      return item.execution ? { date: item.execution.tradeDate, dateName: "trade date", record: "the broker's fill" } : null;
    case "StockIn":
    case "StockOut":
      return item.inKindTransfer
        ? { date: item.inKindTransfer.settlementDate, dateName: "settlement date", record: "the custodian's movement" }
        : null;
    default:
      // A Reversal carries the detail of its original and is booked at the platform time (outside-date-booking R37).
      return null;
  }
}

/** 00:00 UTC of the day after a UTC date, as milliseconds (`LedgerDay.End`). */
function dayEnd(date: string): number {
  return Date.parse(`${addDays(date, 1)}T00:00:00Z`);
}

/**
 * The outside date of a Transaction booked on it, or null for every other Transaction. A browser holds an instant to
 * the millisecond, so `bookedAt` is the last instant of the date when it is 1 ms before 00:00 UTC of the next date.
 */
export function outsideDateOf(item: OutsideDateItem): OutsideDate | null {
  const outside = candidate(item);
  if (!outside) {
    return null;
  }
  return Date.parse(item.bookedAt) === dayEnd(outside.date) - 1 ? outside : null;
}

/** The end of an outside date, 00:00 UTC of the next date (`LedgerDay.End`), in browser local time. */
export function outsideDayEndText(date: string): string {
  return formatInstant(`${addDays(date, 1)}T00:00:00Z`);
}
