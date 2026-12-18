import type { StatusTone } from "@/components/portal";
import type { RelianceArrangement } from "@/features/reliance/relianceApi";

// adviser-portal-due-diligence-reliance "Words and tones".

/** The two directions, in the words of the list. */
export const directions: { value: string; label: string }[] = [
  { value: "Inward", label: "Your firm relies on it" },
  { value: "Outward", label: "It relies on your firm" },
];

export function directionLabel(direction: string): string {
  return directions.find((item) => item.value === direction)?.label ?? direction;
}

/** The four bases, each with the sentence of due-diligence-reliance R7, said under the select of the form. */
export const bases: { value: string; label: string; sentence: string }[] = [
  {
    value: "ReportingEntity",
    label: "Reporting entity",
    sentence: "The firm that does the due diligence does it as a reporting entity under the Act.",
  },
  {
    value: "OverseasEquivalent",
    label: "Overseas equivalent",
    sentence: "It is resident in another country and is supervised or regulated there for AML/CFT purposes.",
  },
  {
    value: "BusinessGroupMember",
    label: "Member of the same business group",
    sentence: "The two firms are members of the same designated business group.",
  },
  { value: "Agent", label: "Agent", sentence: "It acts as an agent that the relying firm authorised." },
];

export function basisLabel(basis: string): string {
  return bases.find((item) => item.value === basis)?.label ?? basis;
}

/** An arrangement in force or ended; neither has a tone of attention. */
export function arrangementStatus(status: string): { word: string; tone: StatusTone } {
  return { word: status === "InForce" ? "In force" : status === "Ended" ? "Ended" : status, tone: "neutral" };
}

/** The filter Status of the list; `All` in the address sends none. The list opens on "In force" (point 9). */
export const statusFilters: { value: string; label: string; sent: string | undefined }[] = [
  { value: "InForce", label: "In force", sent: "InForce" },
  { value: "Ended", label: "Ended", sent: "Ended" },
  { value: "All", label: "All", sent: undefined },
];

function count(n: number, one: string, many: string) {
  return `${n} ${n === 1 ? one : many}`;
}

/**
 * What an arrangement is in use for: for an inward one the verifications in force and, when above 0, those with
 * records awaited; for an outward one the files made.
 */
export function inUseLines(arrangement: Pick<RelianceArrangement, "direction" | "verificationsInForce" | "recordsAwaited" | "filesMade">): string[] {
  if (arrangement.direction === "Outward") {
    return [count(arrangement.filesMade, "file made", "files made")];
  }
  const lines = [count(arrangement.verificationsInForce, "verification in force", "verifications in force")];
  if (arrangement.recordsAwaited > 0) {
    lines.push(`${arrangement.recordsAwaited} with records awaited`);
  }
  return lines;
}

/** adviser-portal-due-diligence-reliance "The arrangements of the firm": over the list. */
export const overList =
  "An arrangement is your firm's record of its arrangement with one other firm. It is not the written agreement, which your firm keeps. The platform checks nothing about the other firm.";

/** "One arrangement": under what it is in use for. */
export const namesNoCustomer = "It names no customer. The Due Diligence Register marks the records that rest on another firm.";
