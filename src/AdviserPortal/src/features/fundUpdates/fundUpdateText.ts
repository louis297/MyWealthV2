// adviser-portal-fund-update "Dates, amounts and words". Every figure is a field of a read: nothing is added or rounded here.

import type { FundUpdateRelease, RiskIndicator, TargetMix } from "@/features/fundUpdates/fundUpdatesApi";
import type { TargetMixRow } from "@/features/managedFunds/managedFundsApi";
import { assetCategoryLabel } from "@/features/portfolios/assetCategories";
import { formatAmount } from "@/shared/format/money";
import { formatInstant } from "@/shared/time/instant";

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

export const noQuarterEnded = "No quarter of this fund has ended yet.";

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

/** The category of an asset, or what the figures have in its place. An asset in no category is "Unknown". */
export const assetTypeWords = (type: string) => (type === "DiversifiedFund" ? "Interest in a diversified fund" : assetCategoryLabel(type));

/** What the risk indicator rests on, or why there is none. */
export function riskBasisWords({ basis, weeks, from, to }: RiskIndicator): string {
  switch (basis) {
    case "FundReturns":
      return `From the weekly returns of the five years to ${to}.`;
    case "FundReturnsShort":
      return `From ${weeks} weekly returns, ${from} to ${to}: fewer than five years. No market index return fills the rest.`;
    case "NotAvailable":
      return `Not worked out: the fund has ${weeks} weekly returns, fewer than 52.`;
    default:
      return basis;
  }
}

/**
 * The notes of a document in short, each once: the document prints the full sentence of each, with the name of the firm (point 8). The
 * server sends one note for each pricing error.
 */
export function noteLines(codes: string[], of: { quarterEnd: string; taxFrom: string | null; taxTo: string | null }): string[] {
  const words: Record<string, string> = {
    ReturnsFromUnitPrices: "Returns are worked out from the published unit prices.",
    NoMarketIndex: "No market index return is shown.",
    TaxFrom: `The fund's tax settings hold from ${of.taxFrom}. Returns after tax count no tax before that day.`,
    TaxTo: `The fund's tax settings end on ${of.taxTo}. Returns after tax count no tax after that day.`,
    NoTax: "The fund has no tax settings. No return after tax is worked out.",
    TaxIncomplete: "The income of some days could not be worked out in full. The tax in the returns after tax leaves out what was missing.",
    PricingError: "A pricing error is recorded for a unit price that the figures read. The returns use the published price.",
    ValueIncomplete: `Some assets of the fund could not be valued on ${of.quarterEnd}. The total value, the mix and the largest assets leave them out.`,
    ChargesEstimated: "The fund charges are an estimate: the fund has not existed for a whole year to 31 March.",
    ChargesIncomplete: "On some days of the period the value of the fund left an asset out.",
    ChargesOfUnderlyingFunds: "The fund charges leave out the charges inside a fund that this fund invests in.",
    RiskShortHistory: "The risk indicator rests on fewer than five years of returns.",
    RiskNotAvailable: "No risk indicator is worked out: the fund has less than one year of weekly returns.",
    RiskStated: "Your firm states the risk category itself.",
    MixUnknown: '"Unknown" is an asset that nobody has put into an asset category.',
    MixOther: 'The document says what "Other" is.',
    Country: "The country of an asset is where its issuer is resident for tax, as your firm recorded it.",
  };
  return [...new Set(codes)].map((code) => words[code] ?? code);
}

/** The state of a release in short: a release that is not current was replaced or withdrawn. */
export function stateOfRelease({ replacedAt, withdrawn }: FundUpdateRelease): string {
  if (withdrawn) {
    return `Withdrawn ${formatInstant(withdrawn.at)}`;
  }
  return replacedAt ? `Replaced ${formatInstant(replacedAt)}` : "Current";
}

/** The state of the release that names a document: the current one, or else its newest. A document that was never released has none. */
export function stateOfDocument(executionId: string, releases: FundUpdateRelease[]): string | null {
  const named = releases.filter((release) => release.executionId === executionId);
  const release = named.find(({ current }) => current) ?? named.at(0);
  return release ? stateOfRelease(release) : null;
}
