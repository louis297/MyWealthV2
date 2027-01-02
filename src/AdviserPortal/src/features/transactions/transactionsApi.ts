import type { TradeDocument, TradeDocuments } from "@/features/reports/reportsApi";
import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

/** trade-fees §8.1: the fee detail of a `Fee` cash leg. `amount` and `basisAmount` are in the quote currency. */
export type TransactionFee = {
  kind: string;
  /** The schedule used. Null for a fee kind without a schedule. */
  scheduleId: string | null;
  /** advisory-fee-collection R29: the charge an `Advisory` fee collected for; null on any other kind. */
  chargeId?: string | null;
  basisAmount: number;
  amount: number;
  currency: string;
};

/** fund-charges R40: the payment of a charge that a Transaction of a fund account booked. */
export type TransactionFundCharge = {
  managedFundId: string;
  managedFundName: string;
  fundChargePaymentId: string;
  kind: string;
  fundExpenseName: string | null;
  periodFrom: string;
  periodTo: string;
};

export type TransactionCash = {
  accountId: string;
  /** names-not-ids S1: the names as stored at the read. */
  accountName: string;
  customerId: string | null;
  customerName: string | null;
  /** managed-funds R14: set on a row of a fund account, whose Customer is null. */
  managedFundId?: string | null;
  managedFundName?: string | null;
  /** `Principal`, `Fee` (trade-fees §8.1) or `Tax` (interest-run R34). */
  role: string;
  /** In the Account currency. */
  amount: number;
  currency: string;
  /** Set on a `Fee` leg; null on a `Principal` leg. */
  fee: TransactionFee | null;
  /** interest-run R34: set on a `Tax` leg; null on any other. */
  tax?: TransactionTax | null;
};

/** interest-run R34: how a `Tax` leg was computed. `amount` is the tax, positive. */
export type TransactionTax = {
  kind: string;
  ratePercent: number;
  basisAmount: number;
  amount: number;
  currency: string;
};

/** interest-run R34: the period an interest posting pays. */
export type TransactionInterest = {
  periodFrom: string;
  periodTo: string;
  days: number;
  accruedAmount: number;
  grossAmount: number;
};

export type TransactionSecurity = {
  accountId: string;
  /** names-not-ids S1: the names as stored at the read. */
  accountName: string;
  customerId: string | null;
  customerName: string | null;
  /** managed-funds R14: set on a row of a fund account, whose Customer is null. */
  managedFundId?: string | null;
  managedFundName?: string | null;
  instrumentId: string;
  symbol: string;
  instrumentName: string;
  quantity: number;
  /** The cost the leg stores now. */
  cost: number;
  costCurrency: string;
  /** backdated-entries R31: on a leg a ledger replay restated, the cost it was posted with and the last restatement. */
  restated?: { postedCost: number; restatedAt: string } | null;
};

export type TransactionFx = {
  baseCurrency: string;
  quoteCurrency: string;
  /** Quote currency per 1 base currency. */
  rate: number;
  rateAsOfDate: string;
};

/** The process that wrote a transaction (transaction-source R10). `id` is the rebalance handle, or null. */
export type TransactionSource = {
  kind: string;
  id: string | null;
};

export type TransactionBankReceipt = {
  valueDate: string;
  reference: string | null;
  payerName: string | null;
  payerAccount: string | null;
};

