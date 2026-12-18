import { Link } from "react-router";
import { recordLinkClass } from "@/components/portal";
import { dueDiligenceRoute } from "@/features/dueDiligence/dueDiligenceParts";
import type { ReviewReason } from "@/features/review/reviewApi";

/**
 * adviser-portal-due-diligence-reliance "A review reason of an ended arrangement": from the detail of a reason of the
 * kind `RelianceEnded`, the page of the arrangement and the tab Due diligence of the Customer.
 */
export function RelianceEndedLinks({ customerId, reason }: { customerId: string; reason: Pick<ReviewReason, "detail"> }) {
  const arrangement = (reason.detail as Record<string, unknown> | null)?.arrangement;
  return (
    <>
      {typeof arrangement === "string" ? (
        <Link to={`/reliance-arrangements/${arrangement}`} className={recordLinkClass}>
          Arrangement
        </Link>
      ) : null}
      <Link to={dueDiligenceRoute(customerId)} className={recordLinkClass}>
        Evidence
      </Link>
    </>
  );
}
