import { useAppSelector } from "@/app/hooks";
import { useGetTenantByCodeQuery } from "@/shared/api/api";
import { isTaxYearClosed, taxYearLabel } from "@/shared/time/taxYears";

/**
 * adviser-portal-closed-tax-year "A closed tax year in the portal": the close date of the caller's Tenant, read again
 * each time the tax year form is shown (TY1). `known` is false while the read has not answered and when it failed: the
 * form then shows no mark and no line (TY6).
 */
export function useFreshCloseDate(): { known: boolean; closedThrough: string | null } {
  const tenantCode = useAppSelector((state) => state.session.currentUser?.tenantCode);
  const query = useGetTenantByCodeQuery(tenantCode ?? "", { skip: !tenantCode, refetchOnMountOrArgChange: true });
  const tenant = query.isFetching || query.isError ? undefined : query.currentData;
  return { known: tenant !== undefined, closedThrough: tenant?.closedThrough ?? null };
}

/** TY2: the label of an option, with ", closed" for a closed tax year. */
export function taxYearOptionLabel(taxYear: number, closedThrough: string | null): string {
  return isTaxYearClosed(taxYear, closedThrough) ? `${taxYearLabel(taxYear)}, closed` : taxYearLabel(taxYear);
}

/** TY3: the line under the select about the selected tax year. */
export function closedTaxYearLine(taxYear: number, closedThrough: string | null): string {
  if (closedThrough !== null && isTaxYearClosed(taxYear, closedThrough)) {
    return `Tax year ${taxYear} is closed: the ledger is closed through ${closedThrough} UTC. While it stays closed, no transaction of this tax year can be entered, changed in date or reversed. The report says so.`;
  }
  const later = "A report made later can differ, when a transaction is entered, changed in date or reversed. The report says so.";
  return closedThrough === null
    ? `Tax year ${taxYear} is not closed: no period is closed. ${later}`
    : `Tax year ${taxYear} is not closed: the ledger is closed through ${closedThrough} UTC, and this tax year ends on 31 March ${taxYear}. ${later}`;
}
