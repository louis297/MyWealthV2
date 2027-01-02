import { type FormEvent, useState } from "react";
import { Link, Navigate, useNavigate, useParams } from "react-router";
import { FormActions, Messages, Muted, Section, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { isConflict, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { FormPart } from "@/features/managedFunds/formParts";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import {
  type PricingSettings,
  type PricingTerms,
  useAddPricingSettingsMutation,
  useChangePricingSettingsMutation,
  useGetPricingSettingsQuery,
  useGetPricingSettingsRowQuery,
} from "@/features/managedFunds/managedFundsApi";
import { PricingTermsFields, startingTerms, termsDraft, termsFieldNames, termsOf, termsProblems } from "@/features/managedFunds/PricingTermsFields";
import { problemCode } from "@/shared/api/problem";
import { cn } from "cn";

type Body = PricingTerms & { effectiveFrom: string };

function SettingsForm({ from, terms, send }: { from: string; terms: PricingTerms; send: (body: Body) => Promise<void> }) {
  const { fund, base } = useFundPage();
  const [effectiveFrom, setEffectiveFrom] = useState(from);
  const [draft, setDraft] = useState(() => termsDraft(terms));
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [busy, setBusy] = useState(false);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const refused = termsProblems(draft);
    setProblems({ fields: refused, general: [] });
    if (Object.keys(refused).length > 0) {
      return;
    }
    setBusy(true);
    try {
      await send({ effectiveFrom, ...termsOf(draft) });
    } catch (error: unknown) {
      setProblems(problemsOf(error, ["EffectiveFrom", ...termsFieldNames]));
    }
    setBusy(false);
  }

  return (
    <Card>
      <CardContent>
        <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
          <FormPart messages={problems.fields.EffectiveFrom} hints={["A day after today."]}>
            <TextField
              id="settings-from" width="short" type="date" label="From" value={effectiveFrom}
              onChange={(event) => setEffectiveFrom(event.target.value)}
            />
          </FormPart>
          <PricingTermsFields draft={draft} onChange={setDraft} currency={fund.baseCurrency} fields={problems.fields} />
          <Muted>
            A row takes effect on its day and cannot be changed from then on. A change is made by a new row from a later day. None of
            these values is a rule of law: set them to your firm's governing document.
          </Muted>
          <Messages messages={problems.general} />
          <FormActions>
            <Button type="submit" disabled={busy}>Save</Button>
            <Link to={`${base}/settings`} className={cn(buttonVariants({ variant: "outline" }))}>Cancel</Link>
          </FormActions>
        </form>
      </CardContent>
    </Card>
  );
}

/** A new row starts with the values of the row in effect today: the last one that is in effect. */
function NewSettings() {
  const { fund, base } = useFundPage();
  const navigate = useNavigate();
  const { data, isError } = useGetPricingSettingsQuery(fund.id);
  const [add] = useAddPricingSettingsMutation();

  async function send(body: Body) {
    await add({ fundId: fund.id, body }).unwrap();
    void navigate(`${base}/settings`);
  }

  return (
    <Section title="New settings from a day">
      {data ? (
        <SettingsForm from="" terms={data.items.filter((row) => row.state === "InEffect").at(-1) ?? startingTerms} send={send} />
      ) : (
        <Muted>{isError ? "The settings could not be read." : "Loading…"}</Muted>
      )}
    </Section>
  );
}

function EditSettings({ settingsId }: { settingsId: string }) {
  const { fund, base } = useFundPage();
  const navigate = useNavigate();
  const { data: row, isError, refetch } = useGetPricingSettingsRowQuery({ fundId: fund.id, settingsId });
  const [change] = useChangePricingSettingsMutation();
  // Why the last save was refused: the row took effect, or another person changed it. It stands over the row as read again.
  const [refused, setRefused] = useState<string[]>([]);

  async function send(current: PricingSettings, body: Body) {
    setRefused([]);
    try {
      await change({ fundId: fund.id, settingsId, body: { ...body, rowVersion: current.rowVersion } }).unwrap();
      void navigate(`${base}/settings`);
    } catch (error: unknown) {
      const inEffect = problemCode(error) === "unit_pricing_settings_in_effect";
      if (!inEffect && !isConflict(error)) {
        throw error;
      }
      setRefused(inEffect ? problemsOf(error).general : ["Another person changed these settings. They are below as they are now."]);
      void refetch();
    }
  }

  if (!row) {
    return <Muted>{isError ? "These settings could not be read." : "Loading…"}</Muted>;
  }
  if (row.state !== "Pending" && refused.length === 0) {
    return <Navigate to={`${base}/settings`} replace />;
  }
  return (
    <Section title={`Edit the settings from ${row.effectiveFrom}`}>
      <Messages messages={refused} />
      <SettingsForm key={row.rowVersion} from={row.effectiveFrom ?? ""} terms={row} send={(body) => send(row, body)} />
    </Section>
  );
}

/** adviser-portal-managed-funds "Settings": the form of a row, new or not yet in effect (FU29). */
export function PricingSettingsFormPage() {
  const { settingsId } = useParams();
  const { fund, base } = useFundPage();
  if (!fund.unit || fund.status !== "Open") {
    return <Navigate to={`${base}/settings`} replace />;
  }
  return settingsId ? <EditSettings settingsId={settingsId} /> : <NewSettings />;
}
