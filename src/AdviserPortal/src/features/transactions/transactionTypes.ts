/** adviser-portal-fund-dealing "Words": the types whose name is not a word of a page. */
const words: Record<string, string> = { UnitIssue: "Units issued", UnitCancellation: "Units cancelled" };

/** The words of a Transaction type, for every list and page that shows one. */
export const typeWords = (type: string) => words[type] ?? type;
