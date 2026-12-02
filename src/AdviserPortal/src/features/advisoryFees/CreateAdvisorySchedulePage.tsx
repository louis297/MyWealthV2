import { useState } from "react";
import { useNavigate } from "react-router";
import { Page, PageHeading } from "@/components/portal";
import { useCreateAdvisoryScheduleMutation } from "@/features/advisoryFees/advisoryFeesApi";
import { AdvisoryScheduleForm } from "@/features/advisoryFees/AdvisoryScheduleForm";
import {
  advisoryDraftValues,
  type AdvisoryScheduleDraft,
  emptyAdvisoryDraft,
} from "@/features/advisoryFees/advisoryScheduleDraft";
import { type FieldErrors, problemErrors } from "@/features/fees/scheduleDraft";

/** adviser-portal-advisory-fees FA5: `/fees/advisory/new`, a TenantAdmin's. */
export function CreateAdvisorySchedulePage() {
  const navigate = useNavigate();
  const [createSchedule] = useCreateAdvisoryScheduleMutation();
  const [serverErrors, setServerErrors] = useState<FieldErrors>({});
  const [generalErrors, setGeneralErrors] = useState<string[]>([]);

  async function onSubmit(draft: AdvisoryScheduleDraft) {
    setServerErrors({});
    setGeneralErrors([]);
    try {
      // FA5: no tenantId, minimum or cap.
      const created = await createSchedule(advisoryDraftValues(draft)).unwrap();
      void navigate(`/fees/advisory/${created.id}`);
    } catch (error: unknown) {
      const problems = problemErrors(error);
      setServerErrors(problems.fields);
      setGeneralErrors(problems.general);
    }
  }

  return (
    <Page className="max-w-2xl">
      <PageHeading title="New advisory fee schedule" />
      <AdvisoryScheduleForm
        initial={emptyAdvisoryDraft()}
        currencyLocked={false}
        submitLabel="Create schedule"
        serverErrors={serverErrors}
        generalErrors={generalErrors}
        onSubmit={(draft) => void onSubmit(draft)}
      />
    </Page>
  );
}
