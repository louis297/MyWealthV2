import type { StatusTone } from "@/components/portal";

/** adviser-portal-page-pass "Tones", an account. */
export function accountStatusTone(status: string): StatusTone {
  return status === "Open" ? "done" : "neutral";
}
