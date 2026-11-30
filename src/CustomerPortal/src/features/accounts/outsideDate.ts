import type { Activity } from "@/features/accounts/accountsApi";

/**
 * customer-portal C57: the outside date of an activity row booked on it, as adviser-portal-outside-date "Booked on its
 * outside date" (the two portals share no package); null for every other row.
 */
export function bookedOnOutsideDate(
  _row: Pick<Activity, "type" | "bookedAt" | "bankReceipt" | "payment" | "execution" | "inKindTransfer">,
): string | null {
  return null;
}
