import { useState } from "react";
import { Link, useNavigate, useParams } from "react-router";
import { Muted, Page, PageHeading, recordLinkClass } from "@/components/portal";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import {
  type AdvisoryFeeSchedule,
  useGetAdvisoryScheduleQuery,
  useUpdateAdvisoryScheduleMutation,
} from "@/features/advisoryFees/advisoryFeesApi";
import { advisoryInEffectMessage, staleScheduleMessage } from "@/features/advisoryFees/advisoryFeeText";
import { AdvisoryScheduleForm } from "@/features/advisoryFees/AdvisoryScheduleForm";
import { advisoryDraftValues, type AdvisoryScheduleDraft } from "@/features/advisoryFees/advisoryScheduleDraft";
import { type FieldErrors, problemErrors } from "@/features/fees/scheduleDraft";
import { advisoryFeeScheduleInEffect, problemCode, staleRowVersion } from "@/shared/api/problem";
import { isNotFound } from "@/features/advisoryFees/problems";

function draftFrom(row: AdvisoryFeeSchedule): AdvisoryScheduleDraft {
  return {
    currency: row.currency,
    effectiveFrom: row.effectiveFrom,
    bands: row.bands.map((band, index) => ({
      key: `band-${index}`,
      from: String(band.from),
      ratePercent: String(band.ratePercent),
    })),
  };
}

/** adviser-portal-advisory-fees FA8, FA9: `/fees/advisory/:id/edit`, a TenantAdmin's. */
export function EditAdvisorySchedulePage() {
  const { id } = useParams();
  const navigate = useNavigate();
  const schedule = useGetAdvisoryScheduleQuery(id ?? "", { skip: !id });
  const [updateSchedule] = useUpdateAdvisoryScheduleMutation();
  const [stale, setStale] = useState(false);
  const [refused, setRefused] = useState(false);
  const [serverErrors, setServerErrors] = useState<FieldErrors>({});
  const [generalErrors, setGeneralErrors] = useState<string[]>([]);
  const data = schedule.data;

  async function onSubmit(draft: AdvisoryScheduleDraft) {
    if (!data || stale) {
      return;
    }
    setServerErrors({});
    setGeneralErrors([]);
    // FA8: no currency (immutable); the loaded rowVersion.
    const { currency: _immutable, ...values } = advisoryDraftValues(draft);
    try {
      await updateSchedule({ id: data.id, body: { ...values, rowVersion: data.rowVersion } }).unwrap();
      void navigate(`/fees/advisory/${data.id}`);
    } catch (error: unknown) {
      // FA9: branch on the code, not on 409 alone.
      const code = problemCode(error);
      if (code === staleRowVersion) {
        setStale(true);
        return;
      }
      if (code === advisoryFeeScheduleInEffect) {
        setRefused(true);
        void schedule.refetch();
        return;
      }
      const problems = problemErrors(error);
      setServerErrors(problems.fields);
      setGeneralErrors(problems.general);
    }
  }

  async function onReload() {
    await schedule.refetch();
    setStale(false);
    setServerErrors({});
    setGeneralErrors([]);
  }

  if (isNotFound(schedule.error)) {
    return <Muted>Not found</Muted>;
  }

  if (!data) {
    return <Muted>Loading…</Muted>;
  }

  return (
    <Page className="max-w-2xl">
      <PageHeading title="Edit advisory fee schedule" />
      {data.inEffect || refused ? (
        <Alert>
          <AlertDescription>
            {advisoryInEffectMessage}{" "}
            <Link to={`/fees/advisory/${data.id}`} className={recordLinkClass}>
              Back to the schedule
            </Link>
          </AlertDescription>
        </Alert>
      ) : (
        <>
          {stale ? (
            <Alert>
              <AlertDescription className="flex flex-wrap items-center gap-3">
                {staleScheduleMessage}
                <Button type="button" variant="outline" size="sm" onClick={() => void onReload()}>
                  Reload
                </Button>
              </AlertDescription>
            </Alert>
          ) : null}
          <AdvisoryScheduleForm
            key={data.rowVersion}
            initial={draftFrom(data)}
            currencyLocked
            submitLabel="Save schedule"
            serverErrors={serverErrors}
            generalErrors={generalErrors}
            submitDisabled={stale}
            onSubmit={(draft) => void onSubmit(draft)}
          />
        </>
      )}
    </Page>
  );
}
