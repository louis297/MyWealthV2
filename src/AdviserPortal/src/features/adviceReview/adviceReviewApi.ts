import type { PersonRef } from "@/features/dueDiligence/dueDiligenceApi";

/** advice-review §8.1: how a closed reason was closed. `by.id` is `null` for a person of no firm. */
export type AdviceReasonClosed = {
  how: string;
  by: { id: string | null; name: string };
  at: string;
  /** The record that was given, for `NewAdvice`. */
  adviceRecord: { id: string; title: string } | null;
  /** The no-new-advice decision, for `Decision`. */
  decision: string | null;
};

/** The facts of a reason, by its kind (advice-review §4.3); a page reads the ones its words name. */
export type AdviceReasonDetail = {
  dueOn?: string;
  statedOn?: string;
  fromVersion?: number | null;
  toVersion?: number;
  /** One profile for `RiskProfileChanged`, a list of names for `SuitedProfilesChanged`. */
  from?: string | string[] | null;
  to?: string | string[] | null;
  assessment?: string | null;
  recommendation?: string;
  portfolio?: { id: string; name: string };
};

/** advice-review §8.1: a reason item. `customer` is set on the list of the firm (R40). */
export type AdviceReviewReason = {
  id: string;
  kind: string;
  status: string;
  raisedAt: string;
  raisedBy: PersonRef | null;
  note: string | null;
  adviceRecord: { id: string; title: string; givenOn: string | null } | null;
  account: { id: string; name: string } | null;
  detail: AdviceReasonDetail | null;
  closed: AdviceReasonClosed | null;
  customer?: PersonRef;
};
