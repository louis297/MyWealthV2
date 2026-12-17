import type { PersonRef } from "@/features/dueDiligence/dueDiligenceApi";

/** due-diligence-review §8.1: how a closed reason was closed. */
export type ReasonClosed = {
  how: string;
  by: PersonRef;
  at: string;
  submission: number | null;
  decision: string | null;
};

/** due-diligence-review §8.1: a reason item. `customer` is set on the list of the firm (R39). */
export type ReviewReason = {
  id: string;
  kind: string;
  status: string;
  raisedAt: string;
  raisedBy: PersonRef | null;
  note: string | null;
  submission: number;
  detail: Record<string, string | null> | null;
  answeredBy: number | null;
  closed: ReasonClosed | null;
  customer?: PersonRef;
};

/** R18: an expired document a verification of the approval rests on. */
export type ExpiredDocument = { id: string; party: string; type: string; expiryDate: string };

/** R35: `GET …/due-diligence/review`. `nextReviewOn` is left out for a caller who does not hold `due-diligence.approve`. */
export type ReviewRead = {
  approved: number | null;
  due: boolean;
  dueSince: string | null;
  lastReviewedAt: string | null;
  nextReviewOn?: string | null;
  checkedAt: string | null;
  reasons: ReviewReason[];
  expiredDocuments: ExpiredDocument[];
};

/** R37: a no-update decision; `note` is left out for a caller who does not hold `due-diligence.approve`. */
export type NoUpdateDecision = {
  id: string;
  by: PersonRef;
  at: string;
  submission: number;
  reasons: string[];
  note?: string;
};
