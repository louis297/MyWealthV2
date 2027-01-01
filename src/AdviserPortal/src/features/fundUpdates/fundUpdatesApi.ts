import { query, type TargetMixRow } from "@/features/managedFunds/managedFundsApi";
import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

/** fund-update R42: a released fund update as an Adviser and a Customer read it. */
export type ReleasedFundUpdate = { quarterEnd: string; releasedAt: string };

type Person = { id: string; name: string };

/** fund-update R40, R45: the release that others read. */
export type CurrentRelease = { id: string; executionId: string; releasedBy: Person; releasedAt: string };

/** fund-update R45: a quarter end of a fund. `notReady` says what it waits for, null when it is ready. */
export type QuarterEnd = { quarterEnd: string; ready: boolean; notReady: string | null; release: CurrentRelease | null };

/** fund-update R9: a price that a return read, with the day it is of. */
export type ReturnPrice = { date: string; price: number };

/** fund-update R10, R11: a return of a period, and a year when the period is longer than 366 days. */
export type ReturnFigure = { returnPercent: number; annualisedPercent: number | null };

/** fund-update R14: a pricing error of a unit price that a return read. */
export type ReturnPricingError = { date: string; publishedPrice: number; correctPrice: number; errorPercent: number; status: string };

/** fund-update R12, R13: the return of the model unit holder. Only `status` and `incompleteDays` are set when it has no figure. */
type ReturnAfterTax = {
  status: string;
  returnPercent: number | null;
  annualisedPercent: number | null;
  taxFrom: string | null;
  incompleteDays: number;
  unitsAtEnd: number | null;
  accruedTax: number | null;
};

/** fund-update R44: the return of a fund over a period. */
export type FundReturn = {
  status: "Ok";
  currency: string;
  from: string;
  to: string;
  dayCount: number;
  firstPriceDay: string;
  dealtThrough: string;
  opening: ReturnPrice;
  closing: ReturnPrice;
  beforeTax: ReturnFigure;
  afterTax: ReturnAfterTax;
  pricingErrors: ReturnPricingError[];
};

/** The same of a fund with no return yet: every other field is null. */
type NoFundReturn = { status: "NoPrice"; firstPriceDay: string | null; dealtThrough: string | null };

/** fund-update R6: a person of the firm. `otherPosition` is a previous one, or with `current` another one held now. */
export type KeyPerson = {
  name: string;
  position: string;
  positionSince: string;
  otherPosition: { title: string; organisation: string; months: number; current: boolean } | null;
};

/** fund-update R4 to R6, R27, R46: the fund update settings. A fund with no record has every text null and no `rowVersion`. */
export type FundUpdateTexts = {
  schemeName: string | null;
  description: string | null;
  riskProfileUrl: string | null;
  offerRegisterUrl: string | null;
  currencyHedging: string | null;
  notes: string | null;
  keyPersonnel: KeyPerson[];
  statedRiskCategory: { category: number; basis: string } | null;
  preparedUnderActStated: boolean;
  updatedBy: Person | null;
  updatedAt: string | null;
  rowVersion: string | null;
};

/** fund-update R5: the record, sent whole. What is typed and is no value is sent as null, for the server to refuse at its field. */
export type FundUpdateTextsBody = Pick<
  FundUpdateTexts,
  "schemeName" | "description" | "riskProfileUrl" | "offerRegisterUrl" | "currencyHedging" | "notes" | "preparedUnderActStated"
> & {
  keyPersonnel: {
    name: string | null;
    position: string | null;
    positionSince: string | null;
    otherPosition: { title: string | null; organisation: string | null; months: number | null; current: boolean } | null;
  }[];
  statedRiskCategory: { category: number | null; basis: string | null } | null;
  /** Left out on the first write of a fund. */
  rowVersion?: string;
};

/** fund-update R7, R8, R46: a target investment mix. `effectiveFrom` is null on the first one of a fund. */
export type TargetMix = { id: string; effectiveFrom: string | null; rows: TargetMixRow[]; state: string; rowVersion: string };

/** fund-update R7: a mix as it is sent. The first one of a fund has no `effectiveFrom`; a later one with none is refused at that field. */
export type TargetMixBody = { effectiveFrom?: string | null; rows: TargetMixRow[] };

/** fund-update R19, R20: a return a year over whole years. `afterTaxPercent` is null when the return after tax has no figure. */
export type PeriodReturn = { from: string; to: string; afterTaxPercent: number | null; beforeTaxPercent: number };

/** fund-update R26, R27: what the platform worked out, and what the firm states in its place. */
export type RiskIndicator = {
  category: number | null;
  annualisedStandardDeviationPercent: number | null;
  weeks: number;
  from: string;
  to: string;
  basis: string;
  stated: { category: number; basis: string } | null;
};

