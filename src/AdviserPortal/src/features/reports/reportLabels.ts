import type { StatusTone } from "@/components/portal";

/** adviser-portal-page-pass "Tones": a run is at work until it has succeeded or failed. */
export function reportExecutionStatusTone(status: string): StatusTone {
  switch (status) {
    case "Succeeded":
      return "done";
    case "Failed":
      return "failed";
    default:
      return "progress";
  }
}
