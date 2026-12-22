import { formatMoney } from "@/shared/format/money";

/** adviser-portal-advice "Words": what each value of a fact find and of an assessment is shown as. None has a tone. */

const missingLabels: Record<string, string> = {
  FinancialSituation: "Financial situation",
  Needs: "Needs",
  Goals: "Goals",
};

export function missingLabel(part: string) {
  return missingLabels[part] ?? part;
}

export const lineKinds = [
  { value: "Income", label: "Income (a year)" },
  { value: "Spending", label: "Spending (a year)" },
  { value: "Asset", label: "Asset" },
  { value: "Debt", label: "Debt" },
];

export function lineKindLabel(kind: string) {
  return lineKinds.find((item) => item.value === kind)?.label ?? kind;
}

export const importances = [
  { value: "Essential", label: "Essential" },
  { value: "Important", label: "Important" },
  { value: "NiceToHave", label: "Nice to have" },
];

export function importanceLabel(importance: string) {
  return importances.find((item) => item.value === importance)?.label ?? importance;
}

const questionKindLabels: Record<string, string> = {
  Tolerance: "Counts towards the score",
  Capacity: "Can lower the profile",
};

export function questionKindLabel(kind: string) {
  return questionKindLabels[kind] ?? kind;
}

/** What an answer counts for: its score, or the ceiling it sets. */
export function countsFor(kind: string, score: number | null, ceiling: string | null) {
  if (kind === "Capacity") {
    return ceiling ? `Ceiling of ${ceiling}` : "No ceiling";
  }
  return `Score ${score ?? 0}`;
}

/** The profile set beside the one the answers give; nothing when they are the same. */
export function departureLabel(departure: string) {
  switch (departure) {
    case "Lower":
      return "Set lower than the answers give";
    case "Higher":
      return "Set higher than the answers give";
    default:
      return "";
  }
}

export const aboveCeilingLabel = "Above the ceiling that the answers set";

export const offListLabel = "This profile is no longer on the firm's list.";

export function assessmentState({ current, withdrawn }: { current: boolean; withdrawn: unknown }) {
  if (withdrawn) {
    return "Withdrawn";
  }
  return current ? "Current" : "Earlier";
}

/** An amount a person stated: whole, or with two decimals at least. */
export function statedAmount(amount: number, currency: string) {
  return formatMoney(amount, currency, Number.isInteger(amount) ? 0 : 2);
}

/** "8", "8 and 10", "8, 9 and 10". */
export function numbersInWords(numbers: number[]) {
  const words = numbers.map(String);
  return words.length < 2 ? words.join("") : `${words.slice(0, -1).join(", ")} and ${words.at(-1)}`;
}
