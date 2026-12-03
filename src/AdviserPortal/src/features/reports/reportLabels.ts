import type { StatusTone } from "@/components/portal";

/** adviser-portal-page-pass "Tones": the tone of a report execution. */
export function reportExecutionStatusTone(_status: string): StatusTone {
  return "neutral";
}
