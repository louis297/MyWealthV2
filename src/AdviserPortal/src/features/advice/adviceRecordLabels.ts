import type { AdviceRecordLine } from "@/features/advice/adviceRecordsApi";

/** adviser-portal-advice-records "Words": what each value of an advice record is shown as. */

export type Choice = { value: string; label: string };

function labelIn(choices: Choice[], value: string) {
  return choices.find((choice) => choice.value === value)?.label ?? value;
}

export const statuses: Choice[] = [
  { value: "InPreparation", label: "In preparation" },
  { value: "Given", label: "Given" },
  { value: "Withdrawn", label: "Withdrawn" },
];

/** The status of a record; a given one that a later one replaces says so. */
export function recordStatus({ status, replaced }: { status: string; replaced: boolean }) {
  return status === "Given" && replaced ? "Given, replaced by later advice" : labelIn(statuses, status);
}

export const actions: Choice[] = [
  { value: "Assign", label: "Assign this portfolio" },
  { value: "Keep", label: "Keep the portfolio it has" },
  { value: "Change", label: "Change to this portfolio" },
  { value: "Remove", label: "Take the portfolio off" },
];

export function actionLabel(action: string) {
  return labelIn(actions, action);
}

export const newAccount = "A new account";

export const channels: Choice[] = [
  { value: "InPerson", label: "In person" },
  { value: "Phone", label: "Phone" },
  { value: "VideoCall", label: "Video call" },
  { value: "Email", label: "Email" },
  { value: "Post", label: "Post" },
  { value: "Other", label: "Other" },
];

export function channelLabel(channel: string) {
  return labelIn(channels, channel);
}

export const outcomes: Choice[] = [
  { value: "Accepted", label: "Accepted" },
  { value: "Declined", label: "Declined" },
  { value: "AcceptedInPart", label: "Accepted in part" },
];

export function outcomeLabel(outcome: string) {
  return labelIn(outcomes, outcome);
}

/** The profile matches in the short words of the lists, which are the values of the filter too. */
export const profileMatches: Choice[] = [
  { value: "NotNamed", label: "Departure" },
  { value: "NotStated", label: "Nothing stated for the portfolio" },
  { value: "NoProfile", label: "No risk profile" },
  { value: "Named", label: "Stated" },
];

/** The state of the first stage of the disclosure, as the filter of the list names it (adviser-portal-disclosure DS29). */
export const disclosureStates: Choice[] = [
  { value: "Complete", label: "All given" },
  { value: "Incomplete", label: "Not all given" },
];

/** "2 (Departure, Stated)": the number of recommendations and their distinct matches. */
export function recommendationsInLine(line: Pick<AdviceRecordLine, "recommendations" | "profileMatches">) {
  const matches = line.profileMatches.map((match) => labelIn(profileMatches, match));
  return matches.length > 0 ? `${line.recommendations} (${matches.join(", ")})` : String(line.recommendations);
}

/** The sentence of a profile match. It compares two names of the firm and says nothing about the advice (AR5, AR24). */
export function matchSentence(match: string, profile: string | null) {
  const named = profile ? ` (${profile})` : "";
  switch (match) {
    case "Named":
      return `Your firm states this portfolio for the customer's risk profile${named}.`;
    case "NotNamed":
      return `Your firm does not state this portfolio for the customer's risk profile${named}. This is a departure: write the reason.`;
    case "NotStated":
      return "Your firm has stated no risk profile for this portfolio. Nothing was compared.";
    case "NoProfile":
      return "The customer has no risk profile. Nothing was compared.";
    default:
      return match;
  }
}

const gaps: Record<string, string> = {
  Scope: "The nature and scope",
  ScopeExplainedOn: "The day the scope was explained",
  Content: "A recommendation or other advice",
  ChangeFromEarlier: "What this changes of the earlier advice",
  Replaces: "The earlier advice is no longer in force",
  Reasons: "The reasons",
  Risks: "The risks",
  WhatChanges: "What the change means",
  DepartureReason: "The reason for a portfolio that your firm does not state for the risk profile",
  Account: "The account no longer fits this action",
  Portfolio: "The portfolio is not active",
  Goals: "A goal is no longer on the fact find",
  Disclosure: "The disclosure of the first stage is not all given now",
};

export function gapLabel(gap: string) {
  return gaps[gap] ?? gap;
}

/** goal-projections R29: what stops the figures of a projection. */
const projectionGaps: Record<string, string> = {
  Goal: "The goal is no longer on the fact find",
  TargetDate: "The goal has no target date from 1 to 100 years ahead",
  Account: "An account is no longer open",
  Return: "The firm assumes no return for this risk profile",
  StartingAmount: "The starting amount is below zero",
};

export function projectionGapLabel(gap: string) {
  return projectionGaps[gap] ?? gap;
}

export const goneGoal = "A goal that is no longer on the fact find";
