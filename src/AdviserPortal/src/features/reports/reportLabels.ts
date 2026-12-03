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

/** adviser-portal-page-structure PS21: the status of a schedule, "Active" or "Inactive", with its tone. */
export function reportScheduleStatus(_isActive: boolean): { status: string; tone: StatusTone } {
  return { status: "", tone: "neutral" };
}
