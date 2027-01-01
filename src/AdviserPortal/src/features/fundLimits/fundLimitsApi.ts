import { query } from "@/features/managedFunds/managedFundsApi";
import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

type Person = { id: string; name: string };

/** fund-limits R5, R6: the ends of the range of a limit. A limit of the investors has one. */
export type LimitRange = { min: number | null; max: number | null };

/** fund-limits R32: a limit breach as the list has it. `kind`, `category` and the measures are null on a recorded breach, and `title` is null
 * on a measured one. `outcome` and `awareOn` are those of the current assessment. */
export type LimitBreachSummary = LimitRange & {
  id: string;
  source: string;
  group: string;
  kind: string | null;
  category: string | null;
  title: string | null;
  status: string;
  endReason: string | null;
  firstDay: string;
  /** Null on a recorded breach that nobody ended. On an open measured one, the last day that a check read it outside. */
  lastDay: string | null;
  /** Null on a breach that was withdrawn before anyone ended it. */
  days: number | null;
  firstMeasured: number | null;
  lastMeasured: number | null;
  peakMeasured: number | null;
  foundAt: string;
  assessed: boolean;
  outcome: string | null;
  awareOn: string | null;
};

/** fund-limits R18: what the firm said of a breach. It is never changed. */
export type LimitBreachAssessment = {
  id: string;
  outcome: string;
  awareOn: string;
  cause: string;
  reason: string;
  correctionSteps: string | null;
  preventionSteps: string | null;
  timeframe: string | null;
  reportedOn: string | null;
  by: Person;
  at: string;
  current: boolean;
};

/** fund-limits R32, §8.1: one breach with its assessments, the newest first. */
export type LimitBreach = LimitBreachSummary & {
  description: string | null;
  netAssetValueOnFirstDay: number | null;
  currency: string;
  recordedBy: Person | null;
  withdrawn: { reason: string; by: Person; at: string } | null;
  assessments: LimitBreachAssessment[];
  rowVersion: string;
};

/** fund-limits R17: a breach that a person records. An empty day is null, which the server refuses at its field. */
export type NewLimitBreach = { group: string; title: string; description: string; firstDay: string | null };

/** fund-limits R18: what the firm says of a breach. A field that the server needs and that is empty is null, which it refuses at that field. */
export type NewLimitBreachAssessment = {
  outcome: string | null;
  awareOn: string | null;
  cause: string | null;
  reason: string | null;
  correctionSteps: string | null;
  preventionSteps: string | null;
  timeframe: string | null;
  reportedOn: string | null;
};

/** fund-limits R31: the check of a day as the list has it. */
export type LimitCheckSummary = {
  date: string;
  /** False when a limit of the day could not be checked. */
  complete: boolean;
  lineCount: number;
  outsideCount: number;
  notCheckedCount: number;
  unitsOnIssue: number;
  investorCount: number;
  /** Null on a day with no unit on issue. */
  largestInvestorPercent: number | null;
  /** The share of the assets in no asset category. Null on a day whose mix was not worked out. */
  unknownPercent: number | null;
};

/** fund-limits R10, R11: one limit of a check. `reason` says why a line is not checked. */
export type LimitCheckLine = LimitRange & {
  kind: string;
  group: string;
  category: string | null;
  measured: number | null;
  status: string;
  reason: string | null;
  breachId: string | null;
};

/** fund-limits R31, §8.1: the check of one day. `effectiveFrom` of the target mix is null for the first one of a fund. */
export type LimitCheck = Omit<LimitCheckSummary, "lineCount" | "outsideCount" | "notCheckedCount"> & {
  managedFundId: string;
  investorsAtFivePercent: number;
  mixTotal: number | null;
  targetMix: { id: string; effectiveFrom: string | null } | null;
  lines: LimitCheckLine[];
  /** Worked out on the read, with each name as it is now. `kind` is null for a Customer with no due diligence record. */
  largeInvestors: { customerId: string; customerName: string; kind: string | null; units: number; percent: number }[];
};

/** fund-limits R21, R33: a requirement on a quarter end. `kind`, `status` and the measures are null for a breach that a person recorded, which
 * has a `title`. `remedyBy` is the next quarter end, on the state `FirstQuarter` only. */
