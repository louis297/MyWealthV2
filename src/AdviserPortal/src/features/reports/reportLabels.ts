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
export function reportScheduleStatus(isActive: boolean): { status: string; tone: StatusTone } {
  return isActive ? { status: "Active", tone: "done" } : { status: "Inactive", tone: "neutral" };
}

/**
 * The parameters of a schedule or a run in words: the tax year, the day of a past balance, or the date range; for the
 * period of a Performance Report (D116) also "From <from>", and "Since the first day" for a snapshot of the Customer alone.
 */
export function parametersSummary(parameters: Record<string, unknown>): string | null {
  if (typeof parameters.taxYear === "number") {
    return `Tax year ${parameters.taxYear}`;
  }
  if (typeof parameters.date === "string") {
    return `At the end of ${parameters.date}`;
  }
  if (typeof parameters.from === "string" && typeof parameters.to === "string") {
    return `${parameters.from} to ${parameters.to}`;
  }
  if (typeof parameters.from === "string") {
    return `From ${parameters.from}`;
  }
  const keys = Object.keys(parameters);
  if (keys.length === 1 && keys[0] === "customerId") {
    return "Since the first day";
  }
  return null;
}

/** adviser-portal-page-structure PS25: whom a report of `/reports` is for, by its scope. */
export function reportFor(scope: string): string {
  return scope === "Tenant" ? "The firm" : "An adviser's book";
}

/** D119: the parameters of a schedule in words, a schedule period by its name. */
export function scheduleParametersSummary(_code: string | undefined, _parameters: Record<string, unknown>): string | null {
  return null;
}
