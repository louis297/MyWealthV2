import type { StatusTone } from "@/components/portal";
import { isSchedulePeriod, type SchedulePeriod } from "@/features/reports/cron";
import { fundTaxStatementCode } from "@/features/reports/reportCatalog";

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
  // adviser-portal-fund-pricing-errors PE37: no read gives an error by its id alone, so the days are not known here.
  if (typeof parameters.pricingErrorId === "string") {
    return "A pricing error";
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

/** D121, D122: whom a report of a list or a schedule is for; a report that takes a batch is for the customers who have
 * it on, and the Fund Tax Statement for who has a tax line (adviser-portal-fund-tax-statements TS35). */
export function reportForItem(item: { scope: string; code?: string; everyCustomer?: boolean }): string {
  if (item.scope === "Customer" && item.code === fundTaxStatementCode) {
    return "Every unit holder of the tax year";
  }
  return item.scope === "Customer" && item.everyCustomer ? "Customers who have it on" : reportFor(item.scope);
}

/** D123: the status of a report batch, as its badge says it, with its tone. */
export function reportBatchStatus(status: string): { status: string; tone: StatusTone } {
  switch (status) {
    case "Queued":
      return { status: "Waiting", tone: "progress" };
    case "Running":
      return { status: "Running", tone: "progress" };
    case "Completed":
      return { status: "Completed", tone: "done" };
    case "CompletedWithFailures":
      return { status: "Completed with failures", tone: "attention" };
    case "Failed":
      return { status: "Could not start", tone: "failed" };
    default:
      return { status, tone: "neutral" };
  }
}

/** D121, D124: whether a batch is still to be read again. */
export function isBatchActive(status: string | undefined): boolean {
  return status === "Queued" || status === "Running";
}

/** D119: the name of each schedule period in the form and in the table. */
export const schedulePeriodLabels: Record<SchedulePeriod, string> = {
  LastMonth: "Last month",
  LastQuarter: "Last quarter",
  LastHalfYear: "Last half year",
  LastYear: "Last year",
};

/** D119: the balances of the Adviser Balances Report at the end of a schedule period. */
export function balancesAtEndOf(period: SchedulePeriod): string {
  return `At the end of ${schedulePeriodLabels[period].toLowerCase()}`;
}

/**
 * D119: the parameters of a schedule in words. A schedule period is its name, and for the Adviser Balances Report the
 * balances at its end; a schedule with no period reads as a run does.
 */
export function scheduleParametersSummary(code: string | undefined, parameters: Record<string, unknown>): string | null {
  if (code === dueDiligenceRegisterCode) {
    return registerParametersSummary(parameters);
  }
  if ("period" in parameters) {
    if (!isSchedulePeriod(parameters.period)) {
      return null;
    }
    return code === "adviser-balances" ? balancesAtEndOf(parameters.period) : schedulePeriodLabels[parameters.period];
  }
  return parametersSummary(parameters);
}

/** D132: the report whose parameters name the last day of a counting year, or none for the day before the run. */
export const dueDiligenceRegisterCode = "due-diligence-register";

/** D132: the year of a schedule or a run of the Due Diligence Register in words. */
export function registerParametersSummary(parameters: Record<string, unknown>): string {
  return typeof parameters.to === "string" ? `Year to ${parameters.to}` : "Year to the day before the run";
}
