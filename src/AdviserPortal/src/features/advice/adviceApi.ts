import type { FoldedTotal } from "@/features/dashboard/dashboardApi";
import type { Amount, PersonRef } from "@/features/dueDiligence/dueDiligenceApi";
import { api } from "@/shared/api/api";

/** fact-finds R9: one line of the financial situation. */
export type FactFindLine = { kind: string; name: string; amount: number; currency: string };

export type FactFindSituation = {
  statedOn: string;
  lines: FactFindLine[];
  savingsPerYear: Amount | null;
  note: string | null;
};

/** fact-finds R14, R15: the needs or the investment experience. */
export type FactFindText = { statedOn: string; text: string };

export type FactFindGoal = {
  id: string;
  name: string;
  amount: Amount | null;
  targetDate: string | null;
  importance: string;
};

export type FactFindGoals = { statedOn: string; items: FactFindGoal[] };

/** fact-finds R21: the sums of the lines of one currency. */
export type FactFindTotal = { currency: string; income: number; spending: number; assets: number; debts: number };

/** What a version of a fact find holds: the four parts, `null` while a part was not asked, and what is worked out. */
export type FactFindParts = {
  situation: FactFindSituation | null;
  needs: FactFindText | null;
  experience: FactFindText | null;
  goals: FactFindGoals | null;
  missing: string[];
  totals: FactFindTotal[];
};

/** fact-finds §8.1: the staff item. `version` is `null` for a Customer with no fact find. */
export type FactFind = FactFindParts & {
  version: number | null;
  /** advice-records R41: advice rests on this version, so the next write starts a new one. */
  kept: boolean;
  /** advice-records R41: every version, the latest first. */
  versions: { number: number; keptAt: string | null }[];
  /** fact-finds R22: the net worth the platform holds, folded into the currency of the firm. */
  netWorth: { asOf: string; folded: FoldedTotal };
  updatedBy: PersonRef | null;
  updatedAt: string | null;
  rowVersion: string | null;
};

type Unfilled<T> = { [K in keyof T]: T[K] | null };

/** fact-finds §8.1: the write, the whole document. What a person left empty is sent as `null`, and the server says so. */
export type SaveFactFindBody = {
  situation: {
    statedOn: string | null;
    lines: Unfilled<FactFindLine>[];
    savingsPerYear: Unfilled<Amount> | null;
    note: string | null;
  } | null;
  needs: Unfilled<FactFindText> | null;
  experience: Unfilled<FactFindText> | null;
  goals: {
    statedOn: string | null;
    items: {
      id?: string;
      name: string | null;
      amount: Unfilled<Amount> | null;
      targetDate: string | null;
      importance: string | null;
    }[];
  } | null;
  rowVersion: string | null;
};

/** risk-profiles R14: the risk questionnaire of the firm, the current version. */
export type RiskQuestionnaire = {
  version: number;
  /** The example that comes with the platform. */
  starting: boolean;
  name: string;
  profiles: { name: string; description: string | null; scoreFrom: number | null }[];
  questions: RiskQuestion[];
};

export type RiskQuestion = {
  number: number;
  kind: string;
  text: string;
  answers: { number: number; text: string; score: number | null; ceiling: string | null }[];
};

export type AnswerChoice = { question: number; answer: number };

/** risk-profiles R15 to R18: what the answers give by the table of the firm. */
export type RiskOutcome = {
  score: number;
  scoreProfile: string;
  ceiling: string | null;
  ceilingFrom: number[];
  workedOutProfile: string;
};

/** risk-profiles R30: one assessment. */
export type Assessment = RiskOutcome & {
  id: string;
  statedOn: string;
  questionnaireVersion: number;
  questionnaireName: string;
  answers: {
    question: number;
    kind: string;
    text: string;
    answer: number;
    answerText: string;
    score: number | null;
    ceiling: string | null;
  }[];
  profile: string;
  profileDescription: string | null;
  reason: string | null;
  note: string | null;
  departure: string;
  aboveCeiling: boolean;
  profileOnList: boolean;
  current: boolean;
  recordedBy: PersonRef | null;
  recordedAt: string;
  withdrawn: { by: PersonRef | null; at: string; note: string } | null;
};

