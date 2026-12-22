import { minorDigits } from "@/shared/format/money";

/** customer-portal-advice "Dates and words": what each value is shown as. No word of it has a tone (C122). */

const lineKinds: Record<string, string> = {
  Income: "Income (a year)",
  Spending: "Spending (a year)",
  Asset: "Something you own",
  Debt: "Something you owe",
};

export function lineKindLabel(kind: string) {
  return lineKinds[kind] ?? kind;
}

const importances: Record<string, string> = { Essential: "Essential", Important: "Important", NiceToHave: "Nice to have" };

export function importanceLabel(importance: string) {
  return importances[importance] ?? importance;
}

/** An amount a person said: "95,000 NZD", and with the minor unit when it is not whole. */
export function statedAmount(amount: number, currency: string) {
  const digits = Number.isInteger(amount) ? 0 : minorDigits(currency);
  const text = new Intl.NumberFormat("en-US", { minimumFractionDigits: digits, maximumFractionDigits: Math.max(digits, 4) }).format(amount);
  return `${text} ${currency}`;
}

const departures: Record<string, string> = {
  Lower: "Your adviser set a lower profile than your answers give.",
  Higher: "Your adviser set a higher profile than your answers give.",
};

/** Nothing for a profile that is the one the answers give. */
export function departureSentence(departure: string): string | null {
  return departures[departure] ?? null;
}

export const aboveCeilingSentence = "This is above the limit that some of your answers set.";

const outcomes: Record<string, string> = {
  Accepted: "You accepted this advice.",
  Declined: "You declined this advice.",
  AcceptedInPart: "You accepted part of this advice.",
};

export function outcomeSentence(outcome: string) {
  return outcomes[outcome] ?? outcome;
}

/** "8", "8 and 10", "8, 9 and 10". */
export function numbersInWords(numbers: number[]) {
  const words = numbers.map(String);
  return words.length < 2 ? words.join("") : `${words.slice(0, -1).join(", ")} and ${words.at(-1)}`;
}
