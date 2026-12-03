import { skipToken } from "@reduxjs/toolkit/query";
import { Fragment, useRef, useState } from "react";
import { Muted } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Field, FieldError, FieldLabel } from "@/components/ui/field";
import { Input } from "@/components/ui/input";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import {
  type AdvisoryFeePreview,
  type AdvisoryFeePreviewBody,
  usePreviewAdvisoryFeesQuery,
} from "@/features/advisoryFees/advisoryFeesApi";
import type { FeeBand } from "@/features/fees/feesApi";
import { type FieldErrors, problemErrors } from "@/features/fees/scheduleDraft";
import { formatMoney } from "@/shared/format/money";
import { useDebouncedValue } from "@/shared/hooks/useDebouncedValue";

/** The schedule part of a preview body. Null while the form fails its own checks (FA13). */
export type AdvisoryPreviewSchedule = { currency: string; bands: FeeBand[] };

type DraftValue = { key: string; value: string };

export const maxPreviewValues = 5;
const previewDelayMs = 300;
const valuePattern = /^\d+(?:\.\d{1,4})?$/;

function valueError(value: string) {
  const text = value.trim();
  return valuePattern.test(text) && Number(text) > 0 ? undefined : "Each value must be above 0 with at most 4 decimals.";
}

export type AdvisoryFeePreviewState = {
  values: DraftValue[];
  setValue: (key: string, value: string) => void;
  addValue: () => void;
  removeValue: (key: string) => void;
  valueErrors: (index: number) => string[] | undefined;
  incomplete: boolean;
  result: AdvisoryFeePreview | undefined;
  /** A preview 400's `errors` for the schedule fields, keyed like the form's own checks. */
  fieldErrors: FieldErrors;
};

/**
 * adviser-portal-advisory-fees "Fee preview": the rules of the trade fee preview (F16, F19). One request 300 ms after
 * the last change; the query is keyed by the body, so a late response to an older body never shows.
 */
export function useAdvisoryFeePreview(schedule: AdvisoryPreviewSchedule | null): AdvisoryFeePreviewState {
  const [values, setValues] = useState<DraftValue[]>(() =>
    ["100000", "500000", "1000000"].map((value, index) => ({ key: `value-${index}`, value })),
  );
  const valueSeq = useRef(values.length);
  const ownValueErrors = values.map((item) => valueError(item.value));
  const ready = schedule !== null && ownValueErrors.every((error) => error === undefined);
  const key = ready ? JSON.stringify({ ...schedule, values: values.map((item) => Number(item.value)) }) : "";
  const debouncedKey = useDebouncedValue(key, previewDelayMs);
  const preview = usePreviewAdvisoryFeesQuery(
    debouncedKey ? (JSON.parse(debouncedKey) as AdvisoryFeePreviewBody) : skipToken,
  );
  const serverErrors = preview.isError ? problemErrors(preview.error).fields : {};

  return {
    values,
    setValue: (valueKey, value) =>
      setValues((current) => current.map((item) => (item.key === valueKey ? { ...item, value } : item))),
    addValue: () => {
      const next = `value-${valueSeq.current}`;
      valueSeq.current += 1;
      setValues((current) => (current.length >= maxPreviewValues ? current : [...current, { key: next, value: "" }]));
    },
    removeValue: (valueKey) => setValues((current) => current.filter((item) => item.key !== valueKey)),
    valueErrors: (index) => {
      const own = ownValueErrors[index];
      return own ? [own] : (serverErrors[`values[${index}]`] ?? (index === 0 ? serverErrors.values : undefined));
    },
    incomplete: schedule === null,
    result: key === "" ? undefined : preview.currentData,
    fieldErrors: serverErrors,
  };
}

