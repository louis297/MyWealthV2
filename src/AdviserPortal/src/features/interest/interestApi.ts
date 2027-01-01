import type { FetchBaseQueryError } from "@reduxjs/toolkit/query";
import { isNotFound } from "@/features/dueDiligence/problems";
import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

/** interest-run R8: a Customer's tax profile with the withholding it gives. */
export type TaxProfile = {
  taxResidency: "NewZealand" | "Overseas";
  irdNumberHeld: boolean;
  /** fund-tax-statements R6, R48: the number the firm stored, with its last four digits only, or null. No read gives it in full. */
  irdNumber: { masked: string; storedBy: { id: string; name: string } | null; storedAt: string } | null;
  rwtRatePercent: number | null;
  /** due-diligence-entities R38: the rates this Customer may choose, lowest first. */
  rwtRates: number[];
  withholding: { kind: string; ratePercent: number; basis: string };
  /** fund-tax R37: what the Customer notified last, the rates a notice may have, lowest first, and what a quarter that ended today uses. */
  investorRate: { ratePercent: number; notifiedOn: string } | null;
  investorRates: number[];
  fundTaxRate: { ratePercent: number; basis: string };
  updatedBy: { id: string; name: string } | null;
  updatedAt: string | null;
  /** Null while no profile is saved (R6). */
  rowVersion: string | null;
};

export type TaxProfileBody = {
  taxResidency: string;
  irdNumberHeld: boolean;
  rwtRatePercent: number | null;
  rowVersion: string | null;
};

/** fund-tax R37: an investor rate notice. It is never changed. */
export type InvestorRateNotice = {
  id: string;
  ratePercent: number;
  notifiedOn: string;
  recordedBy: { id: string; name: string };
  recordedAt: string;
};

/** interest-run R9: `ratePercent` is a rate per year; `from` is in the currency. */
export type RateBand = { from: number; ratePercent: number };

export type InterestRateSchedule = {
  id: string;
  currency: string;
  /** UTC date `yyyy-MM-dd`. */
  effectiveFrom: string;
  bands: RateBand[];
  inEffect: boolean;
  rowVersion: string;
};

export type CreateInterestRateScheduleBody = { currency: string; effectiveFrom: string; bands: RateBand[] };

export type UpdateInterestRateScheduleBody = { effectiveFrom: string; bands: RateBand[]; rowVersion: string };

/** interest-run R37: one run and its totals per currency. */
export type InterestRun = {
  id: string;
  asOfDate: string;
  postingDate: string;
  trigger: "Scheduled" | "Manual" | "AccountClosure";
  ranBy: { id: string; name: string } | null;
  accountId: string | null;
  startedAt: string;
  completedAt: string | null;
  accountsProcessed: number;
  accountsFailed: number;
  postingCount: number;
  totals: { currency: string; postingCount: number; grossAmount: number; taxAmount: number }[];
};

/** interest-run R36: one day's interest on an account. */
export type InterestAccrual = {
  date: string;
  balance: number;
  ratePercent: number;
  scheduleId: string;
  amount: number;
  transactionId: string | null;
};

/** What is read again after a write of the IRD number of a Customer. */
function afterIrdNumber(customerId: string, error: unknown) {
  if (error) {
    return isNotFound(error) ? [{ type: "Customer" as const, id: customerId }] : [];
  }
  return [{ type: "TaxProfile" as const, id: customerId }, "ManagedFund" as const];
}

