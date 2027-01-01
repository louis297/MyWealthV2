import { query } from "@/features/managedFunds/managedFundsApi";
import type { TradeDocument } from "@/features/reports/reportsApi";
import type { OutgoingPayment } from "@/features/tradeSettlements/PaymentsTable";
import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

/** fund-dealing R43: what a person who deals in a fund reads of it. An Adviser reads no more of a fund. */
export type DealingFund = {
  managedFundId: string;
  name: string;
  baseCurrency: string;
  instrumentId: string;
  symbol: string;
  lastPrice: { date: string; price: number } | null;
  heldDate: string | null;
  /** The pricing day and the cut-off that an instruction entered now would get. */
  nextPricingDay: string;
  nextCutOffAt: string;
  cutOffTime: string;
  minimumApplicationAmount: number;
  minimumHoldingUnits: number;
  priceDecimals: number;
  unitDecimals: number;
  /** fund-update R42: the latest quarter end whose fund update is released, or null. */
  latestFundUpdate: string | null;
};

export type DealingKind = "Application" | "Redemption";
export type RedemptionForm = "Units" | "Amount" | "All";

/** fund-dealing R41: a dealing instruction as a list item has it. */
export type DealingInstruction = {
  id: string;
  kind: string;
  status: string;
  managedFundId: string;
  managedFundName: string;
  symbol: string;
  accountId: string;
  accountName: string;
  customerId: string;
  customerName: string;
  currency: string;
  /** How a redemption was asked for; null on an application. */
  form: string | null;
  requestedAmount: number | null;
  requestedUnits: number | null;
  pricingDay: string;
  cutOffAt: string;
  /** Null until it is dealt, as are the price and the amount. */
  units: number | null;
  price: number | null;
  amount: number | null;
  enteredAt: string;
  settled: boolean;
  rejectedReason: string | null;
  documents: { confirmation: TradeDocument | null };
};

type Person = { id: string; name: string };

/** fund-dealing R42: a dealing instruction read by itself. */
export type DealingInstructionDetail = DealingInstruction & {
  firstPricingDay: string;
  canCancel: boolean;
  enteredBy: Person | null;
  memo: string | null;
  allUnits: boolean;
  dealtAt: string | null;
  transactionId: string | null;
  dealingSettlementId: string | null;
  cancelledBy: Person | null;
  cancelledAt: string | null;
  rowVersion: string;
};

/** fund-dealing R6: what the platform works out itself, such as the price and the pricing day, is not sent. */
export type DealingInstructionBody = {
  kind: DealingKind;
  managedFundId: string;
  accountId: string;
  amount?: number;
  form?: RedemptionForm;
  units?: number;
  memo: string | null;
};

export type DealingInstructionListArgs = {
  kind?: string;
  status?: string;
  managedFundId?: string;
  accountId?: string;
  pricingDay?: string;
  from?: string;
  to?: string;
  page?: number;
  pageSize: number;
};

/** fund-dealing R44: a payment between the Customers' bank account and the bank account of a fund. */
export type DealingSettlement = {
  id: string;
  pricingDay: string;
  direction: string;
  currency: string;
  amount: number;
  instructionCount: number;
  reference: string;
  status: string;
  failure: string | null;
  paidAt: string | null;
  receivedAt: string | null;
};

/** The number is masked by the server. */
export type DealingBankAccount = { kind: string; id: string; accountName: string; accountNumber: string | null };

/** A side with no active bank account when the settlement was stored is null. */
export type DealingSettlementDetail = DealingSettlement & {
  payingAccount: DealingBankAccount | null;
  receivingAccount: DealingBankAccount | null;
  instructions: { id: string; accountName: string; customerName: string; amount: number }[];
  /** fund-pricing-errors R44: what a settlement of the direction `Compensation` pays; empty on any other. */
  compensationLines: { id: string; pricingErrorId: string; accountName: string; customerName: string; amount: number }[];
  payments: OutgoingPayment[];
  rowVersion: string;
};

const settlements = (fundId: string) => `/managed-funds/${fundId}/dealing-settlements`;

/** adviser-portal-fund-dealing "Calls". An instruction reserves cash or units of its account and waits on its fund, so a write
 * reads the accounts and the funds again. */
export const unitDealingApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getDealingFunds: builder.query<PagedList<DealingFund>, void>({
      query: () => "/dealing-funds?pageSize=100",
      providesTags: ["ManagedFund"],
    }),
    getDealingInstructions: builder.query<PagedList<DealingInstruction>, DealingInstructionListArgs>({
      query: (args) => `/dealing-instructions${query(args)}`,
      providesTags: ["DealingInstruction"],
    }),
    getDealingInstruction: builder.query<DealingInstructionDetail, string>({
      query: (id) => `/dealing-instructions/${id}`,
      providesTags: ["DealingInstruction"],
    }),
    enterDealingInstruction: builder.mutation<{ id: string }, { body: DealingInstructionBody; idempotencyKey: string }>({
      query: ({ body, idempotencyKey }) => ({
        url: "/dealing-instructions",
        method: "POST",
        body,
        headers: { "Idempotency-Key": idempotencyKey },
      }),
      invalidatesTags: (_result, error) => (error ? [] : ["DealingInstruction", "Account", "ManagedFund"]),
    }),
    cancelDealingInstruction: builder.mutation<void, { id: string; rowVersion: string }>({
      query: ({ id, rowVersion }) => ({ url: `/dealing-instructions/${id}/cancel`, method: "POST", body: { rowVersion } }),
      invalidatesTags: (_result, error) => (error ? [] : ["DealingInstruction", "Account", "ManagedFund"]),
    }),
    getDealingSettlements: builder.query<PagedList<DealingSettlement>, { fundId: string; open: boolean; page?: number }>({
      query: ({ fundId, open, page }) => `${settlements(fundId)}${query({ open, page, pageSize: 20 })}`,
      providesTags: ["ManagedFund"],
    }),
    getDealingSettlement: builder.query<DealingSettlementDetail, { fundId: string; settlementId: string }>({
      query: ({ fundId, settlementId }) => `${settlements(fundId)}/${settlementId}`,
      providesTags: ["ManagedFund"],
    }),
    payDealingSettlement: builder.mutation<void, { fundId: string; settlementId: string; rowVersion: string }>({
      query: ({ fundId, settlementId, rowVersion }) => ({
        url: `${settlements(fundId)}/${settlementId}/pay`,
        method: "POST",
        body: { rowVersion },
      }),
      invalidatesTags: (_result, error) => (error ? [] : ["DealingInstruction", "Account", "ManagedFund"]),
    }),
  }),
});

export const {
  useGetDealingFundsQuery,
  useGetDealingInstructionsQuery,
  useGetDealingInstructionQuery,
  useEnterDealingInstructionMutation,
  useCancelDealingInstructionMutation,
  useGetDealingSettlementsQuery,
  useGetDealingSettlementQuery,
  usePayDealingSettlementMutation,
} = unitDealingApi;
