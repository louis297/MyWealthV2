import type { FileCall } from "@/features/dueDiligence/documentFiles";

/** fund-tax-statements R39: what makes a file of each kind. */
export type FileRequest =
  | { kind: "PeriodicReturn"; fundTaxQuarterId: string }
  | { kind: "InvestorCertificates" | "AnnualReconciliation"; taxYear: number };

export async function makeInlandRevenueFile(_fundId: string, _body: FileRequest): Promise<FileCall<ArrayBuffer>> {
  return { ok: false, status: 0, errorKeys: [] };
}

export function inlandRevenueFileName(_kind: FileRequest["kind"], _symbol: string, _periodEnd: string): string {
  return "";
}
