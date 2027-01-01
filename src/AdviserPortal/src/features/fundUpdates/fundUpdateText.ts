// adviser-portal-fund-update "Dates, amounts and words". Every figure is a field of a read: nothing is added or rounded here.

/** The fund as an Adviser and a Customer know it. */
export const fundAndSymbol = ({ name, symbol }: { name: string; symbol: string }) => `${name} (${symbol})`;

export const noneReleased = "None released";

export const readyWords = (ready: boolean) => (ready ? "Ready" : "Not ready");

/** What a quarter end that is not ready waits for. */
export const notReadyWords: Record<string, string> = {
  NoPrice: "The fund has no unit price on or before this day.",
  NotDealt: "The dealing of the fund is not done through this day yet.",
  NotAttributed: "The income of the fund is not attributed through this day yet.",
};
