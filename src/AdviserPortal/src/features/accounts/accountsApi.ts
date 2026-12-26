import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

export type CustodyMode = "External" | "Custodial";

/** account-closure R27: the Account's latest account closure on the account item. */
export type AccountClosureSummary = {
  id: string;
  status: string;
  payoutAmount: number;
  withdrawalId: string | null;
  requestedAt: string;
  completedAt: string | null;
};

/** Who an Account is of: a Customer, with the name as stored at the read (accounts-list-filters R2), or a managed fund
 * (managed-funds R14). */
export type AccountOwner =
  | { customerId: string; customerName: string; managedFundId?: null; managedFundName?: null }
  | { customerId: null; customerName: null; managedFundId: string; managedFundName: string };

/** An Account of a Customer. */
export type CustomerAccount = Extract<Account, { customerId: string }>;

/** managed-funds R14: an Account of a managed fund. */
export type FundAccount = Extract<Account, { customerId: null }>;

export type Account = AccountOwner & {
  id: string;
  tenantId: string;
  name: string;
  type: string;
  custodyMode: string;
  currency: string;
  // client-money-accounts R14: set on a Custodial account, null on an External one.
  depositReference?: string | null;
  cashBalance: number;
  /** withdrawals R35: the sum of the open withdrawals; 0 on an External account. */
  reservedCash?: number;
  /** withdrawals R35: cash balance minus reserved cash. */
  availableCash?: number;
  /** orders R44: the net cash of posted sell fills that have not settled; 0 on an External account. */
  unsettledCash?: number;
  /** orders R44: available cash minus unsettled cash, never below 0. */
  withdrawableCash?: number;
  /** fund-dealing R45: the units of each fund that the waiting redemptions hold back; empty when none is reserved. */
  reservedUnits?: { managedFundId: string; symbol: string; units: number }[];
  status: string;
  isActive: boolean;
  rowVersion: string;
  /** account-closure R27: null when the Account has no closure. */
  closure?: AccountClosureSummary | null;
  /** interest-run R35: unposted daily accruals, 8 decimals; 0 on an External account. */
  accruedInterest?: number;
  /** interest-run R35: the last UTC day accrued through, or null. */
  interestAccruedThrough?: string | null;
  /** dividends R17: the account's reinvestment election; false on an External account. */
  reinvestDividends?: boolean;
  /** dividends R52: dividends that went ex with an entitlement of this account and are not paid yet. */
  pendingDividends?: number;
  /** valuation-run R20, closed-day-valuations R20: the last day stored, on either custody mode; null before the first. */
  valuedThrough?: string | null;
  /** advisory-fee-accrual R25, advisory-fee-collection R26: the accruals not billed yet, 8 decimals. */
  accruedAdvisoryFee?: number;
  /** advisory-fee-accrual R25: the last UTC day accrued through, or null. */
  advisoryFeeAccruedThrough?: string | null;
  /** advisory-fee-collection R26: the unpaid part of the Account's charges; 0 on an External account. */
  unpaidAdvisoryFee?: number;
};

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

/** account-valuation R6, cost-on-a-past-day R18: the price of a line, in the quote currency. */
export type ValuationPrice = { amount: number; currency: string; date: string; source: string };

/** account-valuation R11: 1 unit of the quote currency in the Account's currency. */
export type ValuationFx = { rate: number; date: string; source: string };

/** account-valuation R6, cost-on-a-past-day R18: one holding of a valuation of a day. */
export type ValuationHolding = {
  instrumentId: string;
  symbol: string;
  name: string;
  quantity: number;
  ledgerQuantity: number;
  status: string;
  price: ValuationPrice | null;
  marketValue: number | null;
  fx: ValuationFx | null;
  value: number | null;
  costStatus: string;
  cost: number | null;
  costCurrency: string | null;
  averageCost: number | null;
  unrealisedGain: number | null;
};

/** account-valuation R6: the valuation read of one day of an Account. */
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

export type AccountListArgs = {
  page?: number;
  pageSize?: number;
  customerId?: string;
  /** managed-funds R14: the accounts of one fund. */
  managedFundId?: string;
  type?: string;
  custodyMode?: CustodyMode;
  /** deposit-matching R37: at most one Account, matched exactly. */
  depositReference?: string;
  /** advisory-fee-collection R26: only the accounts that owe an advisory fee. */
  hasUnpaidAdvisoryFee?: boolean;
  /** accounts-list-filters R5: the account's name, the Customer's name or the account's id. */
  search?: string;
  /** accounts-list-filters R6: the accounts of one status; every status when absent. */
  status?: "Open" | "Closed";
};

export type CreateAccountBody = {
  customerId: string;
  name: string;
  type: string;
  custodyMode: CustodyMode;
  currency: string;
};

// client-money-accounts R22: where to pay in to an Open Custodial account.
export type DepositInstructions = {
  accountId: string;
  currency: string;
  reference: string;
  bankName: string;
  accountName: string;
  accountNumber: string;
};