export type Transaction = {
  id: string;
  tenantId: string;
  type: string;
  source?: TransactionSource;
  /** Legs on accounts the caller can see; each carries its own account and customer. */
  cash: TransactionCash[];
  bookedAt: string;
  memo?: string | null;
  reference?: string | null;
  originalTransactionId?: string | null;
  reversedByTransactionId?: string | null;
  rowVersion: string;
  security: TransactionSecurity[];
  /** The rate the transaction used (FX conversions and their reversals); otherwise null. */
  fx?: TransactionFx | null;
  /** The reason of an `Adjustment` and of its Reversal; otherwise null (adjustments R21). */
  adjustment?: { reason: string } | null;
  /** deposit-matching R36: the bank's details on a deposit and on its Reversal; otherwise null. */
  bankReceipt?: TransactionBankReceipt | null;
  /** withdrawals R41: the bank's details on a payout and on its Reversal; otherwise null. */
  payment?: TransactionPayment | null;
  /** interest-run R34: on an interest posting and its Reversal; otherwise null. */
  interest?: TransactionInterest | null;
  /** corporate-actions R37: on an entitlement posting and its Reversal; otherwise null. */
  corporateAction?: TransactionCorporateAction | null;
  /** orders R38: on an order fill and its Reversal; otherwise null. */
  execution?: TransactionExecution | null;
  /** migration-batches R31: where a migrated opening balance came from. */
  migration?: { asOfDate: string; previousProvider: string } | null;
  /** dividends R39: on a Dividend and its Reversal; otherwise null. */
  dividend?: TransactionDividend | null;
  /** in-kind-transfers R38: on a posting of an in-kind transfer and its Reversal; otherwise null. */
  inKindTransfer?: TransactionInKindTransfer | null;
  /** backdated-entries R31: on a Transaction that caused a ledger replay, the legs it restated; otherwise null. */
  ledgerReplay?: { restatedLegs: number } | null;
  /** advisory-fee-collection R29: the charge behind a `Fee` of kind `Advisory`; otherwise null. */
  advisoryFee?: TransactionAdvisoryFee | null;
  /** fund-dealing R45: the deal behind a `UnitIssue` or a `UnitCancellation`; otherwise null. */
  unitDealing?: TransactionUnitDealing | null;
  /** fund-charges R40: the payment behind a `Fee` of a fund charge; otherwise null. */
  fundCharge?: TransactionFundCharge | null;
  /** fund-pricing-errors R44: the pricing error behind a `UnitIssue` or a `UnitCompensation`; otherwise null. */
  pricingErrorCompensation?: TransactionPricingErrorCompensation | null;
  /** fund-pricing-errors R44: the pricing error that the firm paid the fund for; otherwise null. */
  pricingErrorPayment?: { managedFundId: string; pricingErrorId: string } | null;
  /** fund-tax R42: the tax line behind a `UnitCancellation` or a `UnitIssue`; otherwise null. */
  fundTax?: TransactionFundTax | null;
  /** fund-tax R42: the quarter whose tax this money paid, or refunded; otherwise null. */
  fundTaxPayment?: {
    managedFundId: string;
    difference: number;
    differenceReason: string | null;
    /** `amount` is above 0 for a tax and below 0 for a refund. */
    quarters: { fundTaxQuarterId: string; taxYear: number; quarter: number; amount: number }[];
    fundTaxQuarterId?: string;
  } | null;
};

/** fund-tax R42. */
export type TransactionFundTax = {
  managedFundId: string;
  managedFundName: string;
  fundTaxQuarterId: string;
  fundTaxLineId: string;
  taxYear: number;
  from: string;
  to: string;
  outcome: string;
};

/** fund-pricing-errors R44. */
export type TransactionPricingErrorCompensation = {
  managedFundId: string;
  managedFundName: string;
  pricingErrorId: string;
  compensationLineId: string;
  documents: { notice: TradeDocument | null };
};

/** fund-dealing R45. A compensation of a pricing error and the tax of a fund name no instruction. */
export type TransactionUnitDealing = {
  managedFundId: string;
  managedFundName: string;
  dealingInstructionId: string | null;
  pricingDay: string;
  unitPrice: number;
  units: number;
  documents: { confirmation: { executionId: string; status: string } | null };
};

/** advisory-fee-collection R29. */
export type TransactionAdvisoryFee = {
  chargeId: string;
  periodFrom: string;
  periodTo: string;
  days: number;
  chargeAmount: number;
};

/** in-kind-transfers R38: the transfer behind a StockIn or StockOut. The counterparty account is masked. */
export type TransactionInKindTransfer = {
  transferId: string;
  direction: string;
  counterpartyName: string;
  counterpartyAccount: string;
  changesBeneficialOwner: boolean;
  acquiredOn: string | null;
  settlementDate: string;
  custodianReference: string | null;
};

