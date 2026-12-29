import { query } from "@/features/managedFunds/managedFundsApi";
import type { TradeDocument } from "@/features/reports/reportsApi";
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

type PersonRef = { id: string; name: string };

/** fund-pricing-errors R42: a day of a pricing error, as the server worked it out. */
export type PricingErrorDay = {
  date: string;
  publishedPrice: number;
  basis: string;
  pricedNetAssetValue: number;
  unitsOnIssue: number;
  priceDecimals: number;
  correctNetAssetValue: number;
  correctPrice: number;
  errorPercent: number;
  thresholdPercent: number;
  reachesThreshold: boolean;
  /** Below 0 for a day whose value was too low. */
  overstatement: number;
  managementFeeExcess: number;
  dealCount: number;
};

/** fund-pricing-errors R42. Three figures are null until the error is applied. */
export type PricingErrorTotals = {
  disadvantagedCount: number;
  advantagedCount: number;
  unaffectedCount: number;
  belowMinimumCount: number;
  compensation: number;
  belowMinimumAmount: number;
  unitsIssued: number | null;
  amountPaid: number | null;
  amountOutsidePlatform: number | null;
  fundLoss: number;
  managementFeeExcess: number;
  minimumCompensationAmount: number;
};

/** fund-pricing-errors R42: a pricing error read by itself. `allowed` names the steps it takes now. */
export type PricingError = PricingErrorSummary & {
  managedFundId: string;
  cause: string;
  noticeText: string | null;
  days: PricingErrorDay[];
  totals: PricingErrorTotals;
  firmPayment: { amount: number; reference: string; status: string; receivedAt: string | null; transactionId: string | null };
  proposal: { outcome: string; reason: string; proposedBy: PersonRef; proposedAt: string } | null;
  approvedBy: PersonRef | null;
  approvedAt: string | null;
  enteredBy: PersonRef;
  appliedDay: string | null;
  appliedAt: string | null;
  correctedOn: string | null;
  preventionSteps: string | null;
  allowed: string[];
  rowVersion: string;
};

/** fund-pricing-errors R12: the body of a pricing error, sent whole. An empty field is null, and the server says at the field what
 * it asks. */
export type PricingErrorBody = {
  cause: string;
  foundOn: string | null;
  noticeText: string | null;
  days: { date: string | null; correctNetAssetValue: number | null }[];
};

/** fund-pricing-errors R43: what one account is owed, or gained. `expectedRemedy` is what the line would get now. */
export type CompensationLine = {
  id: string;
  accountId: string;
  accountName: string;
  customerId: string;
  customerName: string;
  position: string;
  /** Below 0 for an account that got too much. */
  loss: number;
  units: number | null;
  amount: number | null;
  belowMinimum: boolean;
  remedy: string | null;
  expectedRemedy: string | null;
  transactionId: string | null;
  dealingSettlementId: string | null;
  /** Of a line that a settlement pays. */
  settled: boolean | null;
  appliedAt: string | null;
  paidOutside: { paidOn: string; note: string; by: PersonRef; at: string } | null;
  documents: { notice: TradeDocument | null };
  rowVersion: string;
};

/** fund-pricing-errors R43: a deal at a price of the error, as it was dealt and at the correct price. */
export type PricingErrorDeal = {
  /** Null on a deal of tax. */
  dealingInstructionId: string | null;
  pricingDay: string;
  kind: string;
  form: string | null;
  accountId: string;
  accountName: string;
  customerId: string;
  customerName: string;
  publishedPrice: number;
  correctPrice: number;
  units: number;
  amount: number;
  correctUnits: number;
  correctAmount: number;
  unitsShort: number;
  cashShort: number;
  loss: number;
  compensationLineId: string;
  fundTaxLineId: string | null;
};

/** fund-pricing-errors R21, R22: the steps to an outcome, and what each sends. */
export type PricingErrorStep =
  | { action: "propose"; body: { outcome: string; reason: string; rowVersion: string } }
  | { action: "withdraw" | "approve"; body: { rowVersion: string } };

const fundPath = (fundId: string) => `/managed-funds/${fundId}`;