/** fund-update R17 to R29: the figures of a quarter end that is ready. */
export type FundUpdateFigures = {
  currency: string;
  fund: { netAssetValue: number; totalValue: number; valuationComplete: boolean; startDate: string; firstPriceDay: string };
  returns: { afterTaxStatus: string; taxFrom: string | null; pastYear: PeriodReturn | null; fiveYears: PeriodReturn | null };
  yearlyReturns: { yearEnd: string; afterTaxPercent: number | null; beforeTaxPercent: number }[];
  /** Null once the fund has ten years to 31 March, which `lastTenYears` then has. */
  sinceStart: {
    firstPriceDay: string;
    dayCount: number;
    annualised: boolean;
    afterTaxPercent: number | null;
    beforeTaxPercent: number;
  } | null;
  lastTenYears: PeriodReturn | null;
  fundCharges: {
    from: string;
    to: string;
    days: number;
    estimate: boolean;
    complete: boolean;
    averageNetAssetValue: number;
    managementFee: number;
    expenses: number;
    totalPercent: number | null;
    managementAndAdministrationPercent: number | null;
    managersBasicFeePercent: number | null;
    otherManagementAndAdministrationPercent: number | null;
    performanceBasedFeesPercent: number | null;
  };
  example: {
    amount: number;
    from: string;
    to: string;
    returnAfterCharges: number;
    returnPercent: number;
    otherCharges: number;
    returnAfterTax: number | null;
  };
  /** A share is null when there is nothing to share. */
  actualMix: { total: number; complete: boolean; categories: { category: string; value: number; percent: number | null }[] };
  targetMix: { id: string; effectiveFrom: string | null; rows: TargetMixRow[] } | null;
  topAssets: {
    totalPercent: number | null;
    items: {
      name: string;
      symbol: string | null;
      instrumentId: string | null;
      country: string | null;
      type: string;
      value: number;
      percentOfNetAssetValue: number | null;
    }[];
  };
  riskIndicator: RiskIndicator;
  pricingErrors: ReturnPricingError[];
  notes: string[];
  missing: string[];
};

/** fund-update R40, R41, R45: a release of a quarter end, current or not. */
export type FundUpdateRelease = CurrentRelease & {
  current: boolean;
  replacedAt: string | null;
  withdrawn: { reason: string; by: Person; at: string } | null;
};

/** fund-update R45: a quarter end with its figures, or with what it waits for. */
export type FundUpdateQuarter =
  & { quarterEnd: string; releases: FundUpdateRelease[] }
  & (({ ready: true } & FundUpdateFigures) | { ready: false; notReady: string });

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
    getFundUpdateQuarter: builder.query<FundUpdateQuarter, OfFund<{ quarterEnd: string }>>({
      query: ({ fundId, quarterEnd }) => `${base(fundId)}/fund-updates/${encodeURIComponent(quarterEnd)}`,
      providesTags: ["ManagedFund"],
    }),
    // A refusal is of a document or a release as they are now, so both writes read the page again whatever the answer.
    releaseFundUpdate: builder.mutation<void, OfFund<{ quarterEnd: string; executionId: string }>>({
      query: ({ fundId, quarterEnd, executionId }) => ({
        url: `${base(fundId)}/fund-updates/${quarterEnd}/release`, method: "POST", body: { executionId },
      }),
      invalidatesTags: ["ManagedFund", "Report"],
    }),
    withdrawFundUpdate: builder.mutation<void, OfFund<{ quarterEnd: string; reason: string }>>({
      query: ({ fundId, quarterEnd, reason }) => ({ url: `${base(fundId)}/fund-updates/${quarterEnd}/withdraw`, method: "POST", body: { reason } }),
      invalidatesTags: ["ManagedFund", "Report"],
    }),
    getFundReturn: builder.query<FundReturn | NoFundReturn, OfFund<{ from?: string; to?: string }>>({
      query: ({ fundId, from, to }) => `${base(fundId)}/returns${query({ from, to })}`,
      providesTags: ["ManagedFund"],
    }),
    getFundUpdateTexts: builder.query<FundUpdateTexts, string>({
      query: (fundId) => `${base(fundId)}/fund-update-settings`,
      providesTags: ["ManagedFund"],
    }),
    writeFundUpdateTexts: builder.mutation<void, OfFund<{ body: FundUpdateTextsBody }>>({
      query: ({ fundId, body }) => ({ url: `${base(fundId)}/fund-update-settings`, method: "PUT", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    getTargetMixes: builder.query<PagedList<TargetMix>, string>({
      query: (fundId) => `${base(fundId)}/target-investment-mixes?pageSize=100`,
      providesTags: ["ManagedFund"],
    }),
    getTargetMix: builder.query<TargetMix, OfFund<{ mixId: string }>>({
      query: ({ fundId, mixId }) => `${base(fundId)}/target-investment-mixes/${mixId}`,
      providesTags: ["ManagedFund"],
    }),
    addTargetMix: builder.mutation<{ id: string }, OfFund<{ body: TargetMixBody }>>({
      query: ({ fundId, body }) => ({ url: `${base(fundId)}/target-investment-mixes`, method: "POST", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    changeTargetMix: builder.mutation<void, OfFund<{ mixId: string; body: TargetMixBody & { rowVersion: string } }>>({
      query: ({ fundId, mixId, body }) => ({ url: `${base(fundId)}/target-investment-mixes/${mixId}`, method: "PUT", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    removeTargetMix: builder.mutation<void, OfFund<{ mixId: string }>>({
      query: ({ fundId, mixId }) => ({ url: `${base(fundId)}/target-investment-mixes/${mixId}`, method: "DELETE" }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
  }),
});

export const {
  useGetReleasedFundUpdatesQuery,
  useGetFundUpdateQuartersQuery,
  useGetFundUpdateQuarterQuery,
  useReleaseFundUpdateMutation,
  useWithdrawFundUpdateMutation,
  useGetFundReturnQuery,
  useGetFundUpdateTextsQuery,
  useWriteFundUpdateTextsMutation,
  useGetTargetMixesQuery,
  useGetTargetMixQuery,
  useAddTargetMixMutation,
  useChangeTargetMixMutation,
  useRemoveTargetMixMutation,
} = fundUpdatesApi;
