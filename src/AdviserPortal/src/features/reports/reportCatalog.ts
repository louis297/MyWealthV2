import { useGetReportsQuery, type ReportCatalogItem, type ReportScope } from "@/features/reports/reportsApi";

/**
 * The reports a place lists: those of its scope and, with `withFirm` (a TenantAdmin on `/reports`), those of the firm
 * after them (adviser-portal-page-structure PS25). With `withBatches` too, the Customer-scoped reports that take a batch
 * come last (D121). The reports of the firm are read only with `withFirm`, those that take a batch only with
 * `withBatches`.
 */
export function useReportCatalog(scope: ReportScope, withFirm = false, withBatches = false) {
  const own = useGetReportsQuery({ scope });
  const firm = useGetReportsQuery({ scope: "Tenant" }, { skip: !withFirm });
  const batches = useGetReportsQuery({ scope: "Customer" }, { skip: !withBatches });
  const data: ReportCatalogItem[] | undefined = own.data
    ? [
        ...own.data.filter(runsByPerson),
        ...(withFirm ? (firm.data ?? []).filter((item) => item.scope === "Tenant") : []),
        ...(withBatches ? reportsWithBatch(batches.data) : []),
      ]
    : undefined;
  return { data, isLoading: own.isLoading, isError: own.isError, refetch: own.refetch };
}

/**
 * D128: a report a person runs or schedules. One made by an event only (the Trade Confirmation) is in no list of a
 * page: it is found on the trade.
 */
export function runsByPerson(item: ReportCatalogItem): boolean {
  return item.allowedTriggers.includes("manual") || item.allowedTriggers.includes("scheduled");
}

/** D128: a report made by an event, which has its own sentence in "Automatic reports". */
export function madeByEvent(item: ReportCatalogItem): boolean {
  return item.allowedTriggers.includes("event");
}

/** adviser-portal-fund-tax-statements TS33, TS35: the Fund Tax Statement, which a place knows by its code (point 12). */
export const fundTaxStatementCode = "customer-fund-tax-statement";

/** D121: a Customer-scoped report that takes a batch, made for the customers who have it on. */
export function takesBatch(item: ReportCatalogItem): boolean {
  return item.scope === "Customer" && item.everyCustomer === true;
}

/**
 * adviser-portal-fund-tax-statements TS35: whether a batch of this report is of a tax year, for every customer with a tax line in it. Its
 * `everyCustomer` is false: the flag says that a report takes a batch of a period and a schedule for every customer.
 */
export function takesTaxYearBatch(item: ReportCatalogItem): boolean {
  return item.scope === "Customer" && item.code === fundTaxStatementCode;
}

/** The Customer-scoped reports that are made by a batch on `/reports`: those of a period, then the one of a tax year. */
export function reportsWithBatch(reports: ReportCatalogItem[] | undefined): ReportCatalogItem[] {
  return [...(reports ?? []).filter(takesBatch), ...(reports ?? []).filter(takesTaxYearBatch)];
}

/** PS25, D121: whether a list has a report of the firm or one that takes a batch, and so the column For. */
export function hasFirmReport(reports: ReportCatalogItem[] | undefined): boolean {
  return (reports ?? []).some((item) => item.scope === "Tenant" || takesBatch(item) || takesTaxYearBatch(item));
}
