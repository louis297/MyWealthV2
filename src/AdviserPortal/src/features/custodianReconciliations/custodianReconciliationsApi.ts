import type { FundOfRecord } from "@/features/managedFunds/fundOfRecord";
import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

/** in-kind-transfers R59: the safekeeping account, or the fund safekeeping account, of a run or an overview entry. */
export type ReconciledSafekeepingAccount = {
  id: string;
  currency: string;
  custodianName: string;
  accountName: string;
  accountNumber: string;
  isActive: boolean;
};

/** managed-funds R33: one of the two accounts is null. */
export type ReconciledCustody = FundOfRecord & {
  safekeepingAccount: ReconciledSafekeepingAccount | null;
  fundSafekeepingAccount: ReconciledSafekeepingAccount | null;
};

/** The account at the custodian of a run or an overview entry, of either kind. */
export const reconciledSafekeepingAccount = (row: ReconciledCustody) => (row.safekeepingAccount ?? row.fundSafekeepingAccount)!;

/** The account by the field of its kind, as `POST /custodian-reconciliations`, its list and the report take it. */
export type SafekeepingAccountParameter = { safekeepingAccountId: string } | { fundSafekeepingAccountId: string };

export function safekeepingAccountParameter(row: ReconciledCustody): SafekeepingAccountParameter {
  const id = reconciledSafekeepingAccount(row).id;
  return row.managedFundId ? { fundSafekeepingAccountId: id } : { safekeepingAccountId: id };
}

export type CustodianFeedState = { lastSucceededAt: string | null; lastFailedAt: string | null; lastFailure: string | null };

/** R59: a run without its lines. */
export type CustodianReconciliationListItem = ReconciledCustody & {
  id: string;
  trigger: string;
  ranAt: string;
  ranBy: { id: string; name: string } | null;
  status: string;
  positionsAt: string | null;
  breakCount: number;
  timingCount: number;
  agreedCount: number;
  transfersInFlight: number;
  fillsNotDelivered: number;
};

export type CustodianReconciliationLine = {
  instrument: { id: string; symbol: string; name: string } | null;
  symbol: string;
  custodianQuantity: number;
  platformQuantity: number;
  difference: number;
  notProcessed: number;
  unsettledTrades: number;
  suspense: number;
  unbookedFills: number;
  unexplained: number;
  class: string;
};

export type CustodianReconciliation = CustodianReconciliationListItem & {
  feed: CustodianFeedState;
  lines: CustodianReconciliationLine[];
};

export type CustodianReconciliationOverviewEntry = ReconciledCustody & {
  custodianFeed: (CustodianFeedState & { positionsAt?: string | null }) | null;
  latest: CustodianReconciliationListItem | null;
};

export type CustodianReconciliationListArgs = { safekeepingAccountId?: string; fundSafekeepingAccountId?: string; page?: number };

export const custodianReconciliationsApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getCustodianReconciliationOverview: builder.query<PagedList<CustodianReconciliationOverviewEntry>, void>({
      query: () => "/custodian-reconciliations/overview",
      providesTags: ["CustodianReconciliation"],
    }),
    getCustodianReconciliations: builder.query<PagedList<CustodianReconciliationListItem>, CustodianReconciliationListArgs>({
      query: ({ safekeepingAccountId, fundSafekeepingAccountId, page }) => {
        const params = new URLSearchParams();
        if (safekeepingAccountId) {
          params.set("safekeepingAccountId", safekeepingAccountId);
        }
        if (fundSafekeepingAccountId) {
          params.set("fundSafekeepingAccountId", fundSafekeepingAccountId);
        }
        params.set("page", String(page ?? 1));
        params.set("pageSize", "20");
        return `/custodian-reconciliations?${params.toString()}`;
      },
      providesTags: ["CustodianReconciliation"],
    }),
    getCustodianReconciliation: builder.query<CustodianReconciliation, string>({
      query: (id) => `/custodian-reconciliations/${id}`,
      providesTags: (_result, _error, id) => [{ type: "CustodianReconciliation", id }],
    }),
    runCustodianReconciliation: builder.mutation<{ id: string }, SafekeepingAccountParameter>({
      query: (body) => ({ url: "/custodian-reconciliations", method: "POST", body }),
      invalidatesTags: ["CustodianReconciliation"],
    }),
  }),
});

export const {
  useGetCustodianReconciliationOverviewQuery,
  useGetCustodianReconciliationsQuery,
  useGetCustodianReconciliationQuery,
  useRunCustodianReconciliationMutation,
} = custodianReconciliationsApi;
