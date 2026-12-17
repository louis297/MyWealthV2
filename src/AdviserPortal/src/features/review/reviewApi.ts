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

/** A reason raised or closed changes the review, the record, the Customer's item and list, and the count. */
function writeTags(customerId: string) {
  return [
    ...reviewTags(customerId),
    { type: "DueDiligence" as const, id: customerId },
    { type: "Customer" as const, id: customerId },
    "Customer" as const,
    "ReviewReasons" as const,
  ];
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
    /** R21: a check writes what the daily check would write; the review, the record and the count are read again. */
    checkReview: builder.mutation<void, string>({
      query: (customerId) => ({ url: `${dueDiligencePath(customerId)}/review/check`, method: "POST" }),
      invalidatesTags: (_result, _error, customerId) => [
        ...reviewTags(customerId),
        { type: "DueDiligence" as const, id: customerId },
        "ReviewReasons" as const,
      ],
    }),
    /** R16: a reason by hand; the review, the record, the Customer item, which carries reviewDue, and the count. */
    raiseReason: builder.mutation<{ id: string }, { customerId: string; note: string }>({
      query: ({ customerId, note }) => ({ url: `${dueDiligencePath(customerId)}/review/reasons`, method: "POST", body: { note } }),
      invalidatesTags: (_result, _error, args) => writeTags(args.customerId),
    }),
    /** R25: closes the named reasons; the same reads as a reason raised. */
    decideNoUpdate: builder.mutation<{ id: string }, { customerId: string; reasons: string[]; note: string }>({
      query: ({ customerId, reasons, note }) => ({
        url: `${dueDiligencePath(customerId)}/review/no-update`,
        method: "POST",
        body: { reasons, note },
      }),
      invalidatesTags: (_result, _error, args) => writeTags(args.customerId),
    }),
  }),
});

export const {
  useGetReviewReasonsQuery,
  useGetReviewQuery,
  useGetRecordReasonsQuery,
  useGetNoUpdateDecisionsQuery,
  useCheckReviewMutation,
  useRaiseReasonMutation,
  useDecideNoUpdateMutation,
} = reviewApi;
