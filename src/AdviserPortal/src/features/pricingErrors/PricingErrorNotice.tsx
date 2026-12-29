import { useAppSelector } from "@/app/hooks";
import { TradeDocumentItem } from "@/features/reports/TradeDocuments";
import type { TradeDocument } from "@/features/reports/reportsApi";
import { isComplianceOfficer, roles } from "@/features/session/roles";

/** PE23: the Pricing Error Notice of an account, drawn as a trade document. The download answers a ComplianceOfficer with 403
 * (compliance-role R9), so the role reads its state. */
export function PricingErrorNotice({ document }: { document: TradeDocument | null }) {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  return document ? (
    <TradeDocumentItem name="Notice" document={document} tenantAdmin={role === roles.tenantAdmin} mayDownload={!isComplianceOfficer(role)} />
  ) : null;
}
