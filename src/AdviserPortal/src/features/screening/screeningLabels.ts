import type { StateWord } from "@/features/dueDiligence/dueDiligenceLabels";

// adviser-portal-due-diligence-screening "Words and tones". No word here says that a Customer "is" a politically exposed
// person, "is sanctioned" or "is clear" (SC18): a word says what a list returned and what a person decided.

/** The state of the screening of a record (`screening.state`), a line of text and not a badge. */
export function screeningStateLabel(state: string): string {
  switch (state) {
    case "NotAsked":
      return "Not asked for";
    case "Waiting":
      return "Waiting for an answer";
    case "Answered":
      return "An answer is there";
    default:
      return state;
  }
}

/** The status of a hit, a badge. A match is one person's statement, so its tone is `neutral` (point 6). */
export function hitStatus(status: string): StateWord {
  switch (status) {
    case "Open":
      return { word: "To decide", tone: "attention" };
    case "NotAMatchProposed":
      return { word: "Not a match, to confirm", tone: "attention" };
    case "NotAMatch":
      return { word: "Not a match", tone: "neutral" };
    case "Match":
      return { word: "Marked as a match", tone: "neutral" };
    default:
      return { word: status, tone: "neutral" };
  }
}

/** The kinds of a hit, in the order of the read. */
export const hitKinds: { value: string; label: string }[] = [
  { value: "PoliticallyExposedPerson", label: "Politically exposed person" },
  { value: "Sanctions", label: "Sanctions" },
];

export function hitKindLabel(kind: string): string {
  return hitKinds.find((item) => item.value === kind)?.label ?? kind;
}

/** The kind of a screening. */
export function screeningKindLabel(kind: string): string {
  switch (kind) {
    case "Provider":
      return "Provider";
    case "OwnSearch":
      return "Own search";
    default:
      return kind;
  }
}

/** The trigger of a provider screening; a request names the person who asked. */
export function triggerLabel(trigger: string | null, requestedBy: { name: string } | null): string {
  switch (trigger) {
    case "Submission":
      return "When the record was submitted";
    case "Repeat":
      return "Repeat";
    case "Request":
      return requestedBy ? `Asked for by ${requestedBy.name}` : "Asked for";
    default:
      return trigger ?? "";
  }
}

/** An action taken on a hit. */
export function hitActionLabel(action: string): string {
  switch (action) {
    case "Matched":
      return "Marked as a match";
    case "Dismissed":
      return "Proposed as not a match";
    case "Confirmed":
      return "Confirmed as not a match";
    case "Reopened":
      return "Reopened";
    default:
      return action;
  }
}

/** The failure of a send (R19). The read carries no text of a provider, so the page shows none. */
export function failureLabel(failure: string): string {
  switch (failure) {
    case "Unreachable":
    case "Timeout":
    case "Unavailable":
      return "the provider could not be reached";
    case "Unauthorized":
      return "the provider refused the platform's key";
    case "BadResponse":
    case "InvalidAnswer":
      return "the provider's answer could not be read";
    default:
      return failure;
  }
}

/** The filter Status of the list of the firm's hits: the value in the address and what is sent. */
export const hitStatusFilters: { value: string; label: string; sent: string | undefined }[] = [
  { value: "ToDecide", label: "To decide", sent: "Open,NotAMatchProposed" },
  { value: "NotAMatchProposed", label: "Not a match, to confirm", sent: "NotAMatchProposed" },
  { value: "NotAMatch", label: "Not a match", sent: "NotAMatch" },
  { value: "Match", label: "Marked as a match", sent: "Match" },
  { value: "All", label: "All", sent: undefined },
];

/** The statuses a hit is not decided in, and holds an approval (R25, R33). */
export const hitsToDecideStatus = "Open,NotAMatchProposed";
