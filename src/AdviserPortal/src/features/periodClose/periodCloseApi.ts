import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

/** period-close R30: one change of the close date. */
export type CloseDateChange = {
  id: string;
  kind: "Close" | "Reopen";
  closedThroughBefore: string | null;
  closedThroughAfter: string | null;
  note: string | null;
  changedBy: { id: string; name: string };
  changedAt: string;
};

/** period-close R8: the body has no `tenantId`; the request has no `Idempotency-Key` (R12). */
export type ChangeCloseDateBody = {
  closedThrough: string | null;
  note: string | null;
};

export const periodCloseApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getCloseDateChanges: builder.query<PagedList<CloseDateChange>, { page: number; pageSize: number }>({
      query: ({ page, pageSize }) => `/period-close/changes?page=${page}&pageSize=${pageSize}`,
      providesTags: ["CloseDateChange"],
    }),
    changeCloseDate: builder.mutation<{ id: string }, ChangeCloseDateBody>({
      query: (body) => ({ url: "/period-close/changes", method: "POST", body }),
      // adviser-portal-period-close CL6: the Tenant item and the list are read again.
      invalidatesTags: ["Tenant", "CloseDateChange"],
    }),
  }),
});

export const { useGetCloseDateChangesQuery, useChangeCloseDateMutation } = periodCloseApi;
