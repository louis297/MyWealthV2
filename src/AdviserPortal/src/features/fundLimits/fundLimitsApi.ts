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

/** The filters of the list of breaches. An empty one is not sent. */
type BreachFilters = { status?: string; group?: string; source?: string; assessed?: string; from?: string; to?: string };

const base = (fundId: string) => `/managed-funds/${fundId}`;

// Every read has the tag of the fund: what a person does to a breach changes the two counts of the fund too (fund-limits R34).
export const fundLimitsApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getLimitBreaches: builder.query<PagedList<LimitBreachSummary>, { fundId: string; page: number; pageSize: number } & BreachFilters>({
      query: ({ fundId, ...args }) => `${base(fundId)}/limit-breaches${query(args)}`,
      providesTags: ["ManagedFund"],
    }),
  }),
});

export const { useGetLimitBreachesQuery } = fundLimitsApi;
