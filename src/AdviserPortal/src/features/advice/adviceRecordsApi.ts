import type { FactFind, FactFindParts } from "@/features/advice/adviceApi";
import type { Amount, PersonRef } from "@/features/dueDiligence/dueDiligenceApi";
import type { AssetMix, PortfolioLine, PurposeStatedBy, SuitedProfile } from "@/features/portfolios/portfoliosApi";
import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";
import type { FetchBaseQueryError } from "@reduxjs/toolkit/query";

/** advice-records R39: a line of a list. */
export type AdviceRecordLine = {
  id: string;
  customer: PersonRef;
  status: string;
  title: string;
  givenOn: string | null;
  givenBy: string | null;
  recommendations: number;
  profileMatches: string[];
  decision: string | null;
  /** advice-disclosure R35: the state of the first stage, kept by the give or as it is now; `null` when it was not kept. */
  disclosure: string | null;
  replaced: boolean;
  updatedAt: string;
};

export type AdviceScope = { text: string | null; limits: string | null; explainedOn: string | null };

export type AdviceConduct = { conflicts: string | null; extraCare: string | null };

/** advice-records R16, R34: another record of the same Customer. */
export type AdviceRecordRef = { id: string; title: string; givenOn: string | null };

/** advice-records R27: a portfolio as its read gives it, or as a given record keeps it. */
export type AdvicePortfolio = {
  id: string;
  name: string;
  baseCurrency: string;
  description: string | null;
  objective: string | null;
  suitedProfiles: SuitedProfile[];
  purposeStatedAt: string | null;
  /** `null` also for a record that was given before the person was kept. */
  purposeStatedBy: PurposeStatedBy | null;
  lines: PortfolioLine[];
  assetMix: AssetMix;
};

/** The six texts of a recommendation. */
export type RecommendationTexts = {
  reasons: string | null;
  benefits: string | null;
  risks: string | null;
  alternatives: string | null;
  whatChanges: string | null;
  departureReason: string | null;
};

/** advice-records R11 to R13, R22: `account` is `null` for a new account. */
export type Recommendation = RecommendationTexts & {
  id: string;
  account: { id: string; name: string; currency: string } | null;
  action: string;
  portfolio: AdvicePortfolio | null;
  heldPortfolio: { id: string; name: string } | null;
  goals: { id: string; name: string | null }[];
  profileMatch: string | null;
  missing: string[];
};

/** goal-projections §8.1: what a person names for a projection, in a record and for the preview. */
export type ProjectionInputs = {
  goalId: string | null;
  currency: string | null;
  accountIds: string[];
  otherAmount: number | null;
  contributionPerYear: number | null;
  returnProfile: string | null;
  spendingYears: number | null;
};

/** goal-projections R26, R32: a projection as it was worked out. `result` is `null` exactly when `missing` names something. */
export type GoalProjection = {
  /** `name` is `null` when no version of the fact find names the goal any more. */
  goal: { id: string; name: string | null; amount: Amount | null; targetDate: string | null };
  currency: string;
  accounts: { id: string; name: string; value: number; complete: boolean }[];
  otherAmount: number | null;
  contributionPerYear: number | null;
  returnProfile: string;
  spendingYears: number | null;
  missing: string[];
  result: ProjectionResult | null;
};

export type ProjectionResult = {
  asOf: string;
  years: number;
  startingAmount: number;
  startingComplete: boolean;
  assumptions: {
    version: number;
    basis: string | null;
    returnPercent: number;
    inflationPercent: number;
    contributionGrowthPercent: number;
    spendingReturnPercent: number;
  };
  projected: number;
  comparison: string;
  difference: number | null;
  weekly: number | null;
};

/** goal-projections R10: the current assumptions of the firm, of which the form offers the returns. */
export type ProjectionAssumptions = {
  version: number;
  starting: boolean;
  createdAt: string | null;
  basis: string | null;
  inflationPercent: number;
  contributionGrowthPercent: number;
  spendingReturnPercent: number;
  returns: { profile: string; percent: number; onList: boolean }[];
  profilesWithoutReturn: string[];
};

/** advice-records R32: what the Customer decided, as a person of the firm heard it. */
export type AdviceDecision = {
  outcome: string;
  decidedOn: string;
  channel: string;
  understanding: string;
  note: string | null;
  recordedBy: PersonRef;
  recordedAt: string;
};

