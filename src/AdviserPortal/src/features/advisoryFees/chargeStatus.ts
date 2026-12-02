import type { AdvisoryFeeCharge } from "@/features/advisoryFees/advisoryFeesApi";

export type ChargeStatus = "Paid" | "Waived" | "Part paid, rest waived" | "Part paid" | "Unpaid";

/** FA21: the status of a charge, worked out in the page. Stub. */
export function chargeStatus(_charge: Pick<AdvisoryFeeCharge, "collectedAmount" | "waivedAmount" | "unpaidAmount">): ChargeStatus {
  return "Paid";
}
