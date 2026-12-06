import { api } from "@/shared/api/api";
import type { FoldLine } from "@/features/dashboard/dashboardApi";

// account-performance R24–R26, customer-performance R19–R21, performance-report R1–R4: the two performance reads.
// adviser-portal-performance "Calls": a page sends `from` or nothing, and never `to`.

/** A return after or before advisory fees, in percent with 4 decimals, and a year's when the period is above 365 days. */
export type ReturnFigure = { returnPercent: number | null; annualisedPercent: number | null };

export type TimeWeightedStatus = "Ok" | "OpeningIncomplete" | "ClosingIncomplete" | "FlowNotValued" | "NoCapital";
export type MoneyWeightedStatus = TimeWeightedStatus | "NoSolution";

export type TimeWeightedReturn = {
  status: TimeWeightedStatus;
  approximate: boolean;
  bridgedDays: number;
  noCapitalDays: number;
  unlinkedGain: number | null;
  net: ReturnFigure;
  gross: ReturnFigure;
};

export type MoneyWeightedFigure = ReturnFigure & { status: MoneyWeightedStatus };

export type MoneyWeightedReturn = { net: MoneyWeightedFigure; gross: MoneyWeightedFigure };

export type PerformanceAmounts = {
  moneyIn: number | null;
  moneyOut: number | null;
  withholdingTax: number | null;
  advisoryFees: number | null;
  tradeFees: number | null;
  income: number | null;
  foreignTax: number | null;
  gain: number | null;
  gainBeforeAdvisoryFees: number | null;
};

export type ReturnMonth = {
  /** `yyyy-MM`. */
  month: string;
  from: string;
  to: string;
  dayCount: number;
  through: string | null;
  endValue: number | null;
  moneyIn: number | null;
  moneyOut: number | null;
  advisoryFees: number | null;
  approximate: boolean;
  net: { returnPercent: number | null; toDatePercent: number | null };
  gross: { returnPercent: number | null; toDatePercent: number | null };
};

export type FlowEffect = "Flow" | "WithholdingTax" | "AdvisoryFee" | "Internal";

export type PerformanceFlow = {
  date: string;
  transactionId: string;
  type: string;
  effect: FlowEffect;
  /** Signed, in the Account's currency; null for a flow that could not be valued. */
  amount: number | null;
  instrumentId: string | null;
  quantity: number | null;
  valuedFrom: string | null;
};

export type DayStatus = "Daily" | "Bridged" | "Incomplete" | "NoCapital";

export type PerformanceDay = {
  date: string;
  value: number | null;
  complete: boolean;
  moneyIn: number | null;
  moneyOut: number | null;
  advisoryFee: number | null;
  contributed: number | null;
  status: DayStatus;
  factor: number | null;
  grossFactor: number | null;
  index: number | null;
  grossIndex: number | null;
};

/** What the two reads share: the period, the figures and the days. */
export type Performance = {
  currency: string;
  from: string | null;
  to: string | null;
  dayCount: number | null;
  firstDay: string | null;
  valuedThrough: string | null;
  startValue: number | null;
  endValue: number | null;
  amounts: PerformanceAmounts | null;
  timeWeighted: TimeWeightedReturn | null;
  moneyWeighted: MoneyWeightedReturn | null;
  months: ReturnMonth[];
  flows: PerformanceFlow[];
  days: PerformanceDay[];
};

export type AccountPerformance = Performance & {
  accountId: string;
  status: "Ok" | "NotCustodial" | "NotValued";
};

export type CustomerAccountPerformance = {
  accountId: string;
  currency: string;
  from: string;
  to: string;
  dayCount: number;
  startValue: number | null;
  endValue: number | null;
  amounts: PerformanceAmounts;
  timeWeighted: TimeWeightedReturn;
  moneyWeighted: MoneyWeightedReturn;
};

export type CustomerPerformanceFlow = Omit<PerformanceFlow, "effect"> & {
  accountId: string;
  effect: FlowEffect;
  /** The currency of the account; `amount` is in it, `value` in the reporting currency. */
  currency: string;
  value: number | null;
};

export type CustomerPerformanceDay = PerformanceDay & {
  accounts: number;
  incompleteAccounts: number;
  missingAccounts: number;
  currencies: FoldLine[];
};

export type CustomerPerformance = Omit<Performance, "flows" | "days"> & {
  customerId: string;
  status: "Ok" | "NoCustodialAccount" | "NotValued";
  accounts: CustomerAccountPerformance[];
  flows: CustomerPerformanceFlow[];
  days: CustomerPerformanceDay[];
};

function query(path: string, from: string | undefined) {
  return from ? `${path}?from=${from}` : path;
}

export const performanceApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getAccountPerformance: builder.query<AccountPerformance, { id: string; from?: string }>({
      query: ({ id, from }) => query(`/accounts/${id}/performance`, from),
      providesTags: (_result, _error, { id }) => [{ type: "Account", id }],
    }),
    getCustomerPerformance: builder.query<CustomerPerformance, { id: string; from?: string }>({
      query: ({ id, from }) => query(`/users/customers/${id}/performance`, from),
      providesTags: (_result, _error, { id }) => [{ type: "Customer", id }],
    }),
  }),
});

export const { useGetAccountPerformanceQuery, useGetCustomerPerformanceQuery } = performanceApi;
