import type { StatusTone } from "@/components/portal";
import type { AdvisoryFeeCharge } from "@/features/advisoryFees/advisoryFeesApi";

export type ChargeStatus = "Paid" | "Waived" | "Part paid, rest waived" | "Part paid" | "Unpaid";

/** FA21: the status of a charge, worked out in the page from its three amounts. */
export function chargeStatus(
  charge: Pick<AdvisoryFeeCharge, "collectedAmount" | "waivedAmount" | "unpaidAmount">,
): ChargeStatus {
  if (charge.unpaidAmount > 0) {
    return charge.collectedAmount > 0 ? "Part paid" : "Unpaid";
  }
  if (charge.waivedAmount > 0) {
    return charge.collectedAmount > 0 ? "Part paid, rest waived" : "Waived";
  }
  return "Paid";
}

/** adviser-portal-page-pass "Tones": an unpaid charge is collected when cash arrives, so nobody has to act. */
export function chargeStatusTone(status: ChargeStatus): StatusTone {
  switch (status) {
    case "Paid":
      return "done";
    case "Part paid":
    case "Unpaid":
      return "progress";
    default:
      return "neutral";
  }
}
