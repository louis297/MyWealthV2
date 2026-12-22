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

const actions: Record<string, string> = {
  Assign: "Put this account into the portfolio",
  Keep: "Keep the portfolio the account has",
  Change: "Change the account to this portfolio",
  Remove: "Take the portfolio off the account",
};

export function actionLabel(action: string) {
  return actions[action] ?? action;
}

const channels: Record<string, string> = {
  InPerson: "in person",
  Phone: "by phone",
  VideoCall: "by video call",
  Email: "by email",
  Post: "by post",
  Other: "another way",
};

export function channelLabel(channel: string) {
  return channels[channel] ?? channel;
}

const outcomes: Record<string, string> = {
  Accepted: "You accepted this advice.",
  Declined: "You declined this advice.",
  AcceptedInPart: "You accepted part of this advice.",
};

export function outcomeSentence(outcome: string) {
  return outcomes[outcome] ?? outcome;
}

export const noProfileSentence = "No risk profile was recorded for you when this advice was given.";

/** What the firm lists the portfolio for, beside the profile of the Customer. It is the firm's statement, no verdict. */
export function matchSentence(match: string, profile: string | null) {
  const named = profile ? ` (${profile})` : "";
  switch (match) {
    case "Named":
      return `Your adviser's firm lists this portfolio for your risk profile${named}.`;
    case "NotNamed":
      return `Your adviser's firm does not list this portfolio for your risk profile${named}.`;
    case "NotStated":
      return "Your adviser's firm lists no risk profile for this portfolio.";
    case "NoProfile":
      return noProfileSentence;
    default:
      return match;
  }
}

const assetCategories: Record<string, string> = {
  CashAndCashEquivalents: "Cash and cash equivalents",
  NewZealandFixedInterest: "New Zealand fixed interest",
  InternationalFixedInterest: "International fixed interest",
  AustralasianEquities: "Australasian equities",
  InternationalEquities: "International equities",
  ListedProperty: "Listed property",
  UnlistedProperty: "Unlisted property",
  Commodities: "Commodities",
  Other: "Other",
};

export function assetCategoryLabel(category: string) {
  return assetCategories[category] ?? category;
}

/** A share of a portfolio in percent, with up to two decimals: "33.33%". */
export function shareText(share: number) {
  return `${Math.round((share + Number.EPSILON) * 100) / 100}%`;
}

/** "8", "8 and 10", "8, 9 and 10". */
export function numbersInWords(numbers: number[]) {
  const words = numbers.map(String);
  return words.length < 2 ? words.join("") : `${words.slice(0, -1).join(", ")} and ${words.at(-1)}`;
}
