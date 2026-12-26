import { query } from "@/features/managedFunds/managedFundsApi";
import type { OutgoingPayment } from "@/features/tradeSettlements/PaymentsTable";
import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

type PersonRef = { id: string; name: string };

/** fund-charges R36: a management fee rate of a fund. */
export type ManagementFeeRate = {
  id: string;
  effectiveFrom: string;
  ratePercent: number;
  state: "InEffect" | "Pending";
  rowVersion: string;
};

/** fund-charges R37: an expense of a fund. `lastDay` is `to` until it is stopped. */
export type FundExpense = {
  id: string;
  name: string;
  currency: string;
  amount: number;
  from: string;
  to: string;
  lastDay: string;
  days: number;
  dailyAmount: number;
  status: string;
  accruedAmount: number;
  paidAmount: number;
  payableAmount: number;
  enteredBy: PersonRef;
  enteredAt: string;
  approvedBy: PersonRef | null;
  approvedAt: string | null;
  stopped: { lastDay: string; reason: string; by: PersonRef; at: string } | null;
  memo: string | null;
  rowVersion: string;
};

/** fund-charges R39: a payment of a fund charge as a list item has it. */
export type FundChargePaymentSummary = {
  id: string;
  kind: string;
  fundExpenseId: string | null;
  fundExpenseName: string | null;
  periodFrom: string;
  periodTo: string;
  days: number;
  accruedAmount: number;
  /** Null on an expense. */
  averageBase: number | null;
  currency: string;
  amount: number;
  reference: string;
  status: string;
  failure: string | null;
  paidAt: string | null;
  createdAt: string;
};

type BankAccountOfPayment = { id: string; accountName: string; accountNumber: string | null };

/** fund-charges R39: a payment read by itself. A side with no active bank account when it was started is null. */
export type FundChargePayment = FundChargePaymentSummary & {
  payingAccount: BankAccountOfPayment | null;
  payee: BankAccountOfPayment | null;
  /** Null on the payment of a management fee, which the platform stores. */
  requestedBy: PersonRef | null;
  transactionId: string | null;
  payments: OutgoingPayment[];
  rowVersion: string;
};

/** fund-charges R38: what one charge accrued for one day. The base and the rate are those of a management fee. */
export type FundChargeAccrual = {
  date: string;
  kind: string;
  fundExpenseId: string | null;
  fundExpenseName: string | null;
  base: number | null;
  ratePercent: number | null;
  managementFeeRateId: string | null;
  amount: number;
  complete: boolean;
};

/** The body of a rate. An empty field is sent as null, and the server says at the field what it asks. */
export type RateBody = { effectiveFrom: string | null; ratePercent: number | null };

/** The body of an expense, sent whole. */
export type ExpenseBody = { name: string; amount: number | null; from: string | null; to: string | null; memo: string | null };

const base = (fundId: string) => `/managed-funds/${fundId}`;

type OfFund<T = object> = { fundId: string } & T;
type OfRate<T = object> = OfFund<{ rateId: string }> & T;
type OfExpense<T = object> = OfFund<{ expenseId: string }> & T;

