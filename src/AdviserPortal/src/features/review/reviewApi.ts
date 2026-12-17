import { dueDiligencePath, type PersonRef } from "@/features/dueDiligence/dueDiligenceApi";
import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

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

/** The reads the review of a record changes: the review and its lists. */
export function reviewTags(customerId: string) {
  return [{ type: "Review" as const, id: customerId }];
}

/** R39: the filters of the list of the firm's reasons, as sent. */
export type ReviewReasonsArgs = { status?: string; kind?: string; page?: number; pageSize?: number };

/** adviser-portal-due-diligence-review "Calls": the list of the firm, and the count with `status=Open&pageSize=1`. */
export function reviewReasonsQuery({ status, kind, page, pageSize }: ReviewReasonsArgs) {
  const parts = [
    status ? `status=${status}` : null,
    kind ? `kind=${kind}` : null,
    page ? `page=${page}` : null,
    `pageSize=${pageSize ?? 20}`,
  ].filter((part) => part !== null);
  return `/review-reasons?${parts.join("&")}`;
}

export const reviewApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getReview: builder.query<ReviewRead, string>({
      query: (customerId) => `${dueDiligencePath(customerId)}/review`,
      providesTags: (_result, _error, customerId) => reviewTags(customerId),
    }),
    getRecordReasons: builder.query<PagedList<ReviewReason>, { customerId: string; status: string; page: number }>({
      query: ({ customerId, status, page }) =>
        `${dueDiligencePath(customerId)}/review/reasons?status=${status}&page=${page}&pageSize=20`,
      providesTags: (_result, _error, args) => reviewTags(args.customerId),
    }),
    getNoUpdateDecisions: builder.query<PagedList<NoUpdateDecision>, { customerId: string; page: number }>({
      query: ({ customerId, page }) => `${dueDiligencePath(customerId)}/review/decisions?page=${page}&pageSize=20`,
      providesTags: (_result, _error, args) => reviewTags(args.customerId),
    }),
    getReviewReasons: builder.query<PagedList<ReviewReason>, ReviewReasonsArgs>({
      query: reviewReasonsQuery,
      providesTags: ["ReviewReasons"],
    }),
  }),
});

export const { useGetReviewReasonsQuery, useGetReviewQuery, useGetRecordReasonsQuery, useGetNoUpdateDecisionsQuery } = reviewApi;