/** orders R38: the broker's execution behind a fill. */
export type TransactionExecution = {
  orderId: string;
  fillId: string;
  price: number;
  tradeDate: string;
  settlementDate: string;
  brokerReference: string | null;
  settledAt: string | null;
  /** trade-settlement R34: when the broker took the fill back. */
  brokenAt?: string | null;
  /** trade-confirmation R25: the documents of the fill. */
  documents?: TradeDocuments | null;
};

/**
 * dividends R39: the dividend a Dividend pays. Amounts are in `currency`, the dividend's currency. A dividend entered
 * by hand on an External account has no corporate action, and may have no amount per share and no ex-date
 * (external-income R26).
 */
export type TransactionDividend = {
  corporateActionId: string | null;
  instrument: { id: string; symbol: string; name: string };
  quantity: number;
  amountPerShare: number | null;
  currency: string;
  taxSource: string;
  imputationCredit: number;
  reinvestedQuantity: number | null;
  reinvestmentPrice: number | null;
  exDate: string | null;
  recordDate: string | null;
  paymentDate: string | null;
};

/** corporate-actions R37: the event behind an entitlement posting. */
export type TransactionCorporateAction = {
  id: string;
  kind: string;
  ratioNew: number;
  ratioHeld: number;
  exDate: string;
  recordDate: string | null;
  paymentDate: string | null;
  quantityBefore: number;
  quantityAfter: number;
};

export type TransactionPayment = {
  valueDate: string;
  reference: string | null;
  payeeName: string | null;
  payeeAccount: string | null;
};

export type TransactionListArgs = {
  page?: number;
  accountId?: string;
  customerId?: string;
  type?: string;
};


/** transaction-create-routes R2: the create routes the portal sends a hand entry to, under `/transactions`. */
export type HandEntryRoute =
  | "transfer-in"
  | "transfer-out"
  | "interest"
  | "buy"
  | "sell"
  | "stock-in"
  | "stock-out"
  | "split"
  | "bonus"
  | "scrip";

/**
 * transaction-create-routes R16–R18: the body of `stock-in` (with `cost`), `stock-out` (without), and of `split`,
 * `bonus` and `scrip`, where `quantity` is the new total of the holding from `bookedAt`.
 */
export type CreateStockMovementBody = {
  accountId: string;
  instrumentId: string;
  quantity: number;
  cost?: number;
  bookedAt?: string;
  memo: string | null;
  reference: string | null;
};

/** transaction-create-routes R14: the body of `buy` and `sell`, with the caller's numbers at the top level. */
export type CreateTradeBody = {
  accountId: string;
  instrumentId: string;
  quantity: number;
  price: number;
  fee?: number;
  fxRate?: number;
  bookedAt?: string;
  memo: string | null;
  reference: string | null;
};

/** transaction-create-routes R11, R12: the body of `transfer-in` and `transfer-out`; the amount is above 0. */
export type CreateCashEntryBody = {
  accountId: string;
  amount: number;
  bookedAt?: string;
  memo: string | null;
};

/** external-income R5: one tax an outside payer withheld, as entered. */
export type EnteredTaxBody = { kind: string; ratePercent: number; amount: number };

/** external-income R22, transaction-create-routes R13: the body of `interest`; with `taxes` the amount is the gross. */
export type CreateInterestBody = {
  accountId: string;
  amount: number;
  bookedAt?: string;
  memo: string | null;
  reference: string | null;
  taxes?: EnteredTaxBody[];
};

/** external-income R11: `POST /transactions/dividend`. Amounts are in the instrument's quote currency. */
export type CreateDividendBody = {
  accountId: string;
  instrumentId: string;
  quantity: number;
  grossAmount: number;
  amountPerShare?: number;
  taxSource: string;
  imputationCredit?: number;
  taxes?: EnteredTaxBody[];
  fxRate?: number;
  exDate?: string;
  recordDate?: string;
  paymentDate?: string;
  bookedAt?: string;
  memo: string | null;
  reference: string | null;
};

export type CreateInternalTransferBody = {
  fromAccountId: string;
  toAccountId: string;
  amount: number;
  bookedAt?: string;
  memo: string | null;
  reference: string | null;
};