/** Shows what the preview route returns. The page does no fee arithmetic (FA13). */
export function AdvisoryFeePreviewPanel({
  preview,
  decimalPlaces,
}: {
  preview: AdvisoryFeePreviewState;
  decimalPlaces: number | undefined;
}) {
  const [expanded, setExpanded] = useState<ReadonlySet<number>>(new Set());
  const result = preview.result;
  const money = (value: number) => formatMoney(value, result?.currency ?? "", decimalPlaces);

  function toggle(index: number) {
    setExpanded((current) => {
      const next = new Set(current);
      if (next.has(index)) {
        next.delete(index);
      } else {
        next.add(index);
      }
      return next;
    });
  }

  return (
    <section className="flex flex-col gap-3 rounded-lg border p-4" aria-labelledby="advisory-preview-heading">
      <h2 id="advisory-preview-heading" className="text-base font-medium">
        Fee preview
      </h2>
      <div className="flex flex-col gap-3">
        <div className="grid gap-3 sm:grid-cols-2">
          {preview.values.map((item, index) => {
            const errors = preview.valueErrors(index);
            const id = `advisory-preview-${item.key}`;
            return (
              <Field key={item.key} data-invalid={errors ? true : undefined}>
                <FieldLabel htmlFor={id}>{`Account value ${index + 1}`}</FieldLabel>
                <div className="flex gap-2">
                  <Input
                    id={id}
                    inputMode="decimal"
                    value={item.value}
                    onChange={(event) => preview.setValue(item.key, event.target.value)}
                  />
                  {preview.values.length > 1 ? (
                    <Button
                      type="button"
                      variant="outline"
                      aria-label={`Remove value ${index + 1}`}
                      onClick={() => preview.removeValue(item.key)}
                    >
                      Remove
                    </Button>
                  ) : null}
                </div>
                <FieldError errors={errors?.map((message) => ({ message }))} />
              </Field>
            );
          })}
        </div>
        {preview.values.length < maxPreviewValues ? (
          <Button type="button" variant="outline" className="self-start" onClick={preview.addValue}>
            Add value
          </Button>
        ) : (
          <p className="text-sm text-muted-foreground">You can preview up to 5 values.</p>
        )}
      </div>
      {preview.incomplete ? <Muted>Complete the bands to see a preview.</Muted> : null}
      {!preview.incomplete && result ? (
        <>
          <Table aria-label="Fee preview">
            <TableHeader>
              <TableRow>
                <TableHead numeric>Account value</TableHead>
                <TableHead numeric>Fee of a year</TableHead>
                <TableHead numeric>Rate</TableHead>
                <TableHead numeric>One day</TableHead>
                <TableHead>
                  <span className="sr-only">Bands</span>
                </TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {result.items.map((item, index) => {
                const label = money(item.value);
                const open = expanded.has(index);
                return (
                  <Fragment key={`${index}-${item.value}`}>
                    <TableRow>
                      <TableCell numeric>{label}</TableCell>
                      <TableCell numeric>{money(item.annualFee)}</TableCell>
                      <TableCell numeric>{`${item.effectiveRatePercent}%`}</TableCell>
                      <TableCell numeric>{item.dailyAccrual.toFixed(8)}</TableCell>
                      <TableCell>
                        <Button
                          type="button"
                          variant="ghost"
                          size="sm"
                          aria-expanded={open}
                          aria-label={`${open ? "Hide" : "Show"} bands for ${label}`}
                          onClick={() => toggle(index)}
                        >
                          {open ? "Hide bands" : "Bands"}
                        </Button>
                      </TableCell>
                    </TableRow>
                    {open ? (
                      <TableRow>
                        <TableCell colSpan={5} className="bg-muted/40">
                          <Table aria-label={`Bands for ${label}`}>
                            <TableHeader>
                              <TableRow>
                                <TableHead numeric>From</TableHead>
                                <TableHead numeric>Rate</TableHead>
                                <TableHead numeric>Slice</TableHead>
                                <TableHead numeric>Band fee</TableHead>
                              </TableRow>
                            </TableHeader>
                            <TableBody>
                              {item.bands.map((band) => (
                                <TableRow key={band.from}>
                                  <TableCell numeric>{money(band.from)}</TableCell>
                                  <TableCell numeric>{`${band.ratePercent}%`}</TableCell>
                                  <TableCell numeric>{money(band.slice)}</TableCell>
                                  <TableCell numeric>{money(band.fee)}</TableCell>
                                </TableRow>
                              ))}
                            </TableBody>
                          </Table>
                        </TableCell>
                      </TableRow>
                    ) : null}
                  </Fragment>
                );
              })}
            </TableBody>
          </Table>
          <Muted>A real day is charged on the stored value of the account on that day. This is not a quote.</Muted>
        </>
      ) : null}
    </section>
  );
}
