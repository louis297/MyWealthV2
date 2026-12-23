import type { PersonRef } from "@/features/dueDiligence/dueDiligenceApi";
import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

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

/** advice-review R33, R37: a record that is looked at. */
export type ReviewedRecord = { id: string; title: string; givenOn: string; lastReviewedOn: string; nextReviewOn: string | null };

/** advice-review R37: `GET …/advice-review`. `reasons` are the open ones, the oldest first. */
export type AdviceReviewRead = {
  due: boolean;
  dueSince: string | null;
  checkedAt: string | null;
  lastDecisionAt: string | null;
  reasons: AdviceReviewReason[];
  records: ReviewedRecord[];
  riskProfile: { assessmentId: string; profile: string; statedOn: string; reviewOn: string | null } | null;
};

/** advice-review R39: a no-new-advice decision, with what it kept (R31). */
export type NoNewAdviceDecision = {
  id: string;
  by: { id: string | null; name: string };
  at: string;
  note: string;
  reasons: string[];
  factFindVersion: number | null;
  assessment: string | null;
};

/** advice-review R40: the filters of the list of the firm's reasons, as sent. */
export type AdviceReviewReasonsArgs = { status?: string; kind?: string; page?: number; pageSize?: number };

function reviewPath(customerId: string) {
  return `/users/customers/${customerId}/advice-review`;
}

/** The reads of the review of one Customer. */
const ofCustomer = (_result: unknown, _error: unknown, { customerId }: { customerId: string }) => [
  { type: "AdviceReview" as const, id: customerId },
];

/** A write of the review changes the reads of the Customer, the list of the firm and the count of the nav. */
const afterReviewWrite = (_result: unknown, _error: unknown, { customerId }: { customerId: string }) => [
  { type: "AdviceReview" as const, id: customerId },
  "AdviceReviewReasons" as const,
];

export const adviceReviewApi = api.injectEndpoints({
  endpoints: (builder) => ({
    /** The list of the firm, and the count of the nav with `status=Open&pageSize=1`. */
    getAdviceReviewReasons: builder.query<PagedList<AdviceReviewReason>, AdviceReviewReasonsArgs>({
      query: ({ status, kind, page, pageSize }) => {
        const params = new URLSearchParams();
        for (const [name, value] of Object.entries({ status, kind, page, pageSize: pageSize ?? 20 })) {
          if (value) {
            params.set(name, String(value));
          }
        }
        return `/advice-review-reasons?${params.toString()}`;
      },
      providesTags: ["AdviceReviewReasons"],
    }),
    getAdviceReview: builder.query<AdviceReviewRead, { customerId: string }>({
      query: ({ customerId }) => reviewPath(customerId),
      providesTags: ofCustomer,
    }),
    getClosedAdviceReasons: builder.query<PagedList<AdviceReviewReason>, { customerId: string; page: number }>({
      query: ({ customerId, page }) => `${reviewPath(customerId)}/reasons?status=Closed&page=${page}&pageSize=20`,
      providesTags: ofCustomer,
    }),
    getNoNewAdviceDecisions: builder.query<PagedList<NoNewAdviceDecision>, { customerId: string; page: number }>({
      query: ({ customerId, page }) => `${reviewPath(customerId)}/decisions?page=${page}&pageSize=20`,
      providesTags: ofCustomer,
    }),
    /** R24: writes what the daily check would write. */
    checkAdviceReview: builder.mutation<void, { customerId: string }>({
      query: ({ customerId }) => ({ url: `${reviewPath(customerId)}/check`, method: "POST" }),
      invalidatesTags: afterReviewWrite,
    }),
    raiseAdviceReason: builder.mutation<{ id: string }, { customerId: string; note: string }>({
      query: ({ customerId, note }) => ({ url: `${reviewPath(customerId)}/reasons`, method: "POST", body: { note } }),
      invalidatesTags: afterReviewWrite,
    }),
    /** R29, R31: closes the reasons it names, and keeps the working version of the fact find, which its reads say. */
    decideNoNewAdvice: builder.mutation<{ id: string }, { customerId: string; reasons: string[]; note: string }>({
      query: ({ customerId, reasons, note }) => ({ url: `${reviewPath(customerId)}/decisions`, method: "POST", body: { reasons, note } }),
      invalidatesTags: (result, error, args) => [
        ...afterReviewWrite(result, error, args),
        { type: "FactFind" as const, id: args.customerId },
      ],
    }),
  }),
});

export const {
  useGetAdviceReviewReasonsQuery,
  useGetAdviceReviewQuery,
  useGetClosedAdviceReasonsQuery,
  useGetNoNewAdviceDecisionsQuery,
  useCheckAdviceReviewMutation,
  useRaiseAdviceReasonMutation,
  useDecideNoNewAdviceMutation,
} = adviceReviewApi;
