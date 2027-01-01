// adviser-portal-fund-update "Dates, amounts and words". Every figure is a field of a read: nothing is added or rounded here.

import type { TargetMix } from "@/features/fundUpdates/fundUpdatesApi";
import type { TargetMixRow } from "@/features/managedFunds/managedFundsApi";
import { formatAmount } from "@/shared/format/money";

/** "-4.50%": a percentage with the decimals that the read has. */
export const percentText = (percent: number, decimals: number) => `${formatAmount(percent, decimals)}%`;

/** The limit of a text, under its field. */
export const atMost = (characters: number) => `At most ${formatAmount(characters)} characters.`;

/** The fund as an Adviser and a Customer know it. */
export const fundAndSymbol = ({ name, symbol }: { name: string; symbol: string }) => `${name} (${symbol})`;

export const noneReleased = "None released";

/** What a document prints where a text or the target mix is missing. */
export const notStated = "Not stated";

/** The line over the list of what is missing. */
export const printsNotStated = `A document made now prints "${notStated}" for:`;

/** What a document of the quarter end would print as "Not stated". */
export function missingWords(code: string, quarterEnd: string): string {
  const words: Record<string, string> = {
    SchemeName: "The name of the scheme",
    Description: "The description of the fund",
    RiskProfileUrl: "The address where a person works out a risk profile",
    OfferRegisterUrl: "The address of the offer register",
    KeyPersonnel: `Key personnel: nobody was in a position on ${quarterEnd}`,
    TargetMix: `The target investment mix of ${quarterEnd}`,
  };
  return words[code] ?? code;
}

export const readyWords = (ready: boolean) => (ready ? "Ready" : "Not ready");

/** What a quarter end that is not ready waits for. */
export const notReadyWords: Record<string, string> = {
  NoPrice: "The fund has no unit price on or before this day.",
  NotDealt: "The dealing of the fund is not done through this day yet.",
  NotAttributed: "The income of the fund is not attributed through this day yet.",
};

/** Why a return after tax has no figure. */
export const noTaxFigureWords: Record<string, string> = {
  NoTaxSettings: "Not worked out: the fund has no tax settings for this period.",
  NotAttributed: "Not worked out yet: the income of the fund is not attributed through the end of the period.",
};

/** The status of a pricing error inside a sentence about a return. */
export const errorOfReturnWords: Record<string, string> = {
  Approved: "approved, waits for the valuation run",
  Applied: "applied",
  NotMaterial: "not material",
};

export const mixStateWords: Record<string, string> = { InEffect: "In effect", Pending: "Not yet in effect" };

/** Which days a target investment mix is for, as its heading. */
export const mixFrom = ({ effectiveFrom }: { effectiveFrom: string | null }) =>
  effectiveFrom === null ? "From the fund's first day" : `From ${effectiveFrom}`;

/** The mix in effect with the latest day. The read has the first mix first, and then goes by their days. */
export const mixOfToday = (mixes: TargetMix[]) => mixes.filter((mix) => mix.state === "InEffect").at(-1);

/** "35% to 55%": the two ends of the range of a row, which are given together. */
export const rangeText = ({ min, max }: Pick<TargetMixRow, "min" | "max">) => (min === null || max === null ? "No range" : `${min}% to ${max}%`);
