import { formatMoney } from "@/shared/format/money";

/** adviser-portal-advice "Words": what each value of a fact find is shown as. None has a tone. */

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

/** An amount a person stated: whole, or with two decimals at least. */
export function statedAmount(amount: number, currency: string) {
  return formatMoney(amount, currency, Number.isInteger(amount) ? 0 : 2);
}