type OfFund<T = object> = { fundId: string } & T;
type OfError<T = object> = OfFund<{ errorId: string } & T>;

const errorPath = ({ fundId, errorId }: OfError) => `${fundPath(fundId)}/pricing-errors/${errorId}`;

/** adviser-portal-fund-pricing-errors "Calls". A write to a pricing error changes the fund and its prices, so a read of one has the
 * tag of the fund. A price check has none: it values each day again (R5), and a page asks for it each time it opens. */
export const pricingErrorsApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getUnitPriceChecks: builder.query<{ items: UnitPriceCheck[] }, OfFund<{ from: string; to: string }>>({
      query: ({ fundId, from, to }) => `${fundPath(fundId)}/unit-price-checks${query({ from, to })}`,
    }),
    getUnitPriceDayCheck: builder.query<UnitPriceDayCheck, OfFund<{ date: string }>>({
      query: ({ fundId, date }) => `${fundPath(fundId)}/unit-price-checks/${date}`,
    }),
    getPricingErrors: builder.query<
      PagedList<PricingErrorSummary>,
      OfFund<{ status?: string; open?: boolean; page?: number; pageSize: number }>
    >({
      query: ({ fundId, ...args }) => `${fundPath(fundId)}/pricing-errors${query(args)}`,
      providesTags: ["ManagedFund"],
    }),
    getPricingError: builder.query<PricingError, OfError>({
      query: (ids) => errorPath(ids),
      providesTags: ["ManagedFund"],
    }),
    getCompensationLines: builder.query<
      PagedList<CompensationLine>,
      OfError<{ position?: string; remedy?: string; belowMinimum?: boolean; page: number; pageSize: number }>
    >({
      query: ({ fundId, errorId, ...args }) => `${errorPath({ fundId, errorId })}/compensation-lines${query(args)}`,
      providesTags: ["ManagedFund"],
    }),
    getPricingErrorDeals: builder.query<PagedList<PricingErrorDeal>, OfError<{ page: number; pageSize: number }>>({
      query: ({ fundId, errorId, ...args }) => `${errorPath({ fundId, errorId })}/deals${query(args)}`,
      providesTags: ["ManagedFund"],
    }),
    recordCompensationPayment: builder.mutation<
      void,
      OfError<{ lineId: string; body: { paidOn: string; note: string; rowVersion: string } }>
    >({
      query: ({ lineId, body, ...ids }) => ({ url: `${errorPath(ids)}/compensation-lines/${lineId}/record-payment`, method: "POST", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    recordPricingError: builder.mutation<{ id: string }, OfFund<{ body: PricingErrorBody }>>({
      query: ({ fundId, body }) => ({ url: `${fundPath(fundId)}/pricing-errors`, method: "POST", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    changePricingError: builder.mutation<void, OfError<{ body: PricingErrorBody & { rowVersion: string } }>>({
      query: ({ body, ...ids }) => ({ url: errorPath(ids), method: "PUT", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    deletePricingError: builder.mutation<void, OfError>({
      query: (ids) => ({ url: errorPath(ids), method: "DELETE" }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    takePricingErrorStep: builder.mutation<void, OfError<{ step: PricingErrorStep }>>({
      query: ({ step, ...ids }) => ({ url: `${errorPath(ids)}/${step.action}`, method: "POST", body: step.body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    writePricingErrorFollowUp: builder.mutation<
      void,
      OfError<{ body: { correctedOn: string | null; preventionSteps: string | null; rowVersion: string } }>
    >({
      query: ({ body, ...ids }) => ({ url: `${errorPath(ids)}/follow-up`, method: "PUT", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
  }),
});

export const {
  useGetUnitPriceChecksQuery,
  useGetUnitPriceDayCheckQuery,
  useGetPricingErrorsQuery,
  useGetPricingErrorQuery,
  useGetCompensationLinesQuery,
  useGetPricingErrorDealsQuery,
  useRecordCompensationPaymentMutation,
  useRecordPricingErrorMutation,
  useChangePricingErrorMutation,
  useDeletePricingErrorMutation,
  useTakePricingErrorStepMutation,
  useWritePricingErrorFollowUpMutation,
} = pricingErrorsApi;
