import { type FileCall, refusal } from "@/features/dueDiligence/documentFiles";

/** fund-tax-statements R39: what makes a file of each kind. */
export type FileRequest =
  | { kind: "PeriodicReturn"; fundTaxQuarterId: string }
  | { kind: "InvestorCertificates" | "AnnualReconciliation"; taxYear: number };

/**
 * `POST …/inland-revenue-files`: the bytes of a file, which hold IRD numbers in full. It is a call of its own and not a read of the
 * store, so nothing of the file stays in the portal once the save has started, as of a due diligence file.
 */
export async function makeInlandRevenueFile(fundId: string, body: FileRequest): Promise<FileCall<ArrayBuffer>> {
  const response = await fetch(`/api/managed-funds/${fundId}/inland-revenue-files`, {
    method: "POST",
    credentials: "include",
    cache: "no-store",
    headers: { "Content-Type": "application/json", "X-MyWealth-Request": "1", Accept: "text/csv, application/json" },
    body: JSON.stringify(body),
  });
  return response.ok ? { ok: true, value: await response.arrayBuffer() } : refusal(response);
}

const layouts: Record<FileRequest["kind"], string> = { PeriodicReturn: "IR852", AnnualReconciliation: "IR853", InvestorCertificates: "IR854" };

/** The name that fund-tax-statements R34 gives the file. The BFF's proxy passes no `Content-Disposition`, so the portal sets it (point 3). */
export function inlandRevenueFileName(kind: FileRequest["kind"], symbol: string, periodEnd: string): string {
  return `${layouts[kind]}-${symbol.replace(/[^A-Za-z0-9]/g, "")}-${periodEnd.replaceAll("-", "")}.csv`;
}
