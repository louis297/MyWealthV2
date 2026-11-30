import type { Activity } from "@/features/accounts/accountsApi";
import { addDays } from "@/shared/time/days";

type OutsideDateRow = Pick<Activity, "type" | "bookedAt" | "bankReceipt" | "payment" | "execution" | "inKindTransfer">;

/** The date of the detail that holds the outside date of the row, by the table of the Adviser spec; null when none. */
function candidate(row: OutsideDateRow): string | null {
  switch (row.type) {
    case "TransferIn":
      return row.bankReceipt?.valueDate ?? null;
    case "TransferOut":
      return row.payment?.valueDate ?? null;
    case "Buy":
    case "Sell":
      return row.execution?.tradeDate ?? null;
    case "StockIn":
    case "StockOut":
      return row.inKindTransfer?.settlementDate ?? null;
    default:
      // A Reversal carries the detail of its original and is booked at the platform time.
      return null;
  }
}

/**
 * customer-portal C57: the outside date of an activity row booked on it, as adviser-portal-outside-date "Booked on its
 * outside date" (the two portals share no package); null for every other row. The row is booked on it when `bookedAt`
 * is 1 ms before 00:00 UTC of the next date, since a browser holds an instant to the millisecond.
 */
export function bookedOnOutsideDate(row: OutsideDateRow): string | null {
  const date = candidate(row);
  if (!date) {
    return null;
  }
  return Date.parse(row.bookedAt) === Date.parse(`${addDays(date, 1)}T00:00:00Z`) - 1 ? date : null;
}
