import { ruleLabel } from "@/features/monitoring/monitoringLabels";
import type { StateWord } from "@/features/dueDiligence/dueDiligenceLabels";
import { hitKindLabel } from "@/features/screening/screeningLabels";
import type { ReasonClosed, ReviewReason } from "@/features/review/reviewApi";
import { formatInstant } from "@/shared/time/instant";

// adviser-portal-due-diligence-review "Words and tones". A reason says that a fact changed or that a day came; no word
// here judges a Customer, or says how a review came out (RV14).

/** A record due for review (`review.due`, `reviewDue`): it waits for a person of the firm. */
export const reviewDueWord: StateWord = { word: "Due for review", tone: "attention" };

/** The status of a reason, a badge. */
export function reasonStatus(status: string): StateWord {
  switch (status) {
    case "Open":
      return { word: "Open", tone: "attention" };
    case "Closed":
      return { word: "Closed", tone: "done" };
    default:
      return { word: status, tone: "neutral" };
  }
}

/** The filter Status of the list of the firm's reasons: the value in the address and what is sent. */
export const reasonStatusFilters: { value: string; label: string; sent: string | undefined }[] = [
  { value: "Open", label: "Open", sent: "Open" },
  { value: "Closed", label: "Closed", sent: "Closed" },
  { value: "All", label: "All", sent: undefined },
];

/** The nine kinds, in the order of due-diligence-review §4.3, with the short name of each. */
export const reasonKinds: { value: string; label: string }[] = [
  { value: "ScheduledReview", label: "Review date" },
  { value: "TaxResidencyChanged", label: "Tax residency" },
  { value: "BankAccountName", label: "Bank account name" },
  { value: "ScreeningMatch", label: "Screening match" },
  { value: "EvidenceWithdrawn", label: "Evidence withdrawn" },
  { value: "RiskRatingNotOnList", label: "Risk rating" },
  { value: "RaisedByPerson", label: "Raised by a person" },
  { value: "MonitoringAlert", label: "Monitoring alert" },
  { value: "RelianceEnded", label: "Reliance ended" },
];

/** The short name of a kind; a kind the page does not know is printed by its name. */
export function reasonKindLabel(kind: string): string {
  return reasonKinds.find((item) => item.value === kind)?.label ?? kind;
}

function residency(value: string | null | undefined): string {
  switch (value) {
    case "NewZealand":
      return "New Zealand";
    case "Overseas":
      return "overseas";
    default:
      return value ?? "";
  }
}

/** A reason in words, from its kind and detail; the note of a reason raised by a person, as the person wrote it. */
export function reasonWords(reason: Pick<ReviewReason, "kind" | "detail" | "note">): string {
  const detail = reason.detail ?? {};
  switch (reason.kind) {
    case "ScheduledReview":
      return `The review date your firm set has come: ${detail.dueOn ?? ""}.`;
    case "TaxResidencyChanged":
      return `The tax residency changed from ${residency(detail.from)} to ${residency(detail.to)}.`;
    case "BankAccountName":
      return "A nominated bank account is in a name that does not hold the name on the record.";
    case "ScreeningMatch":
      return `A screening hit (${hitKindLabel(detail.hitKind ?? "")}) was marked as a match after the approval.`;
    case "EvidenceWithdrawn":
      return "A verification the approval rests on was withdrawn.";
    case "RiskRatingNotOnList":
      return `The risk rating "${detail.riskRating ?? ""}" is no longer on your firm's list.`;
    case "RaisedByPerson":
      return reason.note ?? "";
    case "MonitoringAlert":
      // adviser-portal-account-monitoring "A review reason of an alert": the name of the rule, from the detail.
      return `An alert of account monitoring (${ruleLabel(String(detail.rule ?? ""))}) was closed as not explained.`;
    case "RelianceEnded":
      return "A reliance arrangement has ended, and the other firm's verification records never came.";
    default:
      return reason.kind;
  }
}

/** Who raised a reason: a person for a reason by hand, the platform's check for every other kind (R4). */
export function raisedByLabel(reason: Pick<ReviewReason, "kind" | "raisedBy">): string {
  return reason.kind === "RaisedByPerson" && reason.raisedBy ? `by ${reason.raisedBy.name}` : "by the platform's check";
}

/** How a reason was closed: by an approval or by a no-update decision, with who and when. */
export function closedLabel(closed: ReasonClosed): string {
  switch (closed.how) {
    case "Approval":
      return `by the approval of submission ${closed.submission}, by ${closed.by.name} on ${formatInstant(closed.at)}`;
    case "NoUpdate":
      return `by a no-update decision of ${closed.by.name} on ${formatInstant(closed.at)}`;
    default:
      return `${closed.how}, by ${closed.by.name} on ${formatInstant(closed.at)}`;
  }
}
