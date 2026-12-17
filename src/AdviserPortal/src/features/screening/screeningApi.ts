import { dueDiligencePath, type PersonRef } from "@/features/dueDiligence/dueDiligenceApi";
import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

/** due-diligence-screening §8.1: the name and the date of birth a screening screened. */
export type Screened = { firstName: string | null; middleNames: string | null; familyName: string; dateOfBirth: string };

/** §8.1: a screening. `hits` is on the screening read, `results` on the list of R43. */
export type ScreeningItem = {
  id: string;
  party: string;
  kind: string;
  status: string;
  trigger: string | null;
  screened: Screened;
  submission: number;
  coversParticulars: boolean;
  connection: string | null;
  requestedAt: string;
  requestedBy: PersonRef | null;
  attempts: number;
  lastAttemptAt: string | null;
  lastFailure: string | null;
  answeredAt: string | null;
  reference: string | null;
  moreHits: boolean;
  searched: string | null;
  searchedOn: string | null;
  searchedBy: PersonRef | null;
  hits?: string[];
  results?: ScreeningResult[];
};

/** R43: what an answer carried for a hit, as it was. */
export type ScreeningResult = {
  hit: string;
  kind: string;
  name: string;
  dateOfBirth: string | null;
  country: string | null;
  listName: string;
  detail: string | null;
  score: number | null;
};

/** R30: an action on a hit; `by` is null for a reopening by an answer (R31). */
export type ScreeningHitAction = { action: string; by: PersonRef | null; at: string; note: string | null };

/** §8.1: a hit. `actions` is left out on the list of the firm (R44), where `customer` is set. */
export type ScreeningHit = {
  id: string;
  party: string;
  kind: string;
  source: string;
  name: string;
  dateOfBirth: string | null;
  country: string | null;
  countryName: string | null;
  listName: string;
  detail: string | null;
  score: number | null;
  status: string;
  firstSeenAt: string;
  lastSeenAt: string;
  inLatestAnswer: boolean | null;
  restriction: string | null;
  rowVersion: string;
  actions?: ScreeningHitAction[];
  customer?: PersonRef;
};

/** R42: one party of the record. */
export type ScreeningParty = {
  underDueDiligence: boolean;
  id: string;
  screened: boolean;
  covering: ScreeningItem | null;
  pending: ScreeningItem | null;
  hits: ScreeningHit[];
};

/** R42: `GET …/due-diligence/screening`. */
export type ScreeningRead = {
  provider: { connection: string; country: string | null; countryName: string | null } | null;
  approvalWaits: boolean;
  repeatDays: number | null;
  screened: boolean;
  parties: ScreeningParty[];
};

/** The four actions on a hit (R26 to R29). */
export type HitAction = "match" | "dismiss" | "confirm" | "reopen";

/** R15: an entry of an own search. */
export type OwnSearchEntry = {
  kind: string;
  name: string;
  listName: string;
  detail: string;
  dateOfBirth: string | null;
  country: string | null;
};

export type OwnSearchBody = { searched: string; searchedOn: string; hits: OwnSearchEntry[]; rowVersion: string | null };

/** R44: the filters of the list of the firm's hits, as sent. */
export type ScreeningHitsArgs = { status?: string; kind?: string; page?: number; pageSize?: number };

/** adviser-portal-due-diligence-screening "Calls": the filters are sent as written, a comma and all. */
export function screeningHitsQuery({ status, kind, page, pageSize }: ScreeningHitsArgs) {
  const parts = [
    status ? `status=${status}` : null,
    kind ? `kind=${kind}` : null,
    page ? `page=${page}` : null,
    `pageSize=${pageSize ?? 20}`,
  ].filter((part) => part !== null);
  return `/screening-hits?${parts.join("&")}`;
}

/** A write of a screening or a hit changes the screening read, the record, which carries `screening`, and the list. */
function screeningTags(customerId: string) {
  return [
    { type: "Screening" as const, id: customerId },
    { type: "DueDiligence" as const, id: customerId },
    "ScreeningHits" as const,
  ];
}

export const screeningApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getScreening: builder.query<ScreeningRead, string>({
      query: (customerId) => `${dueDiligencePath(customerId)}/screening`,
      providesTags: (_result, _error, customerId) => [{ type: "Screening", id: customerId }],
    }),
    getScreenings: builder.query<PagedList<ScreeningItem>, { customerId: string; page: number }>({
      query: ({ customerId, page }) => `${dueDiligencePath(customerId)}/screenings?page=${page}&pageSize=20`,
      providesTags: (_result, _error, args) => [{ type: "Screening", id: args.customerId }],
    }),
    getScreeningHits: builder.query<PagedList<ScreeningHit>, ScreeningHitsArgs>({
      query: screeningHitsQuery,
      providesTags: ["ScreeningHits"],
    }),
    requestScreening: builder.mutation<{ id: string }, { customerId: string; partyId: string; rowVersion: string | null }>({
      query: ({ customerId, partyId, rowVersion }) => ({
        url: `${dueDiligencePath(customerId)}/parties/${partyId}/screenings/request`,
        method: "POST",
        body: { rowVersion },
      }),
      invalidatesTags: (_result, _error, args) => screeningTags(args.customerId),
    }),
    recordOwnSearch: builder.mutation<{ id: string }, { customerId: string; partyId: string; body: OwnSearchBody }>({
      query: ({ customerId, partyId, body }) => ({
        url: `${dueDiligencePath(customerId)}/parties/${partyId}/screenings`,
        method: "POST",
        body,
      }),
      invalidatesTags: (_result, _error, args) => screeningTags(args.customerId),
    }),
    /** R26 to R30; a match of a `Sanctions` hit also sets a restriction (R36), so the Customer is read again. */
    hitAction: builder.mutation<
      void,
      { customerId: string; hitId: string; action: HitAction; kind: string; note: string | null; rowVersion: string }
    >({
      query: ({ customerId, hitId, action, note, rowVersion }) => ({
        url: `${dueDiligencePath(customerId)}/hits/${hitId}/${action}`,
        method: "POST",
        body: note === null ? { rowVersion } : { note, rowVersion },
      }),
      invalidatesTags: (_result, error, args) =>
        !error && args.action === "match" && args.kind === "Sanctions"
          ? [
              ...screeningTags(args.customerId),
              { type: "Customer" as const, id: args.customerId },
              "Customer" as const,
              { type: "Restriction" as const, id: args.customerId },
            ]
          : screeningTags(args.customerId),
    }),
  }),
});

export const {
  useGetScreeningQuery,
  useGetScreeningsQuery,
  useGetScreeningHitsQuery,
  useRequestScreeningMutation,
  useRecordOwnSearchMutation,
  useHitActionMutation,
} = screeningApi;
