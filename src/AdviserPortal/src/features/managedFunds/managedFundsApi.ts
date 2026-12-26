import { api } from "@/shared/api/api";

/** fund-units R41: the unit of a fund. `heldDate` is the day whose price is held, `dealtThrough` the last day whose
 * instructions are dealt, and `waitingInstructions` how many wait for a price (fund-dealing R45). */
export type ManagedFundUnit = {
  instrumentId: string;
  symbol: string;
  launchPrice: number;
  pricedThrough: string | null;
  heldDate: string | null;
  lastPrice: { date: string; price: number } | null;
  unitsOnIssue: number;
  dealtThrough: string | null;
  waitingInstructions: number;
};

export type ManagedFundAccount = { id: string; currency: string; name: string; status: string };

/** managed-funds R8, §8.1: a fund as a list item has it. */
export type ManagedFund = {
  id: string;
  tenantId: string;
  name: string;
  baseCurrency: string;
  startDate: string;
  supervisorName: string | null;
  custodianName: string | null;
  status: string;
  isActive: boolean;
  valuedThrough: string | null;
  /** Null for a fund with no unit. */
  unit: ManagedFundUnit | null;
  /** fund-charges R40: the rate of today (UTC), or null. */
  managementFee: { ratePercent: number; effectiveFrom: string } | null;
  openFundChargePayments: number;
  accounts: ManagedFundAccount[];
  rowVersion: string;
};

/** managed-funds R17: active and inactive. */
export type ManagedFundBankAccount = {
  id: string;
  currency: string;
  bankName: string;
  accountName: string;
  accountNumber: string;
  isActive: boolean;
};

/** managed-funds R18: active and inactive. */
export type ManagedFundSafekeepingAccount = {
  id: string;
  currency: string;
  custodianName: string;
  accountName: string;
  accountNumber: string;
  isActive: boolean;
};

/** The fund read by itself. */
export type ManagedFundDetail = ManagedFund & {
  bankAccounts: ManagedFundBankAccount[];
  safekeepingAccounts: ManagedFundSafekeepingAccount[];
};

export const managedFundsApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getManagedFund: builder.query<ManagedFundDetail, string>({
      query: (id) => `/managed-funds/${id}`,
      providesTags: (_result, _error, id) => [{ type: "ManagedFund", id }],
    }),
  }),
});

export const { useGetManagedFundQuery } = managedFundsApi;
