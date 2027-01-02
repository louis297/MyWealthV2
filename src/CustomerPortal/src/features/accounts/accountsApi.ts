import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

export type Account = {
  id: string;
  name: string;
  type: string;
  custodyMode: string;
  currency: string;
  cashBalance: number;
  status: string;
  /** client-money-accounts R14: set on a Custodial account, null on an External one. */
  depositReference?: string | null;
  /** interest-run R35: unposted daily accruals, 8 decimals; 0 on an External account. */
  accruedInterest?: number;
  interestAccruedThrough?: string | null;
  /** dividends R17: whether dividends with a reinvestment plan are paid in shares; false on an External account. */
  reinvestDividends?: boolean;
  /** valuation-run R20, closed-day-valuations R20: the last day stored, on either custody mode; null before the first. */
  valuedThrough?: string | null;
  /** advisory-fee-accrual R25, advisory-fee-collection R26: the accruals not billed yet, 8 decimals. */
  accruedAdvisoryFee?: number;
  /** advisory-fee-accrual R25: the last UTC day accrued through, or null. */
  advisoryFeeAccruedThrough?: string | null;
  /** advisory-fee-collection R26: the advisory fee the Customer owes on the account. */
  unpaidAdvisoryFee?: number;
  /** fund-dealing R45: the units that waiting redemptions set aside, one entry for each fund; empty when there are none. */
  reservedUnits?: ReservedUnits[];
  /** account-closure R27: the Account's latest account closure, or null. */
  closure?: {
    id: string;
    status: string;
    payoutAmount: number;
    withdrawalId: string | null;
    requestedAt: string;
    completedAt: string | null;
  } | null;
};

export type ReservedUnits = { managedFundId: string; symbol: string; units: number };

/** advisory-fee-accrual R27: a schedule row as an Account reads it. */
export type AdvisoryFeeRates = { id: string; effectiveFrom: string; bands: { from: number; ratePercent: number }[] };

export type AccountAdvisoryFeeSchedule = {
  currency: string;
  current: AdvisoryFeeRates | null;
  upcoming: AdvisoryFeeRates[];
};

/** advisory-fee-collection R27: a charge as a Customer reads it; a waiver has no note and no person. */
export type AdvisoryFeeCharge = {
  id: string;
  currency: string;
  periodFrom: string;
  periodTo: string;
  days: number;
  averageValue: number;
  amount: number;
  collectedAmount: number;
  waivedAmount: number;
  unpaidAmount: number;
};

/** account-closure R25, advisory-fee-at-closure R14: the two amounts of a closure. */
export type AccountClosureFee = { id: string; advisoryFeeCollected: number; advisoryFeeWaived: number };

/** valuation-run R17: one stored valuation of an Account, in its currency. */
export type StoredValuation = {
  date: string;
  currency: string;
  cash: number;
  holdingsValue: number;
  total: number;
  complete: boolean;
  unvaluedCount: number;
};

/** account-valuation R6, cost-on-a-past-day R18: one holding of a valuation of a day. */
export type ValuationHolding = {
  instrumentId: string;
  symbol: string;
  name: string;
  quantity: number;
  ledgerQuantity: number;
  status: string;
  price: { amount: number; currency: string; date: string; source: string } | null;
  marketValue: number | null;
  /** 1 unit of the quote currency in the Account's currency. */
  fx: { rate: number; date: string; source: string } | null;
  value: number | null;
  costStatus: string;
  cost: number | null;
  costCurrency: string | null;
  averageCost: number | null;
  unrealisedGain: number | null;
};

/** account-valuation R6: the valuation of one day of an own account (C54). */
export type AccountValuation = {
  accountId: string;
  date: string;
  currency: string;
  cash: number;
  holdings: ValuationHolding[];
  holdingsValue: number;
  total: number;
  complete: boolean;
  unvaluedCount: number;
};

/** valuation-run R18: the stored valuation of one day of a Custodial account. */
export type StoredValuationOfDay = AccountValuation & { runId: string; valuedAt: string };

/** client-money-accounts R22: where to pay in to an Open Custodial account. */
export type DepositInstructions = {
  accountId: string;
  currency: string;
  reference: string;
  bankName: string;
  accountName: string;
  accountNumber: string;
};

