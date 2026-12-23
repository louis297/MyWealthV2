import { Link } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { recordLinkClass } from "@/components/portal";
import { adviceRoute, recordRoute } from "@/features/advice/adviceParts";
import type { AdviceReviewReason } from "@/features/adviceReview/adviceReviewApi";
import { adviceClosedWords } from "@/features/adviceReview/adviceReviewLabels";
import { isComplianceOfficer } from "@/features/session/roles";
import { formatInstant } from "@/shared/time/instant";

/** The Review page of a Customer; `decisions` opens it with the past decisions shown. */
export function adviceReviewRoute(customerId: string, { decisions = false } = {}) {
  return adviceRoute(customerId, `/review${decisions ? "?decisions=open" : ""}`);
}

/** What a reason is about: the advice record, the account, or both; a dash for a reason about the Customer. */
export function ReasonAbout({ customerId, reason }: { customerId: string; reason: AdviceReviewReason }) {
  // adviser-portal-compliance-officer-accounts: the role has no tab Settings; it reads the advice on Holdings.
  const officer = isComplianceOfficer(useAppSelector((state) => state.session.currentUser?.role));
  const { adviceRecord, account } = reason;
  if (!adviceRecord && !account) {
    return <>—</>;
  }
  return (
    <span className="flex flex-col items-start gap-1">
      {adviceRecord ? (
        <Link to={recordRoute(customerId, adviceRecord.id)} className={recordLinkClass}>
          {adviceRecord.title}
        </Link>
      ) : null}
      {account ? (
        <Link to={`/accounts/${account.id}${officer ? "/holdings" : "/settings"}`} className={recordLinkClass}>
          {account.name}
        </Link>
      ) : null}
    </span>
  );
}

/** When a reason was raised and who raised it. */
export function raisedText(reason: AdviceReviewReason) {
  return `${formatInstant(reason.raisedAt)} by ${reason.raisedBy?.name ?? "the platform's check"}`;
}

/** How a reason was closed and when; one that a decision closed opens the decisions of the Customer. */
export function ClosedText({ customerId, reason }: { customerId: string; reason: AdviceReviewReason }) {
  const { kind, closed } = reason;
  if (!closed) {
    return null;
  }
  const words = adviceClosedWords(kind, closed);
  return (
    <span className="block text-xs break-words text-muted-foreground">
      {closed.decision ? (
        <Link to={adviceReviewRoute(customerId, { decisions: true })} className={recordLinkClass}>
          {words}
        </Link>
      ) : (
        words
      )}{" "}
      {formatInstant(closed.at)}
    </span>
  );
}
