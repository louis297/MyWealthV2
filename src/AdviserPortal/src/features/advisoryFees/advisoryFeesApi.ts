import type { FetchBaseQueryError } from "@reduxjs/toolkit/query";
import type { FeeBand } from "@/features/fees/feesApi";
import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

/** advisory-fee-accrual §8.1: a schedule row. `effectiveFrom` is a UTC date, never passed to `new Date`. */
export type AdvisoryFeeSchedule = {
  id: string;
  currency: string;
  effectiveFrom: string;
  bands: FeeBand[];
  inEffect: boolean;
  rowVersion: string;
};

export type CreateAdvisoryScheduleBody = {
  currency: string;
  effectiveFrom: string;
  bands: FeeBand[];
};

/** advisory-fee-accrual R11: the create fields without `currency`, plus `rowVersion`. */
export type UpdateAdvisoryScheduleBody = Omit<CreateAdvisoryScheduleBody, "currency"> & { rowVersion: string };

/** advisory-fee-accrual R10: the schedule fields without `effectiveFrom`, plus 1 to 5 account values. */
export type AdvisoryFeePreviewBody = {
  currency: string;
  bands: FeeBand[];
  values: number[];
};

export type AdvisoryFeePreviewItem = {
  value: number;
  bands: { from: number; ratePercent: number; slice: number; fee: number }[];
  annualFee: number;
  effectiveRatePercent: number;
  dailyAccrual: number;
};

export type AdvisoryFeePreview = {
  currency: string;
  items: AdvisoryFeePreviewItem[];
};

/** advisory-fee-accrual R28, advisory-fee-collection R30, advisory-fee-at-closure R15. */
export type AdvisoryFeeRunTotal = {
  currency: string;
  daysAccrued: number;
  amount: number;
  chargedAmount: number;
  collectedAmount: number;
};

export type AdvisoryFeeRun = {
  id: string;
  throughDate: string;
  billingDate: string;
  trigger: string;
  ranBy: { id: string; name: string } | null;
  accountId: string | null;
  startedAt: string;
  completedAt: string | null;
  accountsProcessed: number;
  accountsFailed: number;
  daysAccrued: number;
  daysIncomplete: number;
  chargesCreated: number;
  collectionsPosted: number;
  totals: AdvisoryFeeRunTotal[];
};

/** advisory-fee-accrual R27: a schedule row as an Account reads it. */
export type AccountAdvisoryFeeRates = {
  id: string;
  effectiveFrom: string;
  bands: FeeBand[];
};

export type AccountAdvisoryFeeSchedule = {
  currency: string;
  current: AccountAdvisoryFeeRates | null;
  upcoming: AccountAdvisoryFeeRates[];
};

/** advisory-fee-accrual R26, advisory-fee-collection R28, advisory-fee-at-closure R16. */
export type AdvisoryFeeAccrual = {
  date: string;
  value: number;
  complete: boolean;
  ratePercent: number;
  scheduleId: string;
  amount: number;
  chargeId: string | null;
  billable: boolean;
};

export type AdvisoryFeeCollection = { transactionId: string; amount: number; bookedAt: string };

export type AdvisoryFeeWaiver = {
  amount: number;
  note: string | null;
  waivedBy: { id: string; name: string } | null;
  waivedAt: string;
};

/** advisory-fee-collection R27. A list item has no `collections`. */
export type AdvisoryFeeCharge = {
  id: string;
  accountId: string;
  currency: string;
  periodFrom: string;
  periodTo: string;
  days: number;
  averageValue: number;
  accruedAmount: number;
  amount: number;
  collectedAmount: number;
  waivedAmount: number;
  unpaidAmount: number;
  chargedAt: string;
  runId: string;
  collections?: AdvisoryFeeCollection[];
  waiver: AdvisoryFeeWaiver | null;
  rowVersion: string;
};

/** account-closure R25, advisory-fee-at-closure R14: the closure item; the page reads the two amounts. */
export type AccountClosureItem = {
  id: string;
  status: string;
  advisoryFeeCollected: number;
  advisoryFeeWaived: number;
};

export type AdvisoryFeeRunsArgs = { page: number; trigger?: string };
export type AdvisoryFeeChargesArgs = { accountId: string; page: number; unpaid?: boolean };
export type AdvisoryFeeAccrualsArgs = {
  accountId: string;
  page: number;
  billed?: boolean;
  chargeId?: string;
  from?: string;
  to?: string;
};

function query(path: string, params: Record<string, string | number | boolean | undefined>) {
  const search = new URLSearchParams();
  for (const [key, value] of Object.entries(params)) {
    if (value !== undefined && value !== "") {
      search.set(key, String(value));
    }
  }
  return `${path}?${search.toString()}`;
}

