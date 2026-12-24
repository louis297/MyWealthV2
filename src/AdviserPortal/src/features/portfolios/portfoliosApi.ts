import type { FetchBaseQueryError } from "@reduxjs/toolkit/query";
import type { Account } from "@/features/accounts/accountsApi";
import type { PersonRef } from "@/features/dueDiligence/dueDiligenceApi";
import type { StatusTone } from "@/components/portal";
import type { RiskQuestionnaire } from "@/features/advice/adviceApi";
import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

/** portfolio-purpose R10: one asset category row of an Instrument, the category by its API name. */
export type AssetCategoryRow = { category: string; percent: number };

/** portfolio-purpose R22 to R24: the asset mix. The growth share is null while a part is not categorised. */
export type AssetMix = {
  categories: { category: string; share: number }[];
  notCategorised: number;
  growthShare: number | null;
};

/** portfolio-purpose R15: a risk profile the firm says the portfolio suits, and whether it is on the firm's list now. */
export type SuitedProfile = { name: string; onList: boolean };

export type PortfolioLine = {
  instrumentId: string;
  /** names-not-ids S2: the symbol and the name of the Instrument as stored at the read, a disabled one too. */
  symbol: string;
  name: string;
  targetWeight: number;
  sortOrder: number;
  assetCategories: AssetCategoryRow[];
};

/** portfolio-purpose R20: who stated what a portfolio is for, by the name of that day. `id` is `null` for a SystemAdmin. */
export type PurposeStatedBy = { id: string | null; name: string };

export type Portfolio = {
  id: string;
  tenantId: string;
  name: string;
  baseCurrency: string;
  isActive: boolean;
  driftAbsolute: number;
  driftRelative: number;
  minimumTrade: number;
  cashResidualPercent: number;
  rowVersion: string;
  lines: PortfolioLine[];
  description: string | null;
  objective: string | null;
  suitedProfiles: SuitedProfile[];
  purposeStatedAt: string | null;
  purposeStatedBy: PurposeStatedBy | null;
  assetMix: AssetMix;
};

export type PortfolioLineInput = {
  instrumentId: string;
  targetWeight: number;
};

/** rebalances R25: the newest rebalance of an assignment. */
export type AssignmentRebalance = {
  id: string;
  status: string;
  failure: { code: string; message: string } | null;
  proposedAt: string;
  endedAt: string | null;
};

/** advice-assignments R18: the advice link of an assignment, with the status the platform works out at the read. */
export type AssignmentAdvice = {
  status: string;
  recommendation: { id: string; action: string; portfolio: { id: string; name: string } | null } | null;
  adviceRecord: {
    id: string;
    title: string;
    givenOn: string | null;
    status: string;
    replaced: boolean;
    decision: string | null;
  } | null;
  note: string | null;
  linkedBy: PersonRef | null;
  linkedAt: string | null;
};

/** advice-assignments R19: one assignment of the history. `removed` is null for one that ended before it was kept. */
export type AssignmentLine = {
  id: string;
  portfolio: { id: string; name: string };
  status: string;
  assignedAt: string;
  assignedBy: PersonRef | null;
  removed: { at: string; by: PersonRef | null; kind: string } | null;
  advice: AssignmentAdvice;
};

export type AccountPortfolio = {
  accountId: string;
  portfolioId: string;
  status: string;
  /** Optional for fixtures written before it. */
  advice?: AssignmentAdvice | null;
  rebalance: AssignmentRebalance | null;
};

/** rebalances R10: the answer of a route that proposes a rebalance. */
export type RebalanceProposal = { status: string; rebalanceId: string };

export type AssignedAccount = {
  account: Account;
  assignment: AccountPortfolio;
};

export type RebalanceAccepted = {
  jobId: string;
  accounts: { accountId: string; handle: string }[];
};

export type UpdatePortfolioBody = {
  rowVersion: string;
  name: string;
  lines: PortfolioLineInput[];
};

