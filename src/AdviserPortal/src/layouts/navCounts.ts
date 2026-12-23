import { useGetAdviceReviewReasonsQuery } from "@/features/adviceReview/adviceReviewApi";
import { useGetAdjustmentRequestsQuery } from "@/features/adjustmentRequests/adjustmentRequestsApi";
import { useGetCustodyMovementsQuery } from "@/features/custodyMovements/custodyMovementsApi";
import { useGetCustomersQuery } from "@/features/customers/customersApi";
import { useGetInKindTransfersQuery } from "@/features/inKindTransfers/inKindTransfersApi";
import { useGetMonitoringAlertsQuery } from "@/features/monitoring/monitoringApi";
import { useGetReviewReasonsQuery } from "@/features/review/reviewApi";
import { useGetScreeningHitsQuery } from "@/features/screening/screeningApi";
import { hitsToDecideStatus } from "@/features/screening/screeningLabels";
import {
  canApproveInKindTransfers,
  canManageAdjustments,
  canManageCustodyMovements,
  canReadAdvice,
  canReadReviewReasons,
} from "@/features/session/roles";
import type { NavCount } from "@/layouts/navGroups";

/** Who sees each count of the nav (Dashboard contract D88, D90, D103; DD24). An item may be shown to a role that sees no count. */
export const navCountVisible: Record<NavCount, (role: string | null | undefined, compliancePermissions?: boolean) => boolean> = {
  // DD24; compliance-role R24: the count is for a holder of the compliance permissions, whatever the role.
  dueDiligence: (_role, compliancePermissions) => compliancePermissions === true,
  // adviser-portal-due-diligence-screening: the hits not decided, for the same callers.
  screeningHits: (_role, compliancePermissions) => compliancePermissions === true,
  // adviser-portal-due-diligence-review point 3: the open reasons, for every role that sees the item, an Adviser too.
  reviewReasons: canReadReviewReasons,
  // adviser-portal-account-monitoring AM2: the open alerts, for a holder of the compliance permissions.
  monitoringAlerts: (_role, compliancePermissions) => compliancePermissions === true,
  // adviser-portal-advice-records AR32: the open advice review reasons, for every role that sees the item.
  adviceReviews: canReadAdvice,
  transfers: canApproveInKindTransfers,
  custodyMovements: canManageCustodyMovements,
  adjustments: canManageAdjustments,
};

/** One count: its number once the call has answered, or that the call failed. */
export type NavCountState = { count: number | undefined; failed: boolean };

/**
 * The eight counts of the nav, each a list call with `pageSize=1` that is skipped for a role that sees no count. The
 * shell and the Waiting for someone panel of the Dashboard both read them here, with the same arguments, so the store
 * answers both from one request (adviser-portal-dashboard-work-first WF7).
 */
export function useNavCounts(role: string | null | undefined, compliancePermissions?: boolean): Record<NavCount, NavCountState> {
  // DD24: the due diligence records waiting for a decision, a first submission or a change (due-diligence-decision R48).
  const dueDiligence = useGetCustomersQuery(
    { dueDiligenceSubmissionStatus: "Submitted", pageSize: 1 },
    { skip: !navCountVisible.dueDiligence(role, compliancePermissions) },
  );
  // adviser-portal-due-diligence-screening SC2: the hits that are not decided (due-diligence-screening R44).
  const screeningHits = useGetScreeningHitsQuery(
    { status: hitsToDecideStatus, pageSize: 1 },
    { skip: !navCountVisible.screeningHits(role, compliancePermissions) },
  );
  // adviser-portal-due-diligence-review RV2: the open reasons the caller reads (due-diligence-review R38, R39).
  const reviewReasons = useGetReviewReasonsQuery(
    { status: "Open", pageSize: 1 },
    { skip: !navCountVisible.reviewReasons(role, compliancePermissions) },
  );
  // adviser-portal-account-monitoring AM2: the open alerts (account-monitoring R34).
  const monitoringAlerts = useGetMonitoringAlertsQuery(
    { status: "Open", pageSize: 1 },
    { skip: !navCountVisible.monitoringAlerts(role, compliancePermissions) },
  );
  // adviser-portal-advice-records AR32: the open advice review reasons the caller reads (advice-review R40, R43).
  const adviceReviews = useGetAdviceReviewReasonsQuery(
    { status: "Open", pageSize: 1 },
    { skip: !navCountVisible.adviceReviews(role, compliancePermissions) },
  );
  // D88: the transfers waiting for approval.
  const transfers = useGetInKindTransfersQuery(
    { status: "Requested", pageSize: 1 },
    { skip: !navCountVisible.transfers(role) },
  );
  // D90: the custody movements in suspense.
  const custodyMovements = useGetCustodyMovementsQuery(
    { status: "Unmatched", pageSize: 1 },
    { skip: !navCountVisible.custodyMovements(role) },
  );
  // D103: the adjustments waiting for approval.
  const adjustments = useGetAdjustmentRequestsQuery(
    { status: "Requested", pageSize: 1 },
    { skip: !navCountVisible.adjustments(role) },
  );

  return {
    dueDiligence: { count: dueDiligence.data?.totalCount, failed: dueDiligence.isError },
    screeningHits: { count: screeningHits.data?.totalCount, failed: screeningHits.isError },
    reviewReasons: { count: reviewReasons.data?.totalCount, failed: reviewReasons.isError },
    monitoringAlerts: { count: monitoringAlerts.data?.totalCount, failed: monitoringAlerts.isError },
    adviceReviews: { count: adviceReviews.data?.totalCount, failed: adviceReviews.isError },
    transfers: { count: transfers.data?.totalCount, failed: transfers.isError },
    custodyMovements: { count: custodyMovements.data?.totalCount, failed: custodyMovements.isError },
    adjustments: { count: adjustments.data?.totalCount, failed: adjustments.isError },
  };
}