/** Exactly one of sellAmount / buyAmount. */
export type FxQuoteBody = {
  fromAccountId: string;
  toAccountId: string;
  sellAmount?: number;
  buyAmount?: number;
  bookedAt?: string;
};

export type FxQuote = {
  baseCurrency: string;
  quoteCurrency: string;
  rate: number;
  rateAsOfDate: string;
  sell: { amount: number; currency: string };
  buy: { amount: number; currency: string };
};

/**
 * Between Custodial Accounts: one amount and the quoted `expectedRate`. Between External Accounts: both amounts and
 * no `expectedRate` (external-caller-numbers R15, R16).
 */
export type CreateFxConversionBody = FxQuoteBody & {
  expectedRate?: number;
  bookedAt?: string;
  memo: string | null;
  reference: string | null;
};


export const transactionsApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getTransactions: builder.query<PagedList<Transaction>, TransactionListArgs | void>({
      query: (args) => {
        const params = new URLSearchParams();
        params.set("page", String(args?.page ?? 1));
        params.set("pageSize", "20");
        if (args?.accountId) {
          params.set("accountId", args.accountId);
        }
        if (args?.customerId) {
          params.set("customerId", args.customerId);
        }
        if (args?.type) {
          params.set("type", args.type);
        }
        return `/transactions?${params.toString()}`;
      },
      providesTags: ["Transaction"],
    }),
    getTransaction: builder.query<Transaction, string>({
      query: (id) => `/transactions/${id}`,
      providesTags: (_result, _error, id) => [{ type: "Transaction", id }],
    }),
    createHandEntry: builder.mutation<
      { id: string },
      {
        route: HandEntryRoute;
        body: CreateCashEntryBody | CreateInterestBody | CreateTradeBody | CreateStockMovementBody;
        idempotencyKey: string;
      }
    >({
      query: ({ route, body, idempotencyKey }) => ({
        url: `/transactions/${route}`,
        method: "POST",
        body,
        headers: { "Idempotency-Key": idempotencyKey },
      }),
      invalidatesTags: ["Transaction", "Account"],
    }),
    createDividend: builder.mutation<{ id: string }, { body: CreateDividendBody; idempotencyKey: string }>({
      query: ({ body, idempotencyKey }) => ({
        url: "/transactions/dividend",
        method: "POST",
        body,
        headers: { "Idempotency-Key": idempotencyKey },
      }),
      invalidatesTags: ["Transaction", "Account"],
    }),
    createInternalTransfer: builder.mutation<
      { id: string },
      { body: CreateInternalTransferBody; idempotencyKey: string }
    >({
      query: ({ body, idempotencyKey }) => ({
        url: "/transactions/transfer",
        method: "POST",
        body,
        headers: { "Idempotency-Key": idempotencyKey },
      }),
      invalidatesTags: ["Transaction", "Account"],
    }),
    getFxQuote: builder.query<FxQuote, FxQuoteBody>({
      query: (body) => ({ url: "/transactions/fx/quote", method: "POST", body }),
      keepUnusedDataFor: 0,
    }),
    createFxConversion: builder.mutation<
      { id: string },
      { body: CreateFxConversionBody; idempotencyKey: string }
    >({
      query: ({ body, idempotencyKey }) => ({
        url: "/transactions/fx",
        method: "POST",
        body,
        headers: { "Idempotency-Key": idempotencyKey },
      }),
      invalidatesTags: ["Transaction", "Account"],
    }),
    reverseTransaction: builder.mutation<{ id: string }, { id: string; idempotencyKey: string }>({
      query: ({ id, idempotencyKey }) => ({
        url: `/transactions/${id}/reverse`,
        method: "POST",
        body: {},
        headers: { "Idempotency-Key": idempotencyKey },
      }),
      invalidatesTags: ["Transaction", "Account"],
    }),
  }),
});

export const {
  useGetTransactionsQuery,
  useGetTransactionQuery,
  useCreateHandEntryMutation,
  useCreateDividendMutation,
  useCreateInternalTransferMutation,
  useGetFxQuoteQuery,
  useCreateFxConversionMutation,
  useReverseTransactionMutation,
} = transactionsApi;
