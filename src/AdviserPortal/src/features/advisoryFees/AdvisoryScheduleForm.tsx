import { type FormEvent, useRef, useState } from "react";
import { FieldRow, FormActions, Messages, Muted, SelectField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { FieldDescription, FieldError, FieldLegend, FieldSet } from "@/components/ui/field";
import { Input } from "@/components/ui/input";
import { SelectItem } from "@/components/ui/select";
import {
  AdvisoryFeePreviewPanel,
  type AdvisoryPreviewSchedule,
  useAdvisoryFeePreview,
} from "@/features/advisoryFees/AdvisoryFeePreview";
import { advisoryChargedFromLine, advisoryUtcDaysHelp } from "@/features/advisoryFees/advisoryFeeText";
import {
  advisoryDraftErrors,
  advisoryDraftValues,
  type AdvisoryScheduleDraft,
} from "@/features/advisoryFees/advisoryScheduleDraft";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import { type DraftBand, type FieldErrors, hasErrors, maxBands } from "@/features/fees/scheduleDraft";
import { nextDay, todayUtc } from "@/features/fees/scheduleState";
import { FormField } from "@/features/fees/TradeScheduleForm";

/** The form values the preview sends, or null while the schedule fields fail the form's checks (FA13). */
function previewSchedule(
  draft: AdvisoryScheduleDraft,
  decimalPlaces: number | undefined,
  earliest: string,
): AdvisoryPreviewSchedule | null {
  if (hasErrors(advisoryDraftErrors(draft, { decimalPlaces, earliest, required: true, effectiveFrom: false }))) {
    return null;
  }
  const { currency, bands } = advisoryDraftValues(draft);
  return { currency, bands };
}

/**
 * The create / edit form of one advisory fee schedule (adviser-portal-advisory-fees "Create / edit form"): the band
 * editor of F6 with no minimum and no cap. Checks the draft before calling `onSubmit`.
 */
export function AdvisoryScheduleForm({
  initial,
  currencyLocked,
  submitLabel,
  serverErrors,
  generalErrors,
  submitDisabled = false,
  onSubmit,
}: {
  initial: AdvisoryScheduleDraft;
  currencyLocked: boolean;
  submitLabel: string;
  serverErrors: FieldErrors;
  generalErrors: string[];
  /** Set while the loaded rowVersion is stale, so the old version is never resent (FA8). */
  submitDisabled?: boolean;
  onSubmit: (draft: AdvisoryScheduleDraft) => void;
}) {
  const [draft, setDraft] = useState(initial);
  const [submitted, setSubmitted] = useState(false);
  const bandSeq = useRef(initial.bands.length);
  const currencies = useGetCurrenciesQuery();
  const decimalPlaces = currencies.data?.find((item) => item.code === draft.currency)?.decimalPlaces;
  const earliest = nextDay(todayUtc());
  const ownErrors = advisoryDraftErrors(draft, { decimalPlaces, earliest, required: submitted, effectiveFrom: true });
  const preview = useAdvisoryFeePreview(previewSchedule(draft, decimalPlaces, earliest));

  function errorsFor(key: string) {
    return ownErrors[key] ?? serverErrors[key] ?? preview.fieldErrors[key];
  }

  function updateBand(key: string, patch: Partial<DraftBand>) {
    setDraft((current) => ({
      ...current,
      bands: current.bands.map((band) => (band.key === key ? { ...band, ...patch } : band)),
    }));
  }

  function addBand() {
    const key = `band-${bandSeq.current}`;
    bandSeq.current += 1;
    setDraft((current) => ({ ...current, bands: [...current.bands, { key, from: "", ratePercent: "" }] }));
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    if (submitDisabled) {
      return;
    }
    setSubmitted(true);
    if (hasErrors(advisoryDraftErrors(draft, { decimalPlaces, earliest, required: true, effectiveFrom: true }))) {
      return;
    }
    onSubmit(draft);
  }

  return (
    <>
      <Messages messages={generalErrors} />
      <Card>
        <CardContent>
          <form className="flex flex-col gap-4" onSubmit={submit} noValidate>
            {currencyLocked ? (
              <FormField id="advisory-currency" label="Currency" width="short" errors={errorsFor("currency")}>
                <Input id="advisory-currency" value={draft.currency} readOnly />
              </FormField>
            ) : (
              <div className="flex flex-col gap-1">
                <SelectField
                  id="advisory-currency"
                  label="Currency"
                  width="short"
                  value={draft.currency}
                  onChange={(event) => setDraft((current) => ({ ...current, currency: event.target.value }))}
                  required
                >
                  <SelectItem value="">Select a currency</SelectItem>
                  {(currencies.data ?? []).map((item) => (
                    <SelectItem key={item.code} value={item.code}>
                      {item.code}
                    </SelectItem>
                  ))}
                </SelectField>
                <FieldError errors={errorsFor("currency")?.map((message) => ({ message }))} />
              </div>
            )}
            <FormField
              id="advisory-effective-from"
              label="Effective from"
              width="short"
              errors={errorsFor("effectivefrom")}
              description={advisoryUtcDaysHelp}
            >
              <Input
                id="advisory-effective-from"
                type="date"
                min={earliest}
                value={draft.effectiveFrom}
                onChange={(event) => setDraft((current) => ({ ...current, effectiveFrom: event.target.value }))}
                required
              />
            </FormField>
            <FieldSet>
              <FieldLegend>Bands</FieldLegend>
              <FieldDescription>
                Each band's rate a year applies to the part of the account's value from its start up to the next band.
              </FieldDescription>
              {draft.bands.map((band, index) => {
                const number = index + 1;
                return (
                  <FieldRow key={band.key}>
                    <FormField
                      id={`advisory-band-${band.key}-from`}
                      label={`Band ${number} from`}
                      errors={errorsFor(`bands[${index}].from`)}
                    >
                      <Input
                        id={`advisory-band-${band.key}-from`}
                        inputMode="decimal"
                        value={band.from}
                        readOnly={index === 0}
                        onChange={(event) => updateBand(band.key, { from: event.target.value })}
                      />
                    </FormField>
                    <FormField
                      id={`advisory-band-${band.key}-rate`}
                      label={`Band ${number} rate (%)`}
                      width="short"
                      errors={errorsFor(`bands[${index}].ratepercent`)}
                    >
                      <Input
                        id={`advisory-band-${band.key}-rate`}
                        inputMode="decimal"
                        value={band.ratePercent}
                        onChange={(event) => updateBand(band.key, { ratePercent: event.target.value })}
                      />
                    </FormField>
                    {index > 0 ? (
                      <Button
                        type="button"
                        variant="outline"
                        aria-label={`Remove band ${number}`}
                        onClick={() =>
                          setDraft((current) => ({
                            ...current,
                            bands: current.bands.filter((item) => item.key !== band.key),
                          }))
                        }
                      >
                        Remove
                      </Button>
                    ) : null}
                  </FieldRow>
                );
              })}
              <FieldError errors={errorsFor("bands")?.map((message) => ({ message }))} />
              {draft.bands.length < maxBands ? (
                <Button type="button" variant="outline" onClick={addBand}>
                  Add band
                </Button>
              ) : (
                <p className="text-sm text-muted-foreground">A schedule can have at most 10 bands.</p>
              )}
            </FieldSet>
            <AdvisoryFeePreviewPanel preview={preview} decimalPlaces={decimalPlaces} />
            <Muted>{advisoryChargedFromLine}</Muted>
            <FormActions>
              <Button type="submit" disabled={submitDisabled}>
                {submitLabel}
              </Button>
            </FormActions>
          </form>
        </CardContent>
      </Card>
    </>
  );
}
