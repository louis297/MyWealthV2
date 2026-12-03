import { api } from "@/shared/api/api";

export type NetWorthCurrency = {
  currency: string;
  assets: {
    cash: number;
    holdings: number;
    total: number;
  };
  liabilities: {
    total: number;
  };
  net: number;
};

/** One currency of an FX fold (valuation-history R12). Only a `Folded` line has a `value`. */
export type FoldLine = {
  currency: string;
  total: number;
  status: "Folded" | "NoRate" | "StaleRate";
  fx: { rate: number; date: string; source: string } | null;
  value: number | null;
};

/** The market value of a top holding in the reporting currency; only a `Folded` one has a `value` (net-worth-breakdown-fold R8). */
export type HoldingFold = Pick<FoldLine, "status" | "fx" | "value">;

/** The per-currency net of now in the Tenant's reporting currency (valuation-history R14). */
export type FoldedTotal = {
  currency: string;
  total: number;
  complete: boolean;
  currencies: FoldLine[];
};

/** One day of the funds under management series (valuation-history R12). */
export type FundsDay = {
  date: string;
  currencies: FoldLine[];
  total: number;
  complete: boolean;
  accounts: number;
  incompleteAccounts: number;
  missingAccounts: number;
};

export type FundsUnderManagement = {
  reportingCurrency: string;
  from: string;
  to: string;
  days: FundsDay[];
};

export type NetWorth = {
  asOf: string;
  currencies: NetWorthCurrency[];
  /** Both net-worth reads always send it (valuation-history R14). */
  folded: FoldedTotal;
  breakdowns: {
    /** By name; each entry with the fold of its net per currency (net-worth-breakdown-fold R4). */
    byCustomer: {
      customerId: string;
      name: string;
      currencies: NetWorthCurrency[];
      folded: FoldedTotal;
    }[];
    byAccountType: {
      type: string;
      currencies: NetWorthCurrency[];
      folded: FoldedTotal;
    }[];
    /** One entry per custody mode with an Open account in scope, Custodial first (custody-mode-grouping R4). */
    byCustodyMode: {
      custodyMode: string;
      currencies: NetWorthCurrency[];
      folded: FoldedTotal;
    }[];
    /** Ranked by the value in the reporting currency, the holdings not folded last, at most 10 (net-worth-breakdown-fold R10, R11). */
    topHoldings: {
      instrumentId: string;
      symbol: string;
      quantity: number;
      marketValue: number;
      currency: string;
      folded: HoldingFold;
    }[];
  };
};

export const dashboardApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getNetWorth: builder.query<NetWorth, void>({
      query: () => "/net-worth",
      providesTags: ["NetWorth"],
    }),
    /** D107: `from` only; `to` is the last final day. */
    getFundsUnderManagement: builder.query<FundsUnderManagement, string>({
      query: (from) => `/net-worth/funds-under-management?from=${from}`,
      providesTags: ["NetWorth"],
    }),
    getCustomerNetWorth: builder.query<NetWorth, string>({
      query: (id) => `/users/customers/${id}/net-worth`,
      providesTags: (_result, _error, id) => [{ type: "NetWorth", id }],
    }),
  }),
});

export const { useGetNetWorthQuery, useGetCustomerNetWorthQuery, useGetFundsUnderManagementQuery } = dashboardApi;
