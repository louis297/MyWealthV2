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

/** The entries of each stage, the stages and the entries in the order of the read. */
export function byStage<T extends { stage: string }>(entries: T[]): { stage: string; entries: T[] }[] {
  return [...new Set(entries.map((entry) => entry.stage))].map((stage) => ({
    stage,
    entries: entries.filter((entry) => entry.stage === stage),
  }));
}
