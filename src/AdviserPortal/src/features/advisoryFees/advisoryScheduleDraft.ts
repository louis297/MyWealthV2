import type { FeeBand } from "@/features/fees/feesApi";
import { type DraftBand, draftErrors, type FieldErrors } from "@/features/fees/scheduleDraft";

/** The advisory fee schedule form as typed: the trade fee form without a minimum and a cap (FA5, point 3). */
export type AdvisoryScheduleDraft = {
  currency: string;
  effectiveFrom: string;
  bands: DraftBand[];
};

export type AdvisoryDraftCheck = {
  decimalPlaces: number | undefined;
  earliest: string;
  required: boolean;
  effectiveFrom: boolean;
};

export function emptyAdvisoryDraft(): AdvisoryScheduleDraft {
  return { currency: "", effectiveFrom: "", bands: [{ key: "band-0", from: "0", ratePercent: "" }] };
}

/** The checks of the band editor (F6, FA6), keyed like the server's `errors`, lower-cased. */
export function advisoryDraftErrors(draft: AdvisoryScheduleDraft, check: AdvisoryDraftCheck): FieldErrors {
  const errors = draftErrors(
    { quoteCurrency: draft.currency, effectiveFrom: draft.effectiveFrom, minimum: "0", cap: "", bands: draft.bands },
    check,
  );
  if (errors.quotecurrency) {
    delete errors.quotecurrency;
    errors.currency = ["Choose a currency."];
  }
  return errors;
}

export type AdvisoryScheduleValues = { currency: string; effectiveFrom: string; bands: FeeBand[] };

/** Call only on a draft that passed `advisoryDraftErrors`. */
export function advisoryDraftValues(draft: AdvisoryScheduleDraft): AdvisoryScheduleValues {
  return {
    currency: draft.currency,
    effectiveFrom: draft.effectiveFrom,
    bands: draft.bands.map((band) => ({ from: Number(band.from), ratePercent: Number(band.ratePercent) })),
  };
}