export type CreatePortfolioBody = {
  name: string;
  baseCurrency: string;
  lines: PortfolioLineInput[];
  driftAbsolute?: number;
  driftRelative?: number;
  minimumTrade?: number;
  cashResidualPercent?: number;
  description?: string;
  objective?: string;
  suitedProfiles?: string[];
};

/** portfolio-purpose R17: the whole purpose, each part stated. */
export type PortfolioPurposeBody = {
  description: string | null;
  objective: string | null;
  suitedProfiles: string[];
  rowVersion: string;
};

/** advice-review R27, R28: naming the advice of an assignment, and ending it, closes the review reasons about it. */
const closesAdviceReasons = ["AdviceReview", "AdviceReviewReasons"] as const;

export const portfoliosApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getPortfolios: builder.query<PagedList<Portfolio>, { page?: number; pageSize?: number } | void>({
      query: (args) => {
        const params = new URLSearchParams();
        params.set("page", String(args?.page ?? 1));
        params.set("pageSize", String(args?.pageSize ?? 20));
        return `/portfolios?${params.toString()}`;
      },
      providesTags: ["Portfolio"],
    }),
    createPortfolio: builder.mutation<{ id: string }, CreatePortfolioBody>({
      query: (body) => ({
        url: "/portfolios",
        method: "POST",
        body,
      }),
      invalidatesTags: ["Portfolio"],
    }),
    getAccountPortfolio: builder.query<AccountPortfolio, string>({
      query: (accountId) => `/accounts/${accountId}/portfolio`,
      providesTags: (_result, _error, accountId) => [{ type: "Account", id: accountId }],
    }),
    rebalanceAccount: builder.mutation<RebalanceProposal, string>({
      query: (accountId) => ({
        url: `/accounts/${accountId}/rebalance`,
        method: "POST",
      }),
      invalidatesTags: (_result, _error, accountId) => [{ type: "Account", id: accountId }, "Portfolio", "Rebalance"],
    }),
    unassignPortfolio: builder.mutation<void, string>({
      query: (accountId) => ({
        url: `/accounts/${accountId}/portfolio`,
        method: "DELETE",
      }),
      invalidatesTags: (_result, _error, accountId) => [{ type: "Account", id: accountId }, "Portfolio", "Rebalance", ...closesAdviceReasons],
    }),
    assignPortfolio: builder.mutation<
      RebalanceProposal,
      { accountId: string; portfolioId: string; recommendationId?: string; adviceNote?: string }
    >({
      // advice-assignments R8: a field that names nothing is left out.
      query: ({ accountId, ...body }) => ({
        url: `/accounts/${accountId}/portfolio`,
        method: "POST",
        body,
      }),
      invalidatesTags: (_result, _error, arg) => [{ type: "Account", id: arg.accountId }, "Portfolio", "Rebalance", ...closesAdviceReasons],
    }),
    linkAssignmentAdvice: builder.mutation<void, { accountId: string; recommendationId: string | null; adviceNote: string | null }>({
      query: ({ accountId, ...body }) => ({ url: `/accounts/${accountId}/portfolio/advice`, method: "POST", body }),
      invalidatesTags: (_result, error, arg) => (error ? [] : [{ type: "Account", id: arg.accountId }, ...closesAdviceReasons]),
    }),
    getPortfolioAssignments: builder.query<AssignmentLine[], string>({
      query: (accountId) => `/accounts/${accountId}/portfolio/assignments`,
      providesTags: (_result, _error, accountId) => [{ type: "Account", id: accountId }],
    }),
    getPortfolio: builder.query<Portfolio, string>({
      query: (id) => `/portfolios/${id}`,
      providesTags: (_result, _error, id) => [{ type: "Portfolio", id }],
    }),
    getAssignedAccounts: builder.query<AssignedAccount[], string>({
      async queryFn(portfolioId, _api, _extra, baseQuery) {
        const accounts: Account[] = [];
        for (const type of ["Brokerage", "Other"]) {
          let page = 1;
          let loaded = 0;
          for (;;) {
            const result = await baseQuery(`/accounts?type=${encodeURIComponent(type)}&pageSize=100&page=${page}`);
            if (result.error) {
              return { error: result.error as FetchBaseQueryError };
            }
            const data = result.data as PagedList<Account>;
            accounts.push(...data.items);
            loaded += data.items.length;
            if (loaded >= data.totalCount || data.items.length === 0) {
              break;
            }
            page += 1;
          }
        }

        const assigned: AssignedAccount[] = [];
        for (const account of accounts) {
          const result = await baseQuery(`/accounts/${account.id}/portfolio`);
          if (result.error) {
            if ((result.error as FetchBaseQueryError).status === 404) {
              continue;
            }
            return { error: result.error as FetchBaseQueryError };
          }
          const assignment = result.data as AccountPortfolio;
          if (assignment.portfolioId === portfolioId && assignment.status === "Active") {
            assigned.push({ account, assignment });
          }
        }
        return { data: assigned };
      },
      providesTags: ["Portfolio", "Account"],
    }),
    rebalancePortfolio: builder.mutation<RebalanceAccepted, string>({
      query: (id) => ({
        url: `/portfolios/${id}/rebalance`,
        method: "POST",
      }),
      invalidatesTags: (_result, _error, id) => [{ type: "Portfolio", id }, "Portfolio"],
    }),
    disablePortfolio: builder.mutation<void, { id: string; rowVersion: string }>({
      query: ({ id, rowVersion }) => ({
        url: `/portfolios/${id}/disable`,
        method: "POST",
        body: { rowVersion },
      }),
      // A refused update or disable changed nothing; stale_row_version reloads explicitly (P12).
      invalidatesTags: (_result, error, arg) => (error ? [] : [{ type: "Portfolio", id: arg.id }, "Portfolio", ...closesAdviceReasons]),
    }),
    updatePortfolio: builder.mutation<RebalanceAccepted | null, { id: string; body: UpdatePortfolioBody }>({
      query: ({ id, body }) => ({
        url: `/portfolios/${id}`,
        method: "PUT",
        body,
      }),
      // A refused update or disable changed nothing; stale_row_version reloads explicitly (P12).
      invalidatesTags: (_result, error, arg) => (error ? [] : [{ type: "Portfolio", id: arg.id }, "Portfolio"]),
    }),
    setPortfolioPurpose: builder.mutation<void, { id: string; body: PortfolioPurposeBody }>({
      query: ({ id, body }) => ({
        url: `/portfolios/${id}/purpose`,
        method: "PUT",
        body,
      }),
      // As updatePortfolio: a refused write changed nothing (P12, P24).
      invalidatesTags: (_result, error, arg) => (error ? [] : [{ type: "Portfolio", id: arg.id }, "Portfolio"]),
    }),
    getRiskQuestionnaire: builder.query<RiskQuestionnaire, string>({
      query: (tenantId) => `/tenants/${tenantId}/risk-questionnaire`,
      // The firm's list changes outside this portal, and the form must offer the list of now (R14).
      keepUnusedDataFor: 0,
    }),
  }),
});

export const {
  useGetPortfoliosQuery,
  useCreatePortfolioMutation,
  useGetAccountPortfolioQuery,
  useAssignPortfolioMutation,
  useLinkAssignmentAdviceMutation,
  useGetPortfolioAssignmentsQuery,
  useUnassignPortfolioMutation,
  useRebalanceAccountMutation,
  useGetPortfolioQuery,
  useGetAssignedAccountsQuery,
  useUpdatePortfolioMutation,
  useDisablePortfolioMutation,
  useRebalancePortfolioMutation,
  useSetPortfolioPurposeMutation,
  useGetRiskQuestionnaireQuery,
} = portfoliosApi;

/** adviser-portal-page-pass "Tones": the tone of a portfolio's status. */
export function portfolioStatusTone(isActive: boolean): StatusTone {
  return isActive ? "done" : "neutral";
}