// Every write of a charge can change the fund, its valuation lines and the reads of its charges, so all have the one tag.
export const fundChargesApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getManagementFeeRates: builder.query<PagedList<ManagementFeeRate>, string>({
      query: (fundId) => `${base(fundId)}/management-fee-rates?pageSize=100`,
      providesTags: ["ManagedFund"],
    }),
    getManagementFeeRate: builder.query<ManagementFeeRate, OfRate>({
      query: ({ fundId, rateId }) => `${base(fundId)}/management-fee-rates/${rateId}`,
      providesTags: ["ManagedFund"],
    }),
    addManagementFeeRate: builder.mutation<{ id: string }, OfFund<{ body: RateBody }>>({
      query: ({ fundId, body }) => ({ url: `${base(fundId)}/management-fee-rates`, method: "POST", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    changeManagementFeeRate: builder.mutation<void, OfRate<{ body: RateBody & { rowVersion: string } }>>({
      query: ({ fundId, rateId, body }) => ({ url: `${base(fundId)}/management-fee-rates/${rateId}`, method: "PUT", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    removeManagementFeeRate: builder.mutation<void, OfRate>({
      query: ({ fundId, rateId }) => ({ url: `${base(fundId)}/management-fee-rates/${rateId}`, method: "DELETE" }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    getFundExpenses: builder.query<PagedList<FundExpense>, OfFund<{ status?: string; page?: number; pageSize: number }>>({
      query: ({ fundId, ...args }) => `${base(fundId)}/expenses${query(args)}`,
      providesTags: ["ManagedFund"],
    }),
    getFundExpense: builder.query<FundExpense, OfExpense>({
      query: ({ fundId, expenseId }) => `${base(fundId)}/expenses/${expenseId}`,
      providesTags: ["ManagedFund"],
    }),
    enterFundExpense: builder.mutation<{ id: string }, OfFund<{ body: ExpenseBody }>>({
      query: ({ fundId, body }) => ({ url: `${base(fundId)}/expenses`, method: "POST", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    changeFundExpense: builder.mutation<void, OfExpense<{ body: ExpenseBody & { rowVersion: string } }>>({
      query: ({ fundId, expenseId, body }) => ({ url: `${base(fundId)}/expenses/${expenseId}`, method: "PUT", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    removeFundExpense: builder.mutation<void, OfExpense>({
      query: ({ fundId, expenseId }) => ({ url: `${base(fundId)}/expenses/${expenseId}`, method: "DELETE" }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    approveFundExpense: builder.mutation<void, OfExpense<{ rowVersion: string }>>({
      query: ({ fundId, expenseId, rowVersion }) => ({
        url: `${base(fundId)}/expenses/${expenseId}/approve`,
        method: "POST",
        body: { rowVersion },
      }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    stopFundExpense: builder.mutation<void, OfExpense<{ body: { lastDay: string; reason: string; rowVersion: string } }>>({
      query: ({ fundId, expenseId, body }) => ({ url: `${base(fundId)}/expenses/${expenseId}/stop`, method: "POST", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    /** fund-charges R25: it takes no amount, so it sends no body. */
    payFundExpense: builder.mutation<{ id: string }, OfExpense>({
      query: ({ fundId, expenseId }) => ({ url: `${base(fundId)}/expenses/${expenseId}/pay`, method: "POST" }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    getFundChargePayments: builder.query<
      PagedList<FundChargePaymentSummary>,
      OfFund<{ open?: boolean; fundExpenseId?: string; page?: number; pageSize: number }>
    >({
      query: ({ fundId, ...args }) => `${base(fundId)}/fund-charge-payments${query(args)}`,
      providesTags: ["ManagedFund"],
    }),
    getFundChargePayment: builder.query<FundChargePayment, OfFund<{ paymentId: string }>>({
      query: ({ fundId, paymentId }) => `${base(fundId)}/fund-charge-payments/${paymentId}`,
      providesTags: ["ManagedFund"],
    }),
    payFundChargePayment: builder.mutation<void, OfFund<{ paymentId: string; rowVersion: string }>>({
      query: ({ fundId, paymentId, rowVersion }) => ({
        url: `${base(fundId)}/fund-charge-payments/${paymentId}/pay`,
        method: "POST",
        body: { rowVersion },
      }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    getFundChargeAccruals: builder.query<
      PagedList<FundChargeAccrual>,
      OfFund<{
        kind?: string;
        fundExpenseId?: string;
        /** "false" for the accruals with something left out. */
        complete?: string;
        from?: string;
        to?: string;
        page?: number;
        pageSize: number;
      }>
    >({
      query: ({ fundId, ...args }) => `${base(fundId)}/fund-charge-accruals${query(args)}`,
      providesTags: ["ManagedFund"],
    }),
  }),
});

export const {
  useGetManagementFeeRatesQuery,
  useGetManagementFeeRateQuery,
  useAddManagementFeeRateMutation,
  useChangeManagementFeeRateMutation,
  useRemoveManagementFeeRateMutation,
  useGetFundExpensesQuery,
  useGetFundExpenseQuery,
  useEnterFundExpenseMutation,
  useChangeFundExpenseMutation,
  useRemoveFundExpenseMutation,
  useApproveFundExpenseMutation,
  useStopFundExpenseMutation,
  usePayFundExpenseMutation,
  useGetFundChargePaymentsQuery,
  useGetFundChargePaymentQuery,
  usePayFundChargePaymentMutation,
  useGetFundChargeAccrualsQuery,
} = fundChargesApi;
