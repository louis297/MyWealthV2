import type { Transaction } from "@/features/transactions/transactionsApi";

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

/** The outside date of a Transaction booked on it, or null for every other Transaction. */
export function outsideDateOf(_item: OutsideDateItem): OutsideDate | null {
  return null;
}

/** The end of an outside date, 00:00 UTC of the next date (`LedgerDay.End`), in browser local time. */
export function outsideDayEndText(_date: string): string {
  return "";
}
