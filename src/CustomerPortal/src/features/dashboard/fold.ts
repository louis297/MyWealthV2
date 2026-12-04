import type { FoldLine } from "@/features/dashboard/dashboardApi";

/** customer-portal-look: why a currency is not converted, in the Customer's words (C46). */
export function notConvertedReason(status: FoldLine["status"]) {
  return status === "StaleRate" ? "exchange rate too old" : "no exchange rate";
}
