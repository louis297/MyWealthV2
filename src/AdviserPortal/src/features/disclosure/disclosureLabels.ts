/** adviser-portal-disclosure "Words": what each value of a disclosure is shown as. None has a tone. */

const sectionLabels: Record<string, string> = {
  Products: "Products and providers",
  Limits: "Limits of the advice",
  Reliability: "Reliability events of the firm",
  Fees: "Fees",
  Conflicts: "Conflicts of interest and incentives",
  Complaints: "Complaints and dispute resolution",
  Duties: "Duties",
};

/** The seven sections in the order of a statement (advice-disclosure R6). */
export const allSections = Object.keys(sectionLabels);

export function sectionLabel(section: string) {
  return sectionLabels[section] ?? section;
}

/** The names of some sections in one line, in the order they come. */
export function sectionsInLine(sections: string[]) {
  return sections.map(sectionLabel).join(", ");
}

const stageLabels: Record<string, string> = {
  NatureAndScope: "When the nature and scope of the advice is known",
  Advice: "With the advice",
};

export function stageLabel(stage: string) {
  return stageLabels[stage] ?? stage;
}

const stateLabels: Record<string, string> = {
  NoStatement: "No statement written",
  NotGiven: "Not given",
  Given: "Given",
  Changed: "Changed since it was given",
};

/** The state of a section, and of the statement about an Adviser. */
export function stateLabel(state: string) {
  return stateLabels[state] ?? state;
}

/** advice-disclosure R19: what the person who recorded a line stated about writing. */
export function inWritingWords({ inWriting, writtenOffered }: { inWriting: boolean; writtenOffered: boolean | null }) {
  if (inWriting) {
    return "In writing";
  }
  return writtenOffered
    ? "Not in writing. The customer was told that it is available in writing on request."
    : "Not in writing. The customer was not told that it is available in writing.";
}

/** The state in a few words, with the day for what was given. */
export function givenOrState({ state, given }: { state: string; given: { givenOn: string } | null }) {
  return state === "Given" && given ? `Given on ${given.givenOn}` : stateLabel(state);
}

/** Whether the read says of a stage that lines name every part of it at a version that counts (advice-disclosure R27). */
export function allGivenNow(stageState: string) {
  return stageState === "Complete";
}

/** advice-disclosure R13: what the firm states of one of its Advisers, in a sentence. */
export function financialAdviserSentence(name: string, financialAdviser: boolean) {
  return financialAdviser
    ? `${name} is a financial adviser and gives advice on behalf of your firm.`
    : `Your firm states that ${name} is not a financial adviser who gives advice on its behalf.`;
}

export function noEventSentence(name: string) {
  return `Your firm states no reliability event for ${name}.`;
}

/** The entries of each stage, the stages and the entries in the order of the read. */
export function byStage<T extends { stage: string }>(entries: T[]): { stage: string; entries: T[] }[] {
  return [...new Set(entries.map((entry) => entry.stage))].map((stage) => ({
    stage,
    entries: entries.filter((entry) => entry.stage === stage),
  }));
}