export type AccountHolding = {
  id: string;
  accountId: string;
  instrumentId: string;
  symbol: string;
  name: string;
  quantity: number;
  cost: number;
  costCurrency: string;
  /** orders R41: the quantity live sell orders reserve. */
  reservedQuantity?: number;
  /** orders R41: quantity minus reserved quantity. */
  availableQuantity?: number;
  /** in-kind-transfers R43: bought on the platform and not settled yet. */
  unsettledQuantity?: number;
  /** in-kind-transfers R43: what a transfer out may take now. */
  transferableQuantity?: number;
};

export const accountsApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getAccounts: builder.query<PagedList<Account>, AccountListArgs | void>({
      query: (args) => {
        const params = new URLSearchParams();
        params.set("page", String(args?.page ?? 1));
        params.set("pageSize", String(args?.pageSize ?? 20));
        if (args?.customerId) {
          params.set("customerId", args.customerId);
        }
        if (args?.managedFundId) {
          params.set("managedFundId", args.managedFundId);
        }
        if (args?.type) {
          params.set("type", args.type);
        }
        if (args?.custodyMode) {
          params.set("custodyMode", args.custodyMode);
        }
        if (args?.depositReference) {
          params.set("depositReference", args.depositReference);
        }
        if (args?.hasUnpaidAdvisoryFee) {
          params.set("hasUnpaidAdvisoryFee", "true");
        }
        if (args?.search) {
          params.set("search", args.search);
        }
        if (args?.status) {
          params.set("status", args.status);
        }
        return `/accounts?${params.toString()}`;
      },
      providesTags: ["Account"],
    }),
    getAccount: builder.query<Account, string>({
      query: (id) => `/accounts/${id}`,
      providesTags: (_result, _error, id) => [{ type: "Account", id }],
    }),
    /** D109: the stored valuations of a range, newest first, at most 100 days a page. */
    getAccountValuations: builder.query<PagedList<StoredValuation>, { id: string; from: string; to: string }>({
      query: ({ id, from, to }) => `/accounts/${id}/valuations?from=${from}&to=${to}&pageSize=100`,
      providesTags: (_result, _error, { id }) => [{ type: "Account", id }],
    }),
    /** adviser-portal-valuation-of-a-day VD4: the valuation read of one day, asked again each time (VD15). */
    getAccountValuationOfDay: builder.query<AccountValuation, { id: string; date: string }>({
      query: ({ id, date }) => `/accounts/${id}/valuation?date=${date}`,
      providesTags: (_result, _error, { id }) => [{ type: "Account", id }],
    }),
    /** adviser-portal-valuation-of-a-day VD4: the stored valuation of one day, or 404. */
    getStoredValuationOfDay: builder.query<StoredValuationOfDay, { id: string; date: string }>({
      query: ({ id, date }) => `/accounts/${id}/valuations/${date}`,
      providesTags: (_result, _error, { id }) => [{ type: "Account", id }],
    }),
    getAccountHoldings: builder.query<{ items: AccountHolding[] }, string>({
      query: (id) => `/accounts/${id}/holdings`,
      providesTags: (_result, _error, id) => [{ type: "Account", id }],
    }),
    getDepositInstructions: builder.query<DepositInstructions, string>({
      query: (id) => `/accounts/${id}/deposit-instructions`,
      providesTags: (_result, _error, id) => [{ type: "Account", id }],
    }),
    createAccount: builder.mutation<{ id: string }, CreateAccountBody>({
      query: (body) => ({
        url: "/accounts",
        method: "POST",
        body,
      }),
      invalidatesTags: ["Account"],
    }),
    closeAccount: builder.mutation<void, { id: string; rowVersion: string }>({
      query: ({ id, rowVersion }) => ({
        url: `/accounts/${id}/close`,
        method: "POST",
        body: { rowVersion },
      }),
      invalidatesTags: (_result, _error, arg) => [{ type: "Account", id: arg.id }, "Account"],
    }),
    setDividendReinvestment: builder.mutation<void, { id: string; reinvest: boolean; rowVersion: string }>({
      query: ({ id, reinvest, rowVersion }) => ({
        url: `/accounts/${id}/dividend-reinvestment`,
        method: "PUT",
        body: { reinvest, rowVersion },
      }),
      invalidatesTags: (_result, _error, arg) => [{ type: "Account", id: arg.id }, "Account"],
    }),
    reopenAccount: builder.mutation<void, { id: string; rowVersion: string }>({
      query: ({ id, rowVersion }) => ({
        url: `/accounts/${id}/reopen`,
        method: "POST",
        body: { rowVersion },
      }),
      invalidatesTags: (_result, _error, arg) => [{ type: "Account", id: arg.id }, "Account"],
    }),
  }),
});

export const {
  useGetAccountsQuery,
  useGetAccountQuery,
  useGetAccountHoldingsQuery,
  useGetAccountValuationsQuery,
  useGetAccountValuationOfDayQuery,
  useGetStoredValuationOfDayQuery,
  useGetDepositInstructionsQuery,
  useCreateAccountMutation,
  useCloseAccountMutation,
  useReopenAccountMutation,
  useSetDividendReinvestmentMutation,
} = accountsApi;
