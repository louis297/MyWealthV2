import { query } from "@/features/managedFunds/managedFundsApi";
import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

/** fund-update R42: a released fund update as an Adviser and a Customer read it. */
export type ReleasedFundUpdate = { quarterEnd: string; releasedAt: string };

type Person = { id: string; name: string };

/** fund-update R40, R45: the release that others read. */
export type CurrentRelease = { id: string; executionId: string; releasedBy: Person; releasedAt: string };

/** fund-update R45: a quarter end of a fund. `notReady` says what it waits for, null when it is ready. */
export type QuarterEnd = { quarterEnd: string; ready: boolean; notReady: string | null; release: CurrentRelease | null };

type OfFund<T = object> = { fundId: string } & T;

const base = (fundId: string) => `/managed-funds/${fundId}`;

/** adviser-portal-fund-update "Calls". A release changes the fund itself and what is read under `/dealing-funds`, so every read has the
 * tag of the funds. */
export const fundUpdatesApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getReleasedFundUpdates: builder.query<PagedList<ReleasedFundUpdate>, OfFund<{ page: number }>>({
      query: ({ fundId, page }) => `/dealing-funds/${fundId}/fund-updates${query({ page, pageSize: 20 })}`,
      providesTags: ["ManagedFund"],
    }),
    getFundUpdateQuarters: builder.query<PagedList<QuarterEnd>, OfFund<{ page?: number; pageSize: number }>>({
      query: ({ fundId, ...args }) => `${base(fundId)}/fund-updates${query(args)}`,
      providesTags: ["ManagedFund"],
    }),
  }),
});

export const { useGetReleasedFundUpdatesQuery, useGetFundUpdateQuartersQuery } = fundUpdatesApi;
