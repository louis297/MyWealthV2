import type { StatusTone } from "@/components/portal";

/** adviser-portal-page-pass "Tones", a person: a customer, an adviser, the user of Profile. The server sends the status in camel case. */
export function personStatusTone(status: string): StatusTone {
  switch (status.toLowerCase()) {
    case "active":
      return "done";
    case "pendingactivation":
      return "progress";
    default:
      return "neutral";
  }
}
