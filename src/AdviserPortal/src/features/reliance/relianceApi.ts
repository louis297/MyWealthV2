import type { PersonRef } from "@/features/dueDiligence/dueDiligenceApi";
import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

/** due-diligence-reliance §8.1: the end of an arrangement. */
export type ArrangementEnd = { on: string; by: PersonRef; at: string; note: string };

/** due-diligence-reliance §8.1: the item of an arrangement, of the list and of the read of one. */
export type RelianceArrangement = {
  id: string;
  direction: string;
  basis: string;
  firmName: string;
  country: string;
  countryName: string;
  registration: string | null;
  agreedOn: string;
  note: string | null;
  status: string;
  createdBy: PersonRef;
  createdAt: string;
  ended: ArrangementEnd | null;
  verificationsInForce: number;
  recordsAwaited: number;
  filesMade: number;
  rowVersion: string;
};

export type ArrangementsArgs = { direction?: string; status?: string; basis?: string; search?: string; page?: number; pageSize?: number };

/** adviser-portal-due-diligence-reliance "Calls": the list, with its filters, and the selects of the inward or outward ones in force. */
export function arrangementsQuery({ direction, status, basis, search, page, pageSize }: ArrangementsArgs) {
  const parts = [
    direction ? `direction=${direction}` : null,
    status ? `status=${status}` : null,
    basis ? `basis=${basis}` : null,
    search ? `search=${encodeURIComponent(search)}` : null,
    page ? `page=${page}` : null,
    `pageSize=${pageSize ?? 20}`,
  ].filter((part) => part !== null);
  return `/reliance-arrangements?${parts.join("&")}`;
}

/** due-diligence-reliance R8: the seven fields of a new arrangement. */
export type NewArrangementBody = {
  direction: string;
  basis: string;
  firmName: string;
  country: string;
  registration: string | null;
  agreedOn: string;
  note: string | null;
};

/** due-diligence-reliance R9: a change; the direction and the basis are fixed. */
export type ChangeArrangementBody = {
  firmName: string;
  country: string;
  registration: string | null;
  agreedOn: string;
  note: string | null;
  rowVersion: string;
};

/** due-diligence-reliance R10: an end. */
export type EndArrangementBody = { endedOn: string; note: string; rowVersion: string };

export const relianceApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getRelianceArrangements: builder.query<PagedList<RelianceArrangement>, ArrangementsArgs>({
      query: arrangementsQuery,
      providesTags: ["RelianceArrangements"],
    }),
    getRelianceArrangement: builder.query<RelianceArrangement, string>({
      query: (id) => `/reliance-arrangements/${id}`,
      providesTags: ["RelianceArrangements"],
    }),
    recordRelianceArrangement: builder.mutation<{ id: string }, NewArrangementBody>({
      query: (body) => ({ url: "/reliance-arrangements", method: "POST", body }),
      invalidatesTags: ["RelianceArrangements"],
    }),
    changeRelianceArrangement: builder.mutation<void, { id: string; body: ChangeArrangementBody }>({
      query: ({ id, body }) => ({ url: `/reliance-arrangements/${id}`, method: "PUT", body }),
      invalidatesTags: ["RelianceArrangements"],
    }),
    endRelianceArrangement: builder.mutation<void, { id: string; body: EndArrangementBody }>({
      query: ({ id, body }) => ({ url: `/reliance-arrangements/${id}/end`, method: "POST", body }),
      // An end may make records due for review at the next check (R21): the review is read again.
      invalidatesTags: ["RelianceArrangements", "Review", "ReviewReasons"],
    }),
  }),
});

export const {
  useGetRelianceArrangementsQuery,
  useGetRelianceArrangementQuery,
  useRecordRelianceArrangementMutation,
  useChangeRelianceArrangementMutation,
  useEndRelianceArrangementMutation,
} = relianceApi;