/** advice-records §8.1: the staff item. */
export type AdviceRecord = {
  id: string;
  status: string;
  title: string;
  scope: AdviceScope | null;
  replaces: AdviceRecordRef | null;
  replacedBy: AdviceRecordRef | null;
  changeFromEarlier: string | null;
  factFind: { version: number; missing: string[] } | null;
  riskProfile: {
    assessmentId: string;
    statedOn: string;
    profile: string;
    profileDescription: string | null;
    withdrawn: boolean;
  } | null;
  netWorth: FactFind["netWorth"] | null;
  recommendations: Recommendation[];
  projections: GoalProjection[];
  otherAdvice: string | null;
  conduct: AdviceConduct | null;
  missing: string[];
  /** advice-disclosure R34, R35: the state of the first stage, kept by the give or as it is now; `null` when it was not kept. */
  disclosure: { natureAndScope: string } | null;
  given: { on: string; channel: string; at: string; by: PersonRef; adviser: PersonRef } | null;
  decision: AdviceDecision | null;
  decisions: AdviceDecision[];
  withdrawn: { by: PersonRef; at: string; note: string } | null;
  /** advice-document R31: the execution that made the file of the record, or is making it; `null` when there is none. */
  document: { executionId: string; status: string } | null;
  updatedBy: PersonRef | null;
  updatedAt: string;
  rowVersion: string;
};

/** How long after the give a record with no document yet is one the platform is about to make (advice-document R35). */
const soon = 2 * 60 * 1000;

/**
 * Whether the document of a record is on its way: it waits, it runs, or the record was given a moment ago and the platform
 * has not begun.
 */
export function isDocumentOnItsWay({ document, status, given }: AdviceRecord) {
  if (document === null) {
    return status === "Given" && given !== null && Math.abs(Date.now() - Date.parse(given.at)) < soon;
  }
  return document.status === "Queued" || document.status === "Running";
}

/** adviser-portal-advice-records AR4, AR31: what a record in preparation still needs, of itself, of each recommendation and of
 * each projection. */
export function lacksSomething(record: AdviceRecord) {
  return record.missing.length > 0 || [...record.recommendations, ...record.projections].some((part) => part.missing.length > 0);
}

/** The name of what the firm's setting asks for in `missing` (advice-disclosure R32). */
export const disclosureGap = "Disclosure";

/**
 * Whether anything but the disclosure stops a give. `missing` says how the disclosure is now, and the give looks at the day of
 * the advice, so with nothing else missing a person may try (adviser-portal-disclosure DS27).
 */
export function lacksMoreThanDisclosure(record: AdviceRecord) {
  return lacksSomething({ ...record, missing: record.missing.filter((gap) => gap !== disclosureGap) });
}

/** advice-records R17, R18: the document of a create, and with `rowVersion` that of a save. */
export type AdviceRecordDocument = {
  title: string | null;
  scope: AdviceScope | null;
  replaces: string | null;
  changeFromEarlier: string | null;
  recommendations: (RecommendationTexts & {
    id?: string;
    accountId: string | null;
    action: string | null;
    portfolioId: string | null;
    goalIds: string[];
  })[];
  projections: ProjectionInputs[];
  otherAdvice: string | null;
  conduct: AdviceConduct | null;
};

/** advice-records R25. `adviserId` is left out for the Adviser to whom the Customer is assigned now. */
export type GiveBody = { givenOn: string | null; channel: string | null; adviserId?: string; rowVersion: string };

export type DecisionBody = {
  outcome: string | null;
  decidedOn: string | null;
  channel: string | null;
  understanding: string | null;
  note: string | null;
  rowVersion: string;
};

/** advice-records R41: one version of a fact find, without the net worth and the row version. */
export type FactFindVersion = FactFindParts & {
  version: number;
  updatedBy: PersonRef | null;
  updatedAt: string;
  kept: boolean;
  versions: { number: number; keptAt: string | null }[];
};

export type AdviceRecordFilters = { status?: string; decision?: string; profileMatch?: string; disclosure?: string; page?: number };

type RecordArgs = { customerId: string; recordId: string };

/** The page size of the reads that take every record of one Customer, who has few. */
const allOfOneCustomer = 100;

function recordsPath(customerId: string) {
  return `/users/customers/${customerId}/advice-records`;
}

function recordPath({ customerId, recordId }: RecordArgs) {
  return `${recordsPath(customerId)}/${recordId}`;
}

/** A step on a record reads the record, the lists and the fact find again, since a give keeps the version it rests on; and the
 * review of the advice, whose reasons a give and a withdrawal close (advice-review R26, R28). */
const afterWrite = (_result: unknown, _error: unknown, args: { customerId: string }) => [
  "AdviceRecord" as const,
  { type: "FactFind" as const, id: args.customerId },
  { type: "AdviceReview" as const, id: args.customerId },
  "AdviceReviewReasons" as const,
];

/** A step on a stored record: a POST with its row version. */
const step = <B extends { rowVersion: string }>(name: string) => ({
  query: ({ customerId, recordId, body }: RecordArgs & { body: B }) => ({
    url: `${recordPath({ customerId, recordId })}/${name}`,
    method: "POST",
    body,
  }),
  invalidatesTags: afterWrite,
});