export type Holding = {
  id: string;
  instrumentId?: string;
  symbol: string;
  name: string;
  quantity: number;
  /** orders R41, in-kind-transfers R43: the quantity live sell orders and transfers out reserve. */
  reservedQuantity?: number;
  /** in-kind-transfers R43: bought on the platform and not settled yet. */
  unsettledQuantity?: number;
};

/** fund-dealing R43: an Open managed fund of the Customer's firm that has a unit, with the fields that this portal shows. */
export type DealingFund = {
  managedFundId: string;
  name: string;
  baseCurrency: string;
  instrumentId: string;
  symbol: string;
  /** The latest published unit price and its pricing day, or null before the first. */
  lastPrice: { date: string; price: number } | null;
  /** fund-update R42: the latest quarter end whose fund update is released, or null. */
  latestFundUpdate: string | null;
};

/** fund-update R42: a released fund update of a fund. */
export type ReleasedFundUpdate = { quarterEnd: string; releasedAt: string };

/** fund-tax R41: the tax of the account for an applied quarter of a fund. The units, the price and the amount are null when nothing
 * was cancelled or issued. */
export type FundTaxLine = {
  id: string;
  from: string;
  to: string;
  /** 8 decimals; below 0 it is a loss. */
  attributedAmount: number;
  ratePercent: number;
  rateBasis: string;
  tax: number;
  foreignTaxCreditsUsed: number;
  imputationCreditsUsed: number;
  netTax: number;
  outcome: string;
  price: number | null;
  units: number | null;
  /** What the fund owes Inland Revenue for the line; on an `Exited` one the value of the units that were cancelled. */
  amount: number | null;
  documents: { exitNotice: { executionId: string; status: string } | null };
};

/** fund-tax-statements R49: the tax of the account for a tax year in one fund, in NZD, with its lines, oldest first. */
export type FundTaxSummary = {
  managedFundId: string;
  managedFundName: string;
  symbol: string;
  taxYear: number;
  certificateReference: string;
  through: string;
  final: boolean;
  attributedIncome: number;
  grossTax: number;
  foreignTaxCreditsUsed: number;
  imputationCreditsUsed: number;
  netTax: number;
  foreignTaxCreditsNotUsed: number;
  zeroRatedIncome: number;
  zeroRatedForeignTaxCredits: number;
  zeroRatedImputationCredits: number;
  exitPayment: number;
  unitsCancelled: number;
  unitsIssued: number;
  rateAtYearEnd: number;
  rateChanged: boolean;
  byRate: { ratePercent: number; attributedIncome: number; grossTax: number; creditsUsed: number; netTax: number }[];
  lines: FundTaxLine[];
};

/** fund-dealing R41: an application or a redemption of the Customer. The units, the price and the amount are null until it is
 * dealt. */
export type DealingInstruction = {
  id: string;
  kind: string;
  status: string;
  managedFundName: string;
  symbol: string;
  currency: string;
  /** How a redemption was asked for: `Units`, `Amount` or `All`; null on an application. */
  form: string | null;
  requestedAmount: number | null;
  requestedUnits: number | null;
  pricingDay: string;
  units: number | null;
  price: number | null;
  amount: number | null;
  enteredAt: string;
  /** Whether its money has arrived, or it has none (R12). */
  settled: boolean;
  rejectedReason: string | null;
  documents: UnitDocuments;
};

/** fund-dealing R40: the Unit Confirmation of a deal; null when there is none. */
export type UnitDocuments = { confirmation: { executionId: string; status: string } | null };

/** orders R15: an order as the Customer reads it; no memo, no cancel note and no send attempts. */
export type CustomerOrder = {
  id: string;
  instrument: { id: string; symbol: string; name: string };
  side: string;
  quantity: number;
  filledQuantity: number;
  status: string;
  placedAt: string;
  closedAt: string | null;
  /** rebalances R27: the rebalance that placed the order; null on a person's order. */
  rebalanceId?: string | null;
};

export type ActivityCash = {
  accountId: string;
  amount: number;
  currency: string;
  /** `Principal`, `Fee` or `Tax` (interest-run R34). */
  role?: string;
  /** interest-run R34: the tax detail of a `Tax` leg. */
  tax?: { kind: string; ratePercent: number; basisAmount: number; amount: number; currency: string } | null;
};

