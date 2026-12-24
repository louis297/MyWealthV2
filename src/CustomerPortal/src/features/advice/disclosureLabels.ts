/** customer-portal-disclosure "Dates and words": the headings that the advice document prints (advice-document R27), so that
 * "we" and "our" are the firm. No word of it has a tone or says a state (C137). */
const sections: Record<string, string> = {
  Products: "What we give advice on",
  Limits: "The limits of our advice",
  Reliability: "Reliability events",
  Fees: "Fees for advice",
  Conflicts: "Conflicts of interest and incentives",
  Complaints: "Complaints",
  Duties: "Our duties",
};

export function sectionHeading(section: string) {
  return sections[section] ?? section;
}
