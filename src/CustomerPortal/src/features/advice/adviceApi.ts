import { api } from "@/shared/api/api";

type Amount = { amount: number; currency: string };

/** fact-finds R9, R14, R15: what the Customer told the firm, a part `null` while the firm has not recorded it. */
export type ToldParts = {
  situation: {
    statedOn: string;
    lines: { kind: string; name: string; amount: number; currency: string }[];
    savingsPerYear: Amount | null;
    note: string | null;
  } | null;
  needs: { statedOn: string; text: string } | null;
  experience: { statedOn: string; text: string } | null;
  goals: {
    statedOn: string;
    items: { id: string; name: string; amount: Amount | null; targetDate: string | null; importance: string }[];
  } | null;
};

/** fact-finds R27: the Customer's own fact find. `version` is `null` while the firm has recorded none. */
export type MyFactFind = ToldParts & { version: number | null; updatedAt: string | null };

/** advice-records R41: one version of the Customer's own fact find. */
export type MyFactFindVersion = ToldParts & { version: number };

/** risk-profiles R31: one assessment of the Customer's own. */
export type MyAssessment = {
  id: string;
  statedOn: string;
  answers: { question: number; text: string; answerText: string }[];
  score: number;
  scoreProfile: string;
  ceiling: string | null;
  ceilingFrom: number[];
  profile: string;
  profileDescription: string | null;
  reason: string | null;
  note: string | null;
  departure: string;
  aboveCeiling: boolean;
};

export type MyRiskProfile = {
  current: MyAssessment | null;
  assessments: { id: string; statedOn: string; profile: string; current: boolean }[];
};

/** advice-records R40: a line of the list of the Customer's own records, which are given ones only. */
export type MyAdviceLine = {
  id: string;
  title: string;
  givenOn: string;
  givenBy: string;
  decision: string | null;
  replaced: boolean;
};

export type RecordRef = { id: string; title: string; givenOn: string };

/** The portfolio as it was on the day of the advice (advice-records R27). */
export type AdvisedPortfolio = {
  id: string;
  name: string;
  description: string | null;
  objective: string | null;
  lines: { instrumentId: string; symbol: string; name: string; targetWeight: number }[];
  assetMix: { categories: { category: string; share: number }[]; notCategorised: number };
};

export type MyRecommendation = {
  id: string;
  account: { id: string; name: string } | null;
  action: string;
  portfolio: AdvisedPortfolio | null;
  heldPortfolio: { id: string; name: string } | null;
  goals: { id: string; name: string | null }[];
  reasons: string | null;
  benefits: string | null;
  risks: string | null;
  alternatives: string | null;
  whatChanges: string | null;
  departureReason: string | null;
  profileMatch: string | null;
};

/** goal-projections R33: a projection as the give kept it, so it always holds its figures. */
export type MyProjection = {
  goal: { id: string; name: string | null; amount: Amount | null; targetDate: string | null };
  currency: string;
  accounts: { id: string; name: string; value: number; complete: boolean }[];
  otherAmount: number | null;
  contributionPerYear: number | null;
  returnProfile: string;
  spendingYears: number | null;
  result: {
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
};

export type MyDecision = { outcome: string; decidedOn: string; channel: string; note: string | null; recordedAt: string };

/** advice-records R40: a record as it was given. */
export type MyAdviceRecord = {
  id: string;
  title: string;
  scope: { text: string | null; limits: string | null; explainedOn: string | null } | null;
  replaces: RecordRef | null;
  replacedBy: RecordRef | null;
  changeFromEarlier: string | null;
  factFind: { version: number } | null;
  riskProfile: { profile: string; profileDescription: string | null } | null;
  recommendations: MyRecommendation[];
  projections: MyProjection[];
  otherAdvice: string | null;
  given: { on: string; channel: string; by: string; adviser: string } | null;
  decision: MyDecision | null;
  decisions: MyDecision[];
  /** advice-document R32: when the file of the record was made; `null` while there is none. */
  document: { madeAt: string } | null;
};

/** advice-disclosure R38: a line of the list of what the Customer was given about the firm, without its texts. */
export type MyDisclosureLine = {
  id: string;
  givenOn: string;
  channel: string;
  inWriting: boolean;
  statementVersion: number | null;
  sections: string[];
  adviser: { name: string; version: number } | null;
  acknowledgedOn: string | null;
};

/** The firm's advisory fee rates of one currency, as they were on the day of a line (advice-disclosure R12). */
export type FeeRatesOfDay = { currency: string; effectiveFrom: string; bands: { from: number; ratePercent: number }[] };

/** advice-disclosure R38: one line, in the words of the versions that were given. */
export type MyDisclosure = {
  id: string;
  givenOn: string;
  channel: string;
  inWriting: boolean;
  firm: string;
  statement: { version: number; sections: { section: string; stage: string; text: string }[] } | null;
  /** Only on a line that names the section Fees. */
  advisoryFeeSchedules?: FeeRatesOfDay[];
  adviser: { name: string; version: number; financialAdviser: boolean; reliability: string | null } | null;
  acknowledgement: { on: string; channel: string } | null;
};

/** customer-portal-advice "API calls": the six reads of the pages of advice, and the two of customer-portal-disclosure.
 * The file of a record (C125) is a download of `reportDownload`. There is no write (C121). */
export const adviceApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getMyFactFind: builder.query<MyFactFind, void>({ query: () => "/users/me/fact-find" }),
    getMyFactFindVersion: builder.query<MyFactFindVersion, string>({
      query: (number) => `/users/me/fact-find/versions/${encodeURIComponent(number)}`,
    }),
    getMyRiskProfile: builder.query<MyRiskProfile, void>({ query: () => "/users/me/risk-profile" }),
    getMyAssessment: builder.query<MyAssessment, string>({
      query: (id) => `/users/me/risk-profile/assessments/${encodeURIComponent(id)}`,
    }),
    getMyAdviceRecords: builder.query<{ items: MyAdviceLine[] }, void>({ query: () => "/users/me/advice-records" }),
    getMyAdviceRecord: builder.query<MyAdviceRecord, string>({
      query: (id) => `/users/me/advice-records/${encodeURIComponent(id)}`,
    }),
    getMyDisclosures: builder.query<{ items: MyDisclosureLine[] }, void>({ query: () => "/users/me/disclosures" }),
    getMyDisclosure: builder.query<MyDisclosure, string>({
      query: (id) => `/users/me/disclosures/${encodeURIComponent(id)}`,
    }),
  }),
});

export const {
  useGetMyFactFindQuery,
  useGetMyFactFindVersionQuery,
  useGetMyRiskProfileQuery,
  useGetMyAssessmentQuery,
  useGetMyAdviceRecordsQuery,
  useGetMyAdviceRecordQuery,
  useGetMyDisclosuresQuery,
  useGetMyDisclosureQuery,
} = adviceApi;
