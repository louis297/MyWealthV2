import { query } from "@/features/managedFunds/managedFundsApi";
import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

/** fund-income R21: the day whose income is not worked out, and the Instruments that nobody classified for its tax year. */
export type FundIncomeWait = { date: string; instruments: { instrumentId: string; symbol: string; name: string }[] };

/** fund-income R28: the tax settings of a fund. The fields of its later cuts are not read here. */
export type FundTaxSettings = {
  id: string;
  multiRatePieFrom: string;
  /** `InEffect` or `Pending`. */
  state: string;
  attributionPeriod: string;
  calculationOption: string;
  incomeThrough: string | null;
  waitingFor: FundIncomeWait | null;
  statedBy: { id: string; name: string };
  statedAt: string;
  rowVersion: string;
};

/** fund-income R29: a day as a list item has it, in NZD. */
export type FundIncomeSummary = {
  date: string;
  taxYear: number;
  assessableIncome: number;
  deductions: number;
  /** Below 0 on a day with a tax loss. */
  taxableAmount: number;
  notIncomeAmount: number;
  imputationCredits: number;
  foreignTaxCredits: number;
  complete: boolean;
  incompleteLines: number;
};

/** The filters of the list, as the address has them: the server says what is wrong with one. */
type IncomeFilters = { from?: string; to?: string; taxYear?: string; complete?: string };

/** fund-income R5: the day that the firm states. An empty one is null, which the server refuses at its field. */
type StatedDay = { multiRatePieFrom: string | null };

const base = (fundId: string) => `/managed-funds/${fundId}`;

// Every read has the tag of the fund: a write of the tax settings moves the `rowVersion` of the fund too (fund-income R5), so the
// fund and the settings are both read again after it.
export const fundTaxApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getFundTaxSettings: builder.query<FundTaxSettings, string>({
      query: (fundId) => `${base(fundId)}/tax-settings`,
      providesTags: ["ManagedFund"],
    }),
    getFundIncomes: builder.query<PagedList<FundIncomeSummary>, { fundId: string; page: number; pageSize: number } & IncomeFilters>({
      query: ({ fundId, ...args }) => `${base(fundId)}/income${query(args)}`,
      providesTags: ["ManagedFund"],
    }),
    stateFundTaxSettings: builder.mutation<{ id: string }, { fundId: string; body: StatedDay }>({
      query: ({ fundId, body }) => ({ url: `${base(fundId)}/tax-settings`, method: "POST", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    changeFundTaxSettings: builder.mutation<void, { fundId: string; body: StatedDay & { rowVersion: string } }>({
      query: ({ fundId, body }) => ({ url: `${base(fundId)}/tax-settings`, method: "PUT", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    removeFundTaxSettings: builder.mutation<void, string>({
      query: (fundId) => ({ url: `${base(fundId)}/tax-settings`, method: "DELETE" }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
  }),
});

export const {
  useGetFundTaxSettingsQuery,
  useGetFundIncomesQuery,
  useStateFundTaxSettingsMutation,
  useChangeFundTaxSettingsMutation,
  useRemoveFundTaxSettingsMutation,
} = fundTaxApi;