export const advisoryFeesApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getAllAdvisorySchedules: builder.query<AdvisoryFeeSchedule[], void>({
      // FA2: page through the envelope 100 rows at a time until every row is loaded, as F2.
      async queryFn(_arg, _api, _extra, baseQuery) {
        const items: AdvisoryFeeSchedule[] = [];
        for (let page = 1; ; page += 1) {
          const result = await baseQuery(`/fees/advisory-schedules?pageSize=100&page=${page}`);
          if (result.error) {
            return { error: result.error as FetchBaseQueryError };
          }
          const data = result.data as PagedList<AdvisoryFeeSchedule>;
          items.push(...data.items);
          if (items.length >= data.totalCount || data.items.length === 0) {
            return { data: items };
          }
        }
      },
      providesTags: ["AdvisoryFeeSchedule"],
    }),
    getAdvisorySchedule: builder.query<AdvisoryFeeSchedule, string>({
      query: (id) => `/fees/advisory-schedules/${id}`,
      providesTags: (_result, _error, id) => [{ type: "AdvisoryFeeSchedule", id }],
    }),
    createAdvisorySchedule: builder.mutation<{ id: string }, CreateAdvisoryScheduleBody>({
      query: (body) => ({ url: "/fees/advisory-schedules", method: "POST", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["AdvisoryFeeSchedule"]),
    }),
    updateAdvisorySchedule: builder.mutation<void, { id: string; body: UpdateAdvisoryScheduleBody }>({
      query: ({ id, body }) => ({ url: `/fees/advisory-schedules/${id}`, method: "PUT", body }),
      // A refused update changed nothing; both 409 codes reload the row explicitly (FA8, FA9).
      invalidatesTags: (_result, error) => (error ? [] : ["AdvisoryFeeSchedule"]),
    }),
    deleteAdvisorySchedule: builder.mutation<void, string>({
      query: (id) => ({ url: `/fees/advisory-schedules/${id}`, method: "DELETE" }),
      invalidatesTags: (_result, error) => (error ? [] : ["AdvisoryFeeSchedule"]),
    }),
    // A POST that computes and writes nothing (advisory-fee-accrual R12), so it is a query.
    previewAdvisoryFees: builder.query<AdvisoryFeePreview, AdvisoryFeePreviewBody>({
      query: (body) => ({ url: "/fees/advisory-schedules/preview", method: "POST", body }),
      keepUnusedDataFor: 0,
    }),
    getAdvisoryFeeRuns: builder.query<PagedList<AdvisoryFeeRun>, AdvisoryFeeRunsArgs>({
      query: ({ page, trigger }) => query("/fees/advisory-runs", { trigger, page, pageSize: 20 }),
      providesTags: ["AdvisoryFeeRun"],
    }),
    getAdvisoryFeeRun: builder.query<AdvisoryFeeRun, string>({
      query: (id) => `/fees/advisory-runs/${id}`,
      providesTags: ["AdvisoryFeeRun"],
    }),
    getAccountAdvisoryFeeSchedule: builder.query<AccountAdvisoryFeeSchedule, string>({
      query: (accountId) => `/accounts/${accountId}/advisory-fee-schedule`,
      providesTags: ["AdvisoryFeeSchedule"],
    }),
    getAdvisoryFeeCharges: builder.query<PagedList<AdvisoryFeeCharge>, AdvisoryFeeChargesArgs>({
      query: ({ accountId, page, unpaid }) =>
        query(`/accounts/${accountId}/advisory-fee-charges`, { unpaid: unpaid ? true : undefined, page, pageSize: 20 }),
      providesTags: ["AdvisoryFeeCharge"],
    }),
    getAdvisoryFeeCharge: builder.query<AdvisoryFeeCharge, { accountId: string; chargeId: string }>({
      query: ({ accountId, chargeId }) => `/accounts/${accountId}/advisory-fee-charges/${chargeId}`,
      providesTags: ["AdvisoryFeeCharge"],
    }),
    getAdvisoryFeeAccruals: builder.query<PagedList<AdvisoryFeeAccrual>, AdvisoryFeeAccrualsArgs>({
      query: ({ accountId, page, billed, chargeId, from, to }) =>
        query(`/accounts/${accountId}/advisory-fee-accruals`, { billed, chargeId, from, to, page, pageSize: 20 }),
      providesTags: ["AdvisoryFeeCharge"],
    }),
    waiveAdvisoryFeeCharge: builder.mutation<
      void,
      { accountId: string; chargeId: string; body: { note: string; rowVersion: string } }
    >({
      query: ({ accountId, chargeId, body }) => ({
        url: `/accounts/${accountId}/advisory-fee-charges/${chargeId}/waive`,
        method: "POST",
        body,
      }),
      // FA24: a 204 reloads the charge and the account; a refusal changed nothing.
      invalidatesTags: (_result, error) => (error ? [] : ["AdvisoryFeeCharge", "Account"]),
    }),
    getAccountClosure: builder.query<AccountClosureItem, { accountId: string; closureId: string }>({
      query: ({ accountId, closureId }) => `/accounts/${accountId}/closures/${closureId}`,
      providesTags: ["Account"],
    }),
  }),
});

export const {
  useCreateAdvisoryScheduleMutation,
  useDeleteAdvisoryScheduleMutation,
  useGetAccountAdvisoryFeeScheduleQuery,
  useGetAccountClosureQuery,
  useGetAdvisoryFeeAccrualsQuery,
  useGetAdvisoryFeeChargeQuery,
  useGetAdvisoryFeeChargesQuery,
  useGetAdvisoryFeeRunQuery,
  useGetAdvisoryFeeRunsQuery,
  useGetAdvisoryScheduleQuery,
  useGetAllAdvisorySchedulesQuery,
  usePreviewAdvisoryFeesQuery,
  useUpdateAdvisoryScheduleMutation,
  useWaiveAdvisoryFeeChargeMutation,
} = advisoryFeesApi;
