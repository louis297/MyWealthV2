// adviser-portal-fund-update "Dates, amounts and words". Every figure is a field of a read: nothing is added or rounded here.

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
