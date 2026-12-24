import type {
  AdviceRecord,
  AdviceRecordDocument,
  AdviceRecordRef,
  Recommendation,
  RecommendationTexts,
} from "@/features/advice/adviceRecordsApi";
import { inputsOf, type ProjectionDraft, projectionOf } from "@/features/advice/projectionWrite";
import { text } from "@/features/dueDiligence/formFields";

/** advice-records R11: the recommendations a record holds at most. */
export const maxRecommendations = 20;

/** The value of the account select for `accountId` `null`, which the API reads as a new account. */
export const newAccountValue = "new";

type Texts = { [K in keyof RecommendationTexts]: string };

export type RecommendationDraft = Texts & {
  key: number;
  /** The id the read returned; none for one that was added here. */
  id?: string;
  account: string;
  action: string;
  portfolioId: string;
  goalIds: string[];
};

/** What a person typed. */
export type RecordDraft = {
  title: string;
  scopeText: string;
  scopeLimits: string;
  explainedOn: string;
  replaces: string;
  changeFromEarlier: string;
  recommendations: RecommendationDraft[];
  projections: ProjectionDraft[];
  otherAdvice: string;
  conflicts: string;
  extraCare: string;
};

let lastKey = 0;

const noTexts: Texts = { reasons: "", benefits: "", risks: "", alternatives: "", whatChanges: "", departureReason: "" };

/** AR13: a new account can only be assigned a portfolio, and no portfolio is chosen to start. */
export function newRecommendation(): RecommendationDraft {
  lastKey += 1;
  return { key: lastKey, account: newAccountValue, action: "Assign", portfolioId: "", goalIds: [], ...noTexts };
}

/** advice-records R13: the actions that name a portfolio, and those that say what the change means. */
export function namesPortfolio(action: string) {
  return action === "Assign" || action === "Change";
}

export function changesPortfolio(action: string) {
  return action === "Change" || action === "Remove";
}

export function emptyRecord(replaces = ""): RecordDraft {
  return {
    title: "",
    scopeText: "",
    scopeLimits: "",
    explainedOn: "",
    replaces,
    changeFromEarlier: "",
    recommendations: [],
    projections: [],
    otherAdvice: "",
    conflicts: "",
    extraCare: "",
  };
}

function recommendationOf(read: Recommendation): RecommendationDraft {
  const texts = Object.fromEntries(
    Object.keys(noTexts).map((name) => [name, read[name as keyof RecommendationTexts] ?? ""]),
  ) as Texts;
  return {
    ...newRecommendation(),
    id: read.id,
    account: read.account?.id ?? newAccountValue,
    action: read.action,
    portfolioId: namesPortfolio(read.action) ? (read.portfolio?.id ?? "") : "",
    goalIds: read.goals.map((goal) => goal.id),
    ...texts,
  };
}

export function draftOfRecord(record: AdviceRecord): RecordDraft {
  return {
    title: record.title,
    scopeText: record.scope?.text ?? "",
    scopeLimits: record.scope?.limits ?? "",
    explainedOn: record.scope?.explainedOn ?? "",
    replaces: record.replaces?.id ?? "",
    changeFromEarlier: record.changeFromEarlier ?? "",
    recommendations: record.recommendations.map(recommendationOf),
    projections: record.projections.map(projectionOf),
    otherAdvice: record.otherAdvice ?? "",
    conflicts: record.conduct?.conflicts ?? "",
    extraCare: record.conduct?.extraCare ?? "",
  };
}

/** What was typed, for a save over `record`: a recommendation that `record` no longer holds is a new one (advice-records R18). */
export function draftOver(draft: RecordDraft, record: AdviceRecord): RecordDraft {
  const known = new Set(record.recommendations.map((item) => item.id));
  return {
    ...draft,
    recommendations: draft.recommendations.map((item) => (item.id && !known.has(item.id) ? { ...item, id: undefined } : item)),
  };
}

/** A group of texts, or `null` when none of them holds anything. */
function group<T extends object>(parts: T): T | null {
  return Object.values(parts).some((part) => part !== null) ? parts : null;
}

/**
 * AR12: the whole document of a create and of a save (advice-records R18). What the form does not show for a choice is not
 * sent with it: the portfolio of a Keep, what a change means for an Assign, a goal that is no longer on the fact find.
 */
export function documentOf(draft: RecordDraft, goalIds: string[]): AdviceRecordDocument {
  const replaces = text(draft.replaces);
  return {
    title: text(draft.title),
    scope: group({ text: text(draft.scopeText), limits: text(draft.scopeLimits), explainedOn: text(draft.explainedOn) }),
    replaces,
    changeFromEarlier: replaces ? text(draft.changeFromEarlier) : null,
    recommendations: draft.recommendations.map((item) => ({
      ...(item.id ? { id: item.id } : {}),
      accountId: item.account === newAccountValue ? null : item.account,
      action: item.action,
      portfolioId: namesPortfolio(item.action) ? text(item.portfolioId) : null,
      goalIds: goalIds.filter((id) => item.goalIds.includes(id)),
      reasons: text(item.reasons),
      benefits: text(item.benefits),
      risks: text(item.risks),
      alternatives: text(item.alternatives),
      whatChanges: changesPortfolio(item.action) ? text(item.whatChanges) : null,
      departureReason: text(item.departureReason),
    })),
    projections: draft.projections.map(inputsOf),
    otherAdvice: text(draft.otherAdvice),
    conduct: group({ conflicts: text(draft.conflicts), extraCare: text(draft.extraCare) }),
  };
}

/** "<title> of <day>": how a given record is named wherever it is chosen or linked. */
export function recordName(record: Pick<AdviceRecordRef, "title" | "givenOn">) {
  return record.givenOn ? `${record.title} of ${record.givenOn}` : record.title;
}
