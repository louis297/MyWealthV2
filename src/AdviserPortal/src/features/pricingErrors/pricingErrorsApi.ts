import { query } from "@/features/managedFunds/managedFundsApi";
import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

/** fund-pricing-errors R7: a past pricing day beside what it would be now. The three figures of the comparison are null when the
 * checked valuation leaves something out. */
export type UnitPriceCheck = {
  date: string;
  basis: string;
  currency: string;
  publishedPrice: number;
  pricedNetAssetValue: number;
  checkedNetAssetValue: number;
  checkedPrice: number | null;
  differencePercent: number | null;
  thresholdPercent: number;
  reachesThreshold: boolean | null;
  complete: boolean;
  pricingErrorId: string | null;
};

/** fund-pricing-errors R7: a line as it was stored and as it is now. A line on one side only has 0 on the other. */
export type UnitPriceCheckLine = {
  kind: string;
  side: string;
  accountId: string | null;
  accountName: string | null;
  currency: string;
  storedAmount: number;
  checkedAmount: number;
  /** Null on a line that is not counted. */
  storedValue: number | null;
  checkedValue: number | null;
  difference: number;
};

/** fund-pricing-errors R7: the check of one day with its lines. */
export type UnitPriceDayCheck = UnitPriceCheck & {
  managedFundId: string;
  unitsOnIssue: number;
  priceDecimals: number;
  storedNetAssetValue: number;
  checkedAt: string;
  lines: UnitPriceCheckLine[];
};

/** fund-pricing-errors R41: a pricing error as the list has it. */
export type PricingErrorSummary = {
  id: string;
  status: string;
  /** Of an applied error: whether every payment of it has been made. */
  settled: boolean;
  firstDay: string;
  lastDay: string;
  dayCount: number;
  largestErrorPercent: number;
  reachesThreshold: boolean;
  currency: string;
  dealCount: number;
  firmPaymentAmount: number;
  foundOn: string;
  enteredAt: string;
};

const fundPath = (fundId: string) => `/managed-funds/${fundId}`;

type OfFund<T = object> = { fundId: string } & T;

/** adviser-portal-fund-pricing-errors "Calls". A write to a pricing error changes the fund, its prices and its checks, so every
 * read has the tag of the fund. */
export const pricingErrorsApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getUnitPriceChecks: builder.query<{ items: UnitPriceCheck[] }, OfFund<{ from: string; to: string }>>({
      query: ({ fundId, from, to }) => `${fundPath(fundId)}/unit-price-checks${query({ from, to })}`,
      providesTags: ["ManagedFund"],
    }),
    getUnitPriceDayCheck: builder.query<UnitPriceDayCheck, OfFund<{ date: string }>>({
      query: ({ fundId, date }) => `${fundPath(fundId)}/unit-price-checks/${date}`,
      providesTags: ["ManagedFund"],
    }),
    getPricingErrors: builder.query<
      PagedList<PricingErrorSummary>,
      OfFund<{ status?: string; open?: boolean; page?: number; pageSize: number }>
    >({
      query: ({ fundId, ...args }) => `${fundPath(fundId)}/pricing-errors${query(args)}`,
      providesTags: ["ManagedFund"],
    }),
  }),
});

export const { useGetUnitPriceChecksQuery, useGetUnitPriceDayCheckQuery, useGetPricingErrorsQuery } = pricingErrorsApi;