/** risk-profiles R29: one line for each assessment. */
export type AssessmentLine = {
  id: string;
  statedOn: string;
  questionnaireVersion: number;
  profile: string;
  departure: string;
  recordedAt: string;
  withdrawn: boolean;
  current: boolean;
};

export type RiskProfile = {
  current: Assessment | null;
  assessments: AssessmentLine[];
  currentQuestionnaireVersion: number;
};

/** risk-profiles §1.1: the write of an assessment. `profile` is `null` for the worked-out one. */
export type RecordAssessmentBody = {
  questionnaireVersion: number;
  statedOn: string | null;
  answers: AnswerChoice[];
  profile: string | null;
  reason: string | null;
  note: string | null;
};

function customerPath(customerId: string) {
  return `/users/customers/${customerId}`;
}

export const adviceApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getFactFind: builder.query<FactFind, string>({
      query: (customerId) => `${customerPath(customerId)}/fact-find`,
      providesTags: (_result, _error, customerId) => [{ type: "FactFind", id: customerId }],
    }),
    saveFactFind: builder.mutation<void, { customerId: string; body: SaveFactFindBody }>({
      query: ({ customerId, body }) => ({ url: `${customerPath(customerId)}/fact-find`, method: "PUT", body }),
      // A stale row version reads the fact find again too, so that the next save sends the one of now.
      invalidatesTags: (_result, _error, args) => [{ type: "FactFind", id: args.customerId }],
    }),
    getRiskProfile: builder.query<RiskProfile, string>({
      query: (customerId) => `${customerPath(customerId)}/risk-profile`,
      providesTags: (_result, _error, customerId) => [{ type: "RiskProfile", id: customerId }],
    }),
    getAssessment: builder.query<Assessment, { customerId: string; assessmentId: string }>({
      query: ({ customerId, assessmentId }) => `${customerPath(customerId)}/risk-profile/assessments/${assessmentId}`,
      providesTags: (_result, _error, args) => [{ type: "RiskProfile", id: args.customerId }],
    }),
    /** risk-profiles R14: one version of the questionnaire, for an assessment of it that is recorded again. A version never changes. */
    getRiskQuestionnaireVersion: builder.query<RiskQuestionnaire, { tenantId: string; number: number }>({
      query: ({ tenantId, number }) => `/tenants/${tenantId}/risk-questionnaire/versions/${number}`,
    }),
    /** Stores nothing: what a set of answers gives (risk-profiles R19). */
    previewRiskOutcome: builder.mutation<RiskOutcome, { tenantId: string; version: number; answers: AnswerChoice[] }>({
      query: ({ tenantId, version, answers }) => ({
        url: `/tenants/${tenantId}/risk-questionnaire/preview`,
        method: "POST",
        body: { version, answers },
      }),
    }),
    recordAssessment: builder.mutation<{ id: string }, { customerId: string; body: RecordAssessmentBody }>({
      query: ({ customerId, body }) => ({
        url: `${customerPath(customerId)}/risk-profile/assessments`,
        method: "POST",
        body,
      }),
      invalidatesTags: (_result, error, args) => (error ? [] : [{ type: "RiskProfile", id: args.customerId }]),
    }),
    withdrawAssessment: builder.mutation<void, { customerId: string; assessmentId: string; note: string }>({
      query: ({ customerId, assessmentId, note }) => ({
        url: `${customerPath(customerId)}/risk-profile/assessments/${assessmentId}/withdraw`,
        method: "POST",
        body: { note },
      }),
      // A refusal means that it was withdrawn in between: the assessment is read again either way.
      invalidatesTags: (_result, _error, args) => [{ type: "RiskProfile", id: args.customerId }],
    }),
  }),
});

export const {
  useGetFactFindQuery,
  useSaveFactFindMutation,
  useGetRiskProfileQuery,
  useGetAssessmentQuery,
  useGetRiskQuestionnaireVersionQuery,
  usePreviewRiskOutcomeMutation,
  useRecordAssessmentMutation,
  useWithdrawAssessmentMutation,
} = adviceApi;
