import { customerPath, type PersonRef } from "@/features/dueDiligence/dueDiligenceApi";
import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

/** due-diligence-file-and-register §8.1: an end of the business relationship, `withdrawn` `null` while in force. */
export type RelationshipEnd = {
  id: string;
  endedOn: string;
  note: string;
  recordedBy: PersonRef;
  recordedAt: string;
  withdrawn: { by: PersonRef; at: string; note: string } | null;
};

/** An end or its withdrawal changes the ends and the Customer's item and list, which carry `relationship` (R10). */
function endTags(customerId: string) {
  return [{ type: "RelationshipEnd" as const, id: customerId }, { type: "Customer" as const, id: customerId }, "Customer" as const];
}

/** due-diligence-file-and-register R17, due-diligence-reliance R28: a row of a file made, of either form. */
export type FileExport = {
  id: string;
  form: string;
  arrangement: { id: string; firmName: string } | null;
  requestedOn: string | null;
  madeBy: PersonRef;
  madeAt: string;
  reason: string;
  copies: boolean;
  copiesIncluded: number;
  copiesMissing: number;
};

export const relationshipApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getRelationshipEnds: builder.query<PagedList<RelationshipEnd>, { customerId: string; page: number }>({
      query: ({ customerId, page }) => `${customerPath(customerId)}/relationship-ends?page=${page}&pageSize=20`,
      providesTags: (_result, _error, args) => [{ type: "RelationshipEnd", id: args.customerId }],
    }),
    recordRelationshipEnd: builder.mutation<{ id: string }, { customerId: string; endedOn: string; note: string }>({
      query: ({ customerId, endedOn, note }) => ({
        url: `${customerPath(customerId)}/relationship-ends`,
        method: "POST",
        body: { endedOn, note },
      }),
      invalidatesTags: (_result, _error, args) => endTags(args.customerId),
    }),
    withdrawRelationshipEnd: builder.mutation<void, { customerId: string; endId: string; note: string }>({
      query: ({ customerId, endId, note }) => ({
        url: `${customerPath(customerId)}/relationship-ends/${endId}/withdraw`,
        method: "POST",
        body: { note },
      }),
      invalidatesTags: (_result, _error, args) => endTags(args.customerId),
    }),
    getFileExports: builder.query<PagedList<FileExport>, { customerId: string; page: number }>({
      query: ({ customerId, page }) => `${customerPath(customerId)}/due-diligence/file/exports?page=${page}&pageSize=20`,
      providesTags: (_result, _error, args) => [{ type: "DueDiligenceFileExport", id: args.customerId }],
    }),
  }),
});

export const { useGetFileExportsQuery, useGetRelationshipEndsQuery, useRecordRelationshipEndMutation, useWithdrawRelationshipEndMutation } = relationshipApi;