export const adviceRecordsApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getCustomerAdviceRecords: builder.query<PagedList<AdviceRecordLine>, { customerId: string; status?: string }>({
      query: ({ customerId, status }) => {
        const params = new URLSearchParams();
        if (status) {
          params.set("status", status);
        }
        params.set("pageSize", String(allOfOneCustomer));
        return `${recordsPath(customerId)}?${params.toString()}`;
      },
      providesTags: ["AdviceRecord"],
    }),
    getAdviceRecords: builder.query<PagedList<AdviceRecordLine>, AdviceRecordFilters>({
      query: ({ status, decision, profileMatch, disclosure, page }) => {
        const params = new URLSearchParams();
        for (const [name, value] of Object.entries({ status, decision, profileMatch, disclosure })) {
          if (value) {
            params.set(name, value);
          }
        }
        params.set("page", String(page ?? 1));
        params.set("pageSize", "20");
        return `/advice-records?${params.toString()}`;
      },
      providesTags: ["AdviceRecord"],
    }),
    getAdviceRecord: builder.query<AdviceRecord, RecordArgs>({
      query: recordPath,
      providesTags: ["AdviceRecord"],
    }),
    /** The given records of a Customer that no later one replaces, whole: what an assignment may name (advice-assignments R7). */
    getAdviceInForce: builder.query<AdviceRecord[], string>({
      async queryFn(customerId, _api, _extra, baseQuery) {
        const list = await baseQuery(`${recordsPath(customerId)}?status=Given&pageSize=${allOfOneCustomer}`);
        if (list.error) {
          return { error: list.error as FetchBaseQueryError };
        }
        const inForce = (list.data as PagedList<AdviceRecordLine>).items.filter((line) => !line.replaced);
        const reads = await Promise.all(inForce.map((line) => baseQuery(recordPath({ customerId, recordId: line.id }))));
        const failed = reads.find((read) => read.error);
        return failed ? { error: failed.error as FetchBaseQueryError } : { data: reads.map((read) => read.data as AdviceRecord) };
      },
      providesTags: ["AdviceRecord"],
    }),
    createAdviceRecord: builder.mutation<{ id: string }, { customerId: string; body: AdviceRecordDocument }>({
      query: ({ customerId, body }) => ({ url: recordsPath(customerId), method: "POST", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["AdviceRecord"]),
    }),
    // A stale row version reads the record again too, so that the next save sends the one of now.
    saveAdviceRecord: builder.mutation<void, RecordArgs & { body: AdviceRecordDocument & { rowVersion: string } }>({
      query: ({ body, ...args }) => ({ url: recordPath(args), method: "PUT", body }),
      invalidatesTags: ["AdviceRecord"],
    }),
    discardAdviceRecord: builder.mutation<void, RecordArgs & { body: { rowVersion: string } }>({
      ...step("discard"),
      // The record is gone: only the lists are read again, by the page that opens next.
      invalidatesTags: (_result, error) => (error ? ["AdviceRecord"] : []),
    }),
    giveAdviceRecord: builder.mutation<void, RecordArgs & { body: GiveBody }>(step<GiveBody>("give")),
    recordAdviceDecision: builder.mutation<void, RecordArgs & { body: DecisionBody }>(step<DecisionBody>("decisions")),
    withdrawAdviceRecord: builder.mutation<void, RecordArgs & { body: { note: string; rowVersion: string } }>(
      step<{ note: string; rowVersion: string }>("withdraw"),
    ),
    // advice-document R9: it takes no body. A refusal reads the record again too: a document may have been made since.
    makeAdviceDocument: builder.mutation<{ id: string }, RecordArgs>({
      query: (args) => ({ url: `${recordPath(args)}/document`, method: "POST" }),
      invalidatesTags: ["AdviceRecord"],
    }),
    getProjectionAssumptions: builder.query<ProjectionAssumptions, string>({
      query: (tenantId) => `/tenants/${tenantId}/projection-assumptions`,
    }),
    /** Stores nothing: what a projection gives now (goal-projections R26). */
    previewGoalProjection: builder.mutation<GoalProjection, { customerId: string; body: ProjectionInputs }>({
      query: ({ customerId, body }) => ({
        url: `/users/customers/${customerId}/goal-projections/preview`,
        method: "POST",
        body,
      }),
    }),
    getFactFindVersion: builder.query<FactFindVersion, { customerId: string; number: string }>({
      query: ({ customerId, number }) =>
        `/users/customers/${customerId}/fact-find/versions/${encodeURIComponent(number)}`,
      providesTags: (_result, _error, args) => [{ type: "FactFind", id: args.customerId }],
    }),
  }),
});

export const {
  useGetCustomerAdviceRecordsQuery,
  useGetAdviceRecordsQuery,
  useGetAdviceRecordQuery,
  useLazyGetAdviceInForceQuery,
  useLazyGetCustomerAdviceRecordsQuery,
  useCreateAdviceRecordMutation,
  useSaveAdviceRecordMutation,
  useDiscardAdviceRecordMutation,
  useGiveAdviceRecordMutation,
  useRecordAdviceDecisionMutation,
  useWithdrawAdviceRecordMutation,
  useMakeAdviceDocumentMutation,
  useGetFactFindVersionQuery,
  useGetProjectionAssumptionsQuery,
  usePreviewGoalProjectionMutation,
} = adviceRecordsApi;
