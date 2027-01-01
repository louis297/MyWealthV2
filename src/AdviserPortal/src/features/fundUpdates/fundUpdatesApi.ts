import { query } from "@/features/managedFunds/managedFundsApi";
import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

/** fund-update R42: a released fund update as an Adviser and a Customer read it. */
export type ReleasedFundUpdate = { quarterEnd: string; releasedAt: string };

type OfFund<T = object> = { fundId: string } & T;

/** adviser-portal-fund-update "Calls". A release changes the fund itself and what is read under `/dealing-funds`, so every read has the
 * tag of the funds. */
export const fundUpdatesApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getReleasedFundUpdates: builder.query<PagedList<ReleasedFundUpdate>, OfFund<{ page: number }>>({
      query: ({ fundId, page }) => `/dealing-funds/${fundId}/fund-updates${query({ page, pageSize: 20 })}`,
      providesTags: ["ManagedFund"],
    }),
  }),
});

export const { useGetReleasedFundUpdatesQuery } = fundUpdatesApi;