export const interestApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getCustomerTaxProfile: builder.query<TaxProfile, string>({
      query: (customerId) => `/users/customers/${customerId}/tax-profile`,
      providesTags: (_result, _error, id) => [{ type: "TaxProfile", id }],
    }),
    setCustomerTaxProfile: builder.mutation<void, { customerId: string; body: TaxProfileBody }>({
      query: ({ customerId, body }) => ({ url: `/users/customers/${customerId}/tax-profile`, method: "PUT", body }),
      invalidatesTags: (_result, error, { customerId }) => (error ? [] : [{ type: "TaxProfile", id: customerId }]),
    }),
    // fund-tax-statements R5. The store keeps the arguments of a query and not those of a mutation, so the number is nowhere once it is
    // sent (TS27). A certificate of a fund names it, so what was read of a fund is read again. A 404 says that the Customer is gone.
    storeCustomerIrdNumber: builder.mutation<void, { customerId: string; irdNumber: string }>({
      query: ({ customerId, irdNumber }) => ({ url: `/users/customers/${customerId}/tax-profile/ird-number`, method: "PUT", body: { irdNumber } }),
      invalidatesTags: (_result, error, { customerId }) => afterIrdNumber(customerId, error),
    }),
    removeCustomerIrdNumber: builder.mutation<void, string>({
      query: (customerId) => ({ url: `/users/customers/${customerId}/tax-profile/ird-number`, method: "DELETE" }),
      invalidatesTags: (_result, error, customerId) => afterIrdNumber(customerId, error),
    }),
    getInvestorRateNotices: builder.query<PagedList<InvestorRateNotice>, { customerId: string; page: number; pageSize: number }>({
      query: ({ customerId, page, pageSize }) => `/users/customers/${customerId}/tax-profile/investor-rate-notices?page=${page}&pageSize=${pageSize}`,
      providesTags: (_result, _error, { customerId }) => [{ type: "TaxProfile", id: customerId }],
    }),
    // fund-tax R4, R5: a notice has no rowVersion and moves none. What is not stated is null, which the server refuses at its field.
    recordInvestorRateNotice: builder.mutation<{ id: string }, { customerId: string; body: { ratePercent: number | null; notifiedOn: string | null } }>({
      query: ({ customerId, body }) => ({ url: `/users/customers/${customerId}/tax-profile/investor-rate-notices`, method: "POST", body }),
      invalidatesTags: (_result, error, { customerId }) => (error ? [] : [{ type: "TaxProfile", id: customerId }]),
    }),
    getAllInterestRateSchedules: builder.query<InterestRateSchedule[], void>({
      async queryFn(_arg, _api, _extra, baseQuery) {
        const items: InterestRateSchedule[] = [];
        for (let page = 1; ; page += 1) {
          const result = await baseQuery(`/interest/rate-schedules?pageSize=100&page=${page}`);
          if (result.error) {
            return { error: result.error as FetchBaseQueryError };
          }
          const data = result.data as PagedList<InterestRateSchedule>;
          items.push(...data.items);
          if (items.length >= data.totalCount || data.items.length === 0) {
            return { data: items };
          }
        }
      },
      providesTags: ["InterestRateSchedule"],
    }),
    getInterestRateSchedule: builder.query<InterestRateSchedule, string>({
      query: (id) => `/interest/rate-schedules/${id}`,
      providesTags: (_result, _error, id) => [{ type: "InterestRateSchedule", id }],
    }),
    createInterestRateSchedule: builder.mutation<{ id: string }, CreateInterestRateScheduleBody>({
      query: (body) => ({ url: "/interest/rate-schedules", method: "POST", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["InterestRateSchedule"]),
    }),
    updateInterestRateSchedule: builder.mutation<void, { id: string; body: UpdateInterestRateScheduleBody }>({
      query: ({ id, body }) => ({ url: `/interest/rate-schedules/${id}`, method: "PUT", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["InterestRateSchedule"]),
    }),
    deleteInterestRateSchedule: builder.mutation<void, string>({
      query: (id) => ({ url: `/interest/rate-schedules/${id}`, method: "DELETE" }),
      invalidatesTags: (_result, error) => (error ? [] : ["InterestRateSchedule"]),
    }),
    getInterestRuns: builder.query<PagedList<InterestRun>, { page?: number }>({
      query: ({ page = 1 }) => `/interest/runs?page=${page}`,
    }),
    getInterestRun: builder.query<InterestRun, string>({
      query: (id) => `/interest/runs/${id}`,
    }),
    getInterestAccruals: builder.query<PagedList<InterestAccrual>, { accountId: string; transactionId: string }>({
      query: ({ accountId, transactionId }) =>
        `/accounts/${accountId}/interest-accruals?transactionId=${transactionId}&pageSize=100`,
    }),
  }),
});

export const {
  useGetCustomerTaxProfileQuery,
  useSetCustomerTaxProfileMutation,
  useStoreCustomerIrdNumberMutation,
  useRemoveCustomerIrdNumberMutation,
  useGetInvestorRateNoticesQuery,
  useRecordInvestorRateNoticeMutation,
  useGetAllInterestRateSchedulesQuery,
  useGetInterestRateScheduleQuery,
  useCreateInterestRateScheduleMutation,
  useUpdateInterestRateScheduleMutation,
  useDeleteInterestRateScheduleMutation,
  useGetInterestRunsQuery,
  useGetInterestRunQuery,
  useGetInterestAccrualsQuery,
} = interestApi;