export type ActivityFx = {
  baseCurrency: string;
  quoteCurrency: string;
  rate: number;
  rateAsOfDate: string;
};

export type Activity = {
  id: string;
  type: string;
  bookedAt: string;
  memo: string | null;
  /** Legs on the caller's own accounts only. */
  cash: ActivityCash[];
  /** The rate used by an FX conversion (or its reversal); otherwise null. */
  fx?: ActivityFx | null;
  /** deposit-matching R36: the bank's details on a deposit and its Reversal; otherwise null. */
  bankReceipt?: ActivityBankReceipt | null;
  /** transaction-source R10: the process that wrote the transaction. */
  source?: { kind: string; id: string | null } | null;
  /** withdrawals R41: the bank's details on a payout and its Reversal; otherwise null. */
  payment?: { valueDate: string; reference: string | null; payeeName: string | null; payeeAccount: string | null } | null;
  /** interest-run R34: the period an interest posting pays; otherwise null. */
  interest?: { periodFrom: string; periodTo: string; days: number; accruedAmount: number; grossAmount: number } | null;
  /** The security legs on the caller's own accounts. */
  security?: { accountId: string; instrumentId: string; symbol: string; quantity: number }[];
  /** orders R38: the broker's execution behind an order fill; otherwise null. */
  execution?: {
    orderId: string;
    price: number;
    tradeDate: string;
    settlementDate: string;
    brokerReference: string | null;
    settledAt: string | null;
    /** trade-settlement R34: when the broker took the fill back. */
    brokenAt?: string | null;
    /** trade-confirmation R25: the confirmation and the cancellation notice of the fill. */
    documents?: {
      confirmation: { executionId: string; status: string } | null;
      cancellation: { executionId: string; status: string } | null;
    } | null;
  } | null;
  /** migration-batches R31: where a migrated opening balance came from; otherwise null. */
  migration?: { asOfDate: string; previousProvider: string } | null;
  /** in-kind-transfers R38: the transfer behind a StockIn or StockOut; otherwise null. */
  inKindTransfer?: { transferId: string; direction: string; counterpartyName: string; settlementDate: string } | null;
  /** dividends R39: the dividend a Dividend pays; otherwise null. A hand-entered one on an External account has no
   * corporate action and may have no amount per share and no ex-date (external-income R26). */
  dividend?: {
    corporateActionId: string | null;
    instrument: { id: string; symbol: string; name: string };
    quantity: number;
    amountPerShare: number | null;
    currency: string;
    imputationCredit: number;
    reinvestedQuantity: number | null;
    reinvestmentPrice: number | null;
    exDate: string | null;
    paymentDate: string | null;
  } | null;
  /** fund-dealing R45: the deal behind a UnitIssue or a UnitCancellation, its units above 0 for both; otherwise null. Units moved for
   * a pricing error or for tax have no instruction. */
  unitDealing?: {
    managedFundId: string;
    managedFundName: string;
    dealingInstructionId: string | null;
    pricingDay: string;
    unitPrice: number;
    units: number;
    documents: UnitDocuments;
  } | null;
  /** fund-pricing-errors R44: what the account was given for a pricing error of a fund, with its notice; otherwise null. */
  pricingErrorCompensation?: {
    managedFundName: string;
    documents: { notice: { executionId: string; status: string } | null };
  } | null;
  /** fund-tax R42: the quarter whose tax cancelled the units or whose credit issued them; otherwise null. */
  fundTax?: { managedFundName: string; from: string; to: string; outcome: string } | null;
  /** corporate-actions R37: the event behind an entitlement posting; otherwise null. */
  corporateAction?: {
    id: string;
    kind: string;
    ratioNew: number;
    ratioHeld: number;
    exDate: string;
    recordDate: string | null;
    paymentDate: string | null;
    quantityBefore: number;
    quantityAfter: number;
  } | null;
  /** advisory-fee-collection R29: the charge behind an advisory fee; otherwise null. */
  advisoryFee?: { chargeId: string; periodFrom: string; periodTo: string; days: number; chargeAmount: number } | null;
};

