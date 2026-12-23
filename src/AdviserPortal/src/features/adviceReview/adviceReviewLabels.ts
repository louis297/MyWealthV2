import type { AdviceReasonClosed, AdviceReviewReason } from "@/features/adviceReview/adviceReviewApi";

// advice-review §9 "Words and tones". A reason says that something changed or that a day came. No word here says that
// advice is wrong or that a portfolio does not suit a customer (R54), and no reason is in a tone of a fault.

/** The ten kinds, in the order of advice-review §4.3, with the short name of each for the filter. */
export const adviceReasonKinds: { value: string; label: string }[] = [
  { value: "ScheduledReview", label: "Review date" },
  { value: "FactFindChanged", label: "Fact find changed" },
  { value: "RiskProfileChanged", label: "Risk profile changed" },
  { value: "RiskProfileAge", label: "Age of the risk profile" },
  { value: "AssessmentWithdrawn", label: "Assessment withdrawn" },
  { value: "SuitedProfilesChanged", label: "Suited profiles changed" },
  { value: "PortfolioWeightsChanged", label: "Target weights changed" },
  { value: "AssignedWithoutAdvice", label: "No advice named" },
  { value: "AdviceNotInForce", label: "Advice not in force" },
  { value: "RaisedByPerson", label: "Raised by a person" },
];

/** One name, a list of names, or none of either. */
function profiles(value: string | string[] | null | undefined) {
  const names = Array.isArray(value) ? value : value ? [value] : [];
  return names.length > 0 ? names.join(", ") : "no risk profile";
}

/** The months from one day to another, counted as the platform counts them (R11): the last day of a month stands for a later one. */
function monthsBetween(from: string, to: string) {
  const [[fromYear, fromMonth], [toYear, toMonth]] = [from, to].map((day) => day.split("-").map(Number));
  return (toYear - fromYear) * 12 + toMonth - fromMonth;
}

/** A reason in words, from its kind and its detail; the note of a reason raised by a person, as the person wrote it. */
export function adviceReasonWords(reason: Pick<AdviceReviewReason, "kind" | "detail" | "note">): string {
  const detail = reason.detail ?? {};
  const portfolio = detail.portfolio?.name ?? "";
  switch (reason.kind) {
    case "ScheduledReview":
      return `The review date your firm set has come: ${detail.dueOn ?? ""}.`;
    case "FactFindChanged":
      return detail.fromVersion
        ? `The fact find was changed after this advice: the advice rests on version ${detail.fromVersion}, and the fact find is at version ${detail.toVersion}.`
        : "The advice rests on no fact find, and the customer has one now.";
    case "RiskProfileChanged":
      return `The customer's risk profile is ${profiles(detail.to)}. This advice rests on ${profiles(detail.from)}.`;
    case "RiskProfileAge": {
      const months = monthsBetween(detail.statedOn ?? "", detail.dueOn ?? "");
      return `The customer's answers to the risk questionnaire are from ${detail.statedOn}. Your firm asks again after ${countOf(months, "month")}.`;
    }
    case "AssessmentWithdrawn":
      return "The risk profile assessment that this advice rests on was withdrawn.";
    case "SuitedProfilesChanged":
      return `Your firm now states ${portfolio} for ${profiles(detail.to)}. When this advice was given it stated it for ${profiles(detail.from)}.`;
    case "PortfolioWeightsChanged":
      return `The target weights of ${portfolio} are no longer those of the advice that this account follows.`;
    case "AssignedWithoutAdvice":
      return `This account follows ${portfolio}, and nothing says which advice that follows.`;
    case "AdviceNotInForce":
      return `This account follows ${portfolio} on advice that was replaced or withdrawn.`;
    case "RaisedByPerson":
      return reason.note ?? "";
    default:
      return reason.kind;
  }
}

/** R28: what ended, by what the kind is about. A kind about a record and an assignment ends with either. */
function endedWords(kind: string) {
  switch (kind) {
    case "AssignedWithoutAdvice":
    case "AdviceNotInForce":
      return "Closed when the portfolio was taken off the account";
    case "SuitedProfilesChanged":
    case "PortfolioWeightsChanged":
      return "Closed when the advice was withdrawn or the portfolio was taken off the account";
    default:
      return "Closed when the advice was withdrawn";
  }
}

/** How a reason was closed, in words (R26 to R29). */
export function adviceClosedWords(kind: string, closed: AdviceReasonClosed): string {
  switch (closed.how) {
    case "NewAdvice":
      return `Closed by new advice: ${closed.adviceRecord?.title ?? ""}, given by ${closed.by.name}`;
    case "AdviceLinked":
      return `Closed when ${closed.by.name} named the advice of the account`;
    case "Ended":
      return endedWords(kind);
    case "Decision":
      return `Closed by ${closed.by.name}: no new advice`;
    default:
      return closed.how;
  }
}

/** "1 open reason", "4 open reasons". */
export function countOf(count: number, thing: string) {
  return `${count} ${thing}${count === 1 ? "" : "s"}`;
}
