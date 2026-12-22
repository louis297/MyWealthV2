import type { FactFind, FactFindParts } from "@/features/advice/adviceApi";
import type { PersonRef } from "@/features/dueDiligence/dueDiligenceApi";
import type { AssetMix, PortfolioLine, SuitedProfile } from "@/features/portfolios/portfoliosApi";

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
  otherAdvice: string | null;
  conduct: AdviceConduct | null;
  missing: string[];
  given: { on: string; channel: string; at: string; by: PersonRef; adviser: PersonRef } | null;
  decision: AdviceDecision | null;
  decisions: AdviceDecision[];
  withdrawn: { by: PersonRef; at: string; note: string } | null;
  updatedBy: PersonRef | null;
  updatedAt: string;
  rowVersion: string;
};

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
  otherAdvice: string | null;
  conduct: AdviceConduct | null;
};

export type GiveBody = { givenOn: string | null; channel: string | null; rowVersion: string };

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