/** withdrawals R25: a withdrawal as the Customer reads it; the payee number is masked, no memo, no note. */
/** in-kind-transfers R28: a transfer as the Customer reads it; no memo, no send attempts and no decision note. */
export type CustomerInKindTransfer = {
  id: string;
  accountId: string;
  direction: string;
  instrument: { id: string; symbol: string; name: string };
  quantity: number;
  counterparty: { name: string };
  status: string;
  requestedAt: string;
  decision: { at: string } | null;
  setAside: { at: string } | null;
  completedAt: string | null;
};

export type CustomerWithdrawal = {
  id: string;
  amount: number;
  currency: string;
  status: string;
  requestedAt: string;
  nominatedBankAccount: { bankName: string; accountNumber: string };
};

export type ActivityBankReceipt = {
  valueDate: string;
  reference: string | null;
  payerName: string | null;
  payerAccount: string | null;
};

/** advice-assignments R20: `advice` only while the portfolio follows advice that is in force, else `null`. */
export type AccountPortfolio = {
  advice: { portfolio: { name: string }; adviceRecord: { id: string; title: string; givenOn: string } } | null;
};

export const accountsApi = api.injectEndpoints({
  endpoints: (builder) => ({
    /** One custody group of the caller's accounts (customer-portal C16). */
    getAccounts: builder.query<PagedList<Account>, string>({
      query: (custodyMode) => `/accounts?custodyMode=${encodeURIComponent(custodyMode)}&page=1&pageSize=100`,
      providesTags: ["Account"],
    }),
    // customer-portal-due-diligence C106: whether the Customer has an account at all, of any status.
    getAccountCount: builder.query<PagedList<Account>, void>({
      query: () => "/accounts?page=1&pageSize=1",
      providesTags: ["Account"],
    }),
    getAccount: builder.query<Account, string>({
      query: (id) => `/accounts/${id}`,
      providesTags: ["Account"],
    }),
    /** C47: the stored valuations of a range, newest first, at most 100 days a page. */
    getAccountValuations: builder.query<PagedList<StoredValuation>, { id: string; from: string; to: string }>({
      query: ({ id, from, to }) => `/accounts/${id}/valuations?from=${from}&to=${to}&pageSize=100`,
      providesTags: ["Account"],
    }),
    /** C54: the valuation read of one day, asked again each time. */
    getAccountValuationOfDay: builder.query<AccountValuation, { id: string; date: string }>({
      query: ({ id, date }) => `/accounts/${id}/valuation?date=${date}`,
      providesTags: ["Account"],
    }),
    /** C54: the stored valuation of one day, or 404. */
    getStoredValuationOfDay: builder.query<StoredValuationOfDay, { id: string; date: string }>({
      query: ({ id, date }) => `/accounts/${id}/valuations/${date}`,
      providesTags: ["Account"],
    }),
    getCashBalance: builder.query<
      {
        cashBalance: number;
        currency: string;
        reservedCash?: number;
        availableCash?: number;
        /** orders R44: the net cash of sales that have not settled. */
        unsettledCash?: number;
        /** orders R44: available cash minus unsettled cash. */
        withdrawableCash?: number;
        /** advisory-fee-collection R26: the advisory fee owed, taken off what can be withdrawn. */
        unpaidAdvisoryFee?: number;
      },
      string
    >({
      query: (id) => `/accounts/${id}/cash-balance`,
    }),
    /** C62: the rates that apply to the account today and later. */
    getAdvisoryFeeSchedule: builder.query<AccountAdvisoryFeeSchedule, string>({
      query: (id) => `/accounts/${id}/advisory-fee-schedule`,
    }),
    /** C64: the charges of the account, the latest period first, 12 to a read. */
    getAdvisoryFeeCharges: builder.query<PagedList<AdvisoryFeeCharge>, { id: string; page: number }>({
      query: ({ id, page }) => `/accounts/${id}/advisory-fee-charges?page=${page}&pageSize=12`,
    }),
    /** C66: the advisory fee a closure took and waived. */
    getAccountClosure: builder.query<AccountClosureFee, { id: string; closureId: string }>({
      query: ({ id, closureId }) => `/accounts/${id}/closures/${closureId}`,
    }),
    /** C32: the Customer's orders on one account, newest first. */
    getAccountOrders: builder.query<PagedList<CustomerOrder>, string>({
      query: (accountId) => `/orders?accountId=${encodeURIComponent(accountId)}&page=1&pageSize=100`,
      providesTags: ["Order"],
    }),
    /** customer-portal-advice C124: the portfolio of an own account, with the advice it follows. */
    getAccountPortfolio: builder.query<AccountPortfolio, string>({
      query: (accountId) => `/accounts/${encodeURIComponent(accountId)}/portfolio`,
      providesTags: ["Account"],
    }),
    /** C24: the Customer's withdrawals from one account. */
    getAccountWithdrawals: builder.query<PagedList<CustomerWithdrawal>, string>({
      query: (accountId) => `/withdrawals?accountId=${encodeURIComponent(accountId)}&page=1&pageSize=100`,
      providesTags: ["Withdrawal"],
    }),
    getAccountInKindTransfers: builder.query<PagedList<CustomerInKindTransfer>, string>({
      query: (accountId) => `/in-kind-transfers?accountId=${encodeURIComponent(accountId)}&page=1&pageSize=100`,
      providesTags: ["InKindTransfer"],
    }),
    getDepositInstructions: builder.query<DepositInstructions, string>({
      query: (id) => `/accounts/${id}/deposit-instructions`,
      providesTags: ["Account"],
    }),
    getHoldings: builder.query<{ items: Holding[] }, string>({
      query: (id) => `/accounts/${id}/holdings`,
    }),
    /** customer-portal-fund-units C140: the Open funds of the Customer's firm that have a unit. */
    getDealingFunds: builder.query<PagedList<DealingFund>, void>({
      query: () => "/dealing-funds?pageSize=100",
    }),
    /** customer-portal-fund-tax C156: the latest 8 released fund updates of each fund, by the id of the fund. A fund whose read failed
     * is left out, and takes nothing from the others. */
    getReleasedFundUpdates: builder.query<Record<string, PagedList<ReleasedFundUpdate>>, string[]>({
      queryFn: async (managedFundIds, _api, _options, read) => {
        const lists = await Promise.all(
          managedFundIds.map(async (id) => {
            const { data } = await read(`/dealing-funds/${id}/fund-updates?pageSize=8`);
            return [id, data as PagedList<ReleasedFundUpdate> | undefined] as const;
          }),
        );
        return { data: Object.fromEntries(lists.flatMap(([id, list]) => (list ? [[id, list]] : []))) };
      },
    }),
    /** customer-portal-fund-tax C164: the tax of an own account, the latest tax year first. */
    getFundTaxSummaries: builder.query<PagedList<FundTaxSummary>, string>({
      query: (id) => `/accounts/${id}/fund-tax-summaries?pageSize=20`,
    }),
    /** customer-portal-fund-units C144: the newest 20 applications and redemptions on one account. */
    getAccountDealingInstructions: builder.query<PagedList<DealingInstruction>, string>({
      query: (accountId) => `/dealing-instructions?accountId=${encodeURIComponent(accountId)}&pageSize=20`,
    }),
    /** customer-portal C177: a page of the Transactions on one account, newest first. */
    getActivity: builder.query<PagedList<Activity>, { accountId: string; page: number }>({
      query: ({ accountId, page }) => `/transactions?accountId=${encodeURIComponent(accountId)}&page=${page}&pageSize=20`,
      providesTags: ["Transaction"],
    }),
  }),
});

export const {
  useGetAccountOrdersQuery,
  useGetAccountPortfolioQuery,
  useGetAccountWithdrawalsQuery,
  useGetAccountInKindTransfersQuery,
  useGetAccountsQuery,
  useGetAccountCountQuery,
  useGetAccountQuery,
  useGetAccountValuationsQuery,
  useGetAccountValuationOfDayQuery,
  useGetStoredValuationOfDayQuery,
  useGetCashBalanceQuery,
  useGetDepositInstructionsQuery,
  useGetHoldingsQuery,
  useGetDealingFundsQuery,
  useGetReleasedFundUpdatesQuery,
  useGetFundTaxSummariesQuery,
  useGetAccountDealingInstructionsQuery,
  useGetActivityQuery,
  useGetAdvisoryFeeScheduleQuery,
  useGetAdvisoryFeeChargesQuery,
  useGetAccountClosureQuery,
} = accountsApi;
