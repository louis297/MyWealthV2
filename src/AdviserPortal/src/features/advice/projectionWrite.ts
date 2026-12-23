import type { GoalProjection, ProjectionInputs } from "@/features/advice/adviceRecordsApi";
import { amountOf } from "@/features/advice/factFindWrite";
import { text } from "@/features/dueDiligence/formFields";

/** goal-projections R27: the projections a record holds at most. */
export const maxProjections = 20;

/** What a person typed for a projection (goal-projections R11 to R17). */
export type ProjectionDraft = {
  key: number;
  goalId: string;
  currency: string;
  accountIds: string[];
  otherAmount: string;
  contributionPerYear: string;
  returnProfile: string;
  spendingYears: string;
};

let lastKey = 0;

/** AR29: no goal, no account and no return is chosen to start (goal-projections R3). */
export function newProjection(currency: string): ProjectionDraft {
  lastKey += 1;
  return {
    key: lastKey,
    goalId: "",
    currency,
    accountIds: [],
    otherAmount: "",
    contributionPerYear: "",
    returnProfile: "",
    spendingYears: "",
  };
}

function typed(value: number | null) {
  return value === null ? "" : String(value);
}

export function projectionOf(read: GoalProjection): ProjectionDraft {
  return {
    ...newProjection(read.currency),
    goalId: read.goal.id,
    accountIds: read.accounts.map((account) => account.id),
    otherAmount: typed(read.otherAmount),
    contributionPerYear: typed(read.contributionPerYear),
    returnProfile: read.returnProfile,
    spendingYears: typed(read.spendingYears),
  };
}

/** Whether a field that may be empty holds a number or nothing. The limits are the server's. */
export function isNumber(value: string) {
  return value.trim() === "" || amountOf(value) !== null;
}

export function hasOnlyNumbers(draft: ProjectionDraft) {
  return [draft.otherAmount, draft.contributionPerYear, draft.spendingYears].every(isNumber);
}

/** The body of the preview, and the entry of `projections` in the document of a record. */
export function inputsOf(draft: ProjectionDraft): ProjectionInputs {
  return {
    goalId: text(draft.goalId),
    currency: text(draft.currency),
    accountIds: draft.accountIds,
    otherAmount: amountOf(draft.otherAmount),
    contributionPerYear: amountOf(draft.contributionPerYear),
    returnProfile: text(draft.returnProfile),
    spendingYears: amountOf(draft.spendingYears),
  };
}
