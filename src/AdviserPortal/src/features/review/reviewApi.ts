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
