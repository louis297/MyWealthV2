import { useGetReportsQuery, type ReportCatalogItem, type ReportScope } from "@/features/reports/reportsApi";

/**
 * The reports a place lists: those of its scope and, with `withFirm` (a TenantAdmin on `/reports`), those of the firm
 * after them (adviser-portal-page-structure PS25). The reports of the firm are read only with `withFirm`.
 */
export function useReportCatalog(scope: ReportScope, withFirm = false) {
  const own = useGetReportsQuery({ scope });
  const firm = useGetReportsQuery({ scope: "Tenant" }, { skip: !withFirm });
  const data: ReportCatalogItem[] | undefined = own.data
    ? [...own.data, ...(withFirm ? (firm.data ?? []).filter((item) => item.scope === "Tenant") : [])]
    : undefined;
  return { data, isLoading: own.isLoading, isError: own.isError, refetch: own.refetch };
}

/** PS25: whether a list has a report of the firm, and so the column For. */
export function hasFirmReport(reports: ReportCatalogItem[] | undefined): boolean {
  return (reports ?? []).some((item) => item.scope === "Tenant");
}
