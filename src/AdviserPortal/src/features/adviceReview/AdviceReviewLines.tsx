import { useId } from "react";
import { Link } from "react-router";
import { Muted, recordLinkClass } from "@/components/portal";
import { Part } from "@/features/advice/adviceParts";
import { type AdviceReviewReason, useGetAdviceReviewQuery } from "@/features/adviceReview/adviceReviewApi";
import { adviceReasonWords, countOf } from "@/features/adviceReview/adviceReviewLabels";
import { adviceReviewRoute } from "@/features/adviceReview/adviceReviewParts";
import { formatInstant } from "@/shared/time/instant";
import { cn } from "cn";

// adviser-portal-advice-records "The review of advice": what the pages beside the Review page say of it. Each reads the
// one review of the Customer. The lines on a record, a form and an account are an addition to their page, so they say
// nothing while the read has no answer.

function useReview(customerId: string) {
  return useGetAdviceReviewQuery({ customerId }, { skip: !customerId, refetchOnMountOrArgChange: true });
}

function ReviewLink({ customerId, children = "Review of the advice" }: { customerId: string; children?: string }) {
  return (
    <Link to={adviceReviewRoute(customerId)} className={recordLinkClass}>
      {children}
    </Link>
  );
}

function ReasonList({ reasons, labelledBy }: { reasons: AdviceReviewReason[]; labelledBy?: string }) {
  return (
    <ul className="list-disc pl-5 text-sm" aria-labelledby={labelledBy}>
      {reasons.map((reason) => (
        <li key={reason.id} className="break-words">
          {adviceReasonWords(reason)}
        </li>
      ))}
    </ul>
  );
}

/** AR34: the line above the sections of the tab Advice. */
export function AdviceReviewLine({ customerId }: { customerId: string }) {
  const { data: review, isError } = useReview(customerId);
  if (!review) {
    return <Muted>{isError ? "The review of the advice could not be read." : "Loading…"}</Muted>;
  }
  return (
    <p className="flex flex-wrap items-baseline gap-x-3 gap-y-1 text-sm">
      <span
        data-tone={review.due ? "attention" : "neutral"}
        className={cn(review.due && "rounded-md bg-status-attention px-2 py-0.5 text-status-attention-foreground")}
      >
        {review.due && review.dueSince
          ? `Due for advice review since ${formatInstant(review.dueSince)}: ${countOf(review.reasons.length, "open reason")}.`
          : "Not due for advice review."}
      </span>
      <ReviewLink customerId={customerId}>Review</ReviewLink>
    </p>
  );
}

/** AR39: the days of a record that is looked at, and the open reasons about it. */
export function RecordReview({ customerId, recordId }: { customerId: string; recordId: string }) {
  const { data: review } = useReview(customerId);
  const record = review?.records.find((item) => item.id === recordId);
  if (!review || !record) {
    return null;
  }
  const reasons = review.reasons.filter((reason) => reason.adviceRecord?.id === recordId);
  return (
    <Part title="Review">
      <p className="text-sm">
        {`Last looked at ${record.lastReviewedOn}.${record.nextReviewOn ? ` Next review on ${record.nextReviewOn}.` : ""}`}
      </p>
      {reasons.length > 0 ? <ReasonList reasons={reasons} /> : null}
      <p className="text-sm">
        <ReviewLink customerId={customerId} />
      </p>
    </Part>
  );
}

/** advice-review R26: whether the give of a record that replaces `replaces` closes a reason. */
function isClosedByGive(reason: AdviceReviewReason, replaces: string | null) {
  if (!reason.adviceRecord) {
    // A reason about an account alone stays; one about the customer goes.
    return reason.account === null;
  }
  // AdviceNotInForce is about an account and only names the record (R19).
  return reason.adviceRecord.id === replaces && reason.kind !== "AdviceNotInForce";
}

/** AR39: how many open reasons the give of this record closes, when there are any. */
export function GiveCloses({ customerId, replaces }: { customerId: string; replaces: string | null }) {
  const { data: review } = useReview(customerId);
  const closed = (review?.reasons ?? []).filter((reason) => isClosedByGive(reason, replaces)).length;
  return closed === 0 ? null : (
    <div className="flex flex-wrap gap-x-3 text-sm">
      <p>{`Giving this record closes ${countOf(closed, "open review reason")}.`}</p>
      <ReviewLink customerId={customerId} />
    </div>
  );
}

/** AR40: the open reasons about the assignment of an account. */
export function AssignmentReasons({ customerId, accountId }: { customerId: string; accountId: string }) {
  const id = useId();
  const { data: review } = useReview(customerId);
  const reasons = (review?.reasons ?? []).filter((reason) => reason.account?.id === accountId);
  return reasons.length === 0 ? null : (
    <div className="flex flex-col gap-1">
      <p id={id} className="text-sm font-medium">
        Open review reasons
      </p>
      <ReasonList reasons={reasons} labelledBy={id} />
      <p className="text-sm">
        <ReviewLink customerId={customerId} />
      </p>
    </div>
  );
}