export type PieRequirement = LimitRange & {
  kind: string | null;
  breachId: string | null;
  title: string | null;
  status: string | null;
  measured: number | null;
  outcome: string | null;
  state: string;
  remedyBy: string | null;
};

/** fund-limits R33: a quarter end of a fund that is stated as a multi-rate PIE. */
export type PieQuarterEnd = { quarterEnd: string; quarterStart: string; disregarded: boolean; state: string; requirements: PieRequirement[] };

/** The filters of the list of breaches. An empty one is not sent. */
type BreachFilters = { status?: string; group?: string; source?: string; assessed?: string; from?: string; to?: string };

const base = (fundId: string) => `/managed-funds/${fundId}`;

// Every read has the tag of the fund: what a person does to a breach changes the two counts of the fund too (fund-limits R34).
export const fundLimitsApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getLimitChecks: builder.query<
      PagedList<LimitCheckSummary>,
      { fundId: string; from?: string; to?: string; outsideOnly?: boolean; page: number; pageSize: number }
    >({
      query: ({ fundId, ...args }) => `${base(fundId)}/limit-checks${query(args)}`,
      providesTags: ["ManagedFund"],
    }),
    getLimitCheck: builder.query<LimitCheck, { fundId: string; date: string }>({
      query: ({ fundId, date }) => `${base(fundId)}/limit-checks/${date}`,
      providesTags: ["ManagedFund"],
    }),
    getPieRequirements: builder.query<PagedList<PieQuarterEnd>, { fundId: string; page: number; pageSize: number }>({
      query: ({ fundId, ...args }) => `${base(fundId)}/pie-requirements${query(args)}`,
      providesTags: ["ManagedFund"],
    }),
    getLimitBreaches: builder.query<PagedList<LimitBreachSummary>, { fundId: string; page: number; pageSize: number } & BreachFilters>({
      query: ({ fundId, ...args }) => `${base(fundId)}/limit-breaches${query(args)}`,
      providesTags: ["ManagedFund"],
    }),
    getLimitBreach: builder.query<LimitBreach, { fundId: string; breachId: string }>({
      query: ({ fundId, breachId }) => `${base(fundId)}/limit-breaches/${breachId}`,
      providesTags: ["ManagedFund"],
    }),
    recordLimitBreach: builder.mutation<{ id: string }, { fundId: string; body: NewLimitBreach }>({
      query: ({ fundId, body }) => ({ url: `${base(fundId)}/limit-breaches`, method: "POST", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    // fund-limits R17: what a person does to a breach that a person recorded.
    endLimitBreach: builder.mutation<void, { fundId: string; breachId: string; body: { lastDay: string; rowVersion: string } }>({
      query: ({ fundId, breachId, body }) => ({ url: `${base(fundId)}/limit-breaches/${breachId}/end`, method: "POST", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    withdrawLimitBreach: builder.mutation<void, { fundId: string; breachId: string; body: { reason: string; rowVersion: string } }>({
      query: ({ fundId, breachId, body }) => ({ url: `${base(fundId)}/limit-breaches/${breachId}/withdraw`, method: "POST", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    // fund-limits R24: a day, or null to take it away.
    stateLastPieDay: builder.mutation<void, { fundId: string; body: { multiRatePieTo: string | null; rowVersion: string } }>({
      query: ({ fundId, body }) => ({ url: `${base(fundId)}/tax-settings/last-day`, method: "PUT", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    // fund-limits R18: it adds a row and takes no `rowVersion`, so two people who assess at the same time are both kept.
    assessLimitBreach: builder.mutation<{ id: string }, { fundId: string; breachId: string; body: NewLimitBreachAssessment }>({
      query: ({ fundId, breachId, body }) => ({ url: `${base(fundId)}/limit-breaches/${breachId}/assessments`, method: "POST", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
  }),
});

export const {
  useGetLimitChecksQuery,
  useGetLimitCheckQuery,
  useGetPieRequirementsQuery,
  useGetLimitBreachesQuery,
  useGetLimitBreachQuery,
  useRecordLimitBreachMutation,
  useEndLimitBreachMutation,
  useWithdrawLimitBreachMutation,
  useAssessLimitBreachMutation,
  useStateLastPieDayMutation,
} = fundLimitsApi;
