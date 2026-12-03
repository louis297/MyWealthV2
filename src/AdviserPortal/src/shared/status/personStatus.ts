import type { StatusTone } from "@/components/portal";

/** adviser-portal-page-pass "Tones", a person: a customer, an adviser, the user of Profile. */
export function personStatusTone(_status: string): StatusTone {
  return "neutral";
}
