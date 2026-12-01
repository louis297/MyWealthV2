import type { FetchBaseQueryError } from "@reduxjs/toolkit/query";
import type { Account } from "@/features/accounts/accountsApi";
import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

const pageSize = 100;

/** adviser-portal-closed-day-valuations "The stored-through date": what the list of External accounts says. */
export type StoredDays = {
  /** At least one External account: `totalCount` above 0. */
  hasExternal: boolean;
  /** The latest `valuedThrough` of the External accounts read, or null. Always null with no close date. */
  storedThrough: string | null;
};

export const storedThroughApi = api.injectEndpoints({
  endpoints: (builder) => ({
    /**
     * Stored days SD9: reads `GET /accounts?custodyMode=External` 100 to a page. With no close date it reads the
     * first page only. With one it reads on until an item is stored through the close date, which no item can pass
     * (closed-day-valuations R6), or the pages end.
     */
    getStoredDays: builder.query<StoredDays, { closedThrough: string | null }>({
      async queryFn({ closedThrough }, _api, _extra, baseQuery) {
        let storedThrough: string | null = null;
        let hasExternal = false;
        let read = 0;
        for (let page = 1; ; page += 1) {
          const result = await baseQuery(`/accounts?custodyMode=External&page=${page}&pageSize=${pageSize}`);
          if (result.error) {
            return { error: result.error as FetchBaseQueryError };
          }
          const data = result.data as PagedList<Account>;
          hasExternal = hasExternal || data.totalCount > 0;
          if (closedThrough === null) {
            return { data: { hasExternal, storedThrough: null } };
          }
          for (const item of data.items) {
            const day = item.valuedThrough ?? null;
            if (day !== null && (storedThrough === null || day > storedThrough)) {
              storedThrough = day;
            }
          }
          read += data.items.length;
          if (storedThrough === closedThrough || read >= data.totalCount || data.items.length === 0) {
            return { data: { hasExternal, storedThrough } };
          }
        }
      },
      keepUnusedDataFor: 0,
    }),
  }),
});

/**
 * The stored-through date of the firm, read when the close date is known. `status` is `pending` until the read has
 * answered and `failed` when it did not (SD15); the page then shows what it shows with no External account.
 */
export function useStoredDays(closedThrough: string | null, loaded: boolean) {
  const query = storedThroughApi.useGetStoredDaysQuery(
    { closedThrough },
    { skip: !loaded, refetchOnMountOrArgChange: true },
  );
  const days = query.currentData;
  const status: "pending" | "failed" | "done" = query.isError ? "failed" : days ? "done" : "pending";
  return {
    status,
    hasExternal: days?.hasExternal ?? false,
    storedThrough: days?.storedThrough ?? null,
    refetch: () => {
      if (loaded) {
        void query.refetch();
      }
    },
  };
}
