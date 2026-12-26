import { type FormEvent, useState } from "react";
import { Link, Navigate, useNavigate, useParams } from "react-router";
import { FormActions, Messages, Muted, Section, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { text } from "@/features/dueDiligence/formFields";
import { isConflict, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import {
  type ManagementFeeRate,
  type RateBody,
  useAddManagementFeeRateMutation,
  useChangeManagementFeeRateMutation,
  useGetManagementFeeRateQuery,
} from "@/features/fundCharges/fundChargesApi";
import { FormPart, numberOf } from "@/features/managedFunds/formParts";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import { problemCode } from "@/shared/api/problem";
import { cn } from "cn";

function RateForm({ rate, send }: { rate?: ManagementFeeRate; send: (body: RateBody) => Promise<void> }) {
  const { base } = useFundPage();
  const [from, setFrom] = useState(rate?.effectiveFrom ?? "");
  const [percent, setPercent] = useState(rate ? String(rate.ratePercent) : "");
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [busy, setBusy] = useState(false);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setProblems(noProblems);
    setBusy(true);
    try {
      await send({ effectiveFrom: text(from), ratePercent: numberOf(percent) });
    } catch (error: unknown) {
      setProblems(problemsOf(error, ["EffectiveFrom", "RatePercent"]));
    }
    setBusy(false);
  }

  return (
    <Card>
      <CardContent>
        <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
          <FormPart messages={problems.fields.EffectiveFrom} hints={["A day after today."]}>
            <TextField id="rate-from" width="short" type="date" label="From" value={from} onChange={(event) => setFrom(event.target.value)} />
          </FormPart>
          <FormPart messages={problems.fields.RatePercent} hints={["From 0 to 100, with at most 4 decimals."]}>
            <TextField
              id="rate-percent" width="short" label="Rate (% a year)" inputMode="decimal" value={percent}
              onChange={(event) => setPercent(event.target.value)}
            />
          </FormPart>
          <Muted>A rate takes effect on its day and cannot be changed from then on. To stop charging, add a rate of 0.</Muted>
          <Messages messages={problems.general} />
          <FormActions>
            <Button type="submit" disabled={busy}>Save</Button>
            <Link to={`${base}/charges`} className={cn(buttonVariants({ variant: "outline" }))}>Cancel</Link>
          </FormActions>
        </form>
      </CardContent>
    </Card>
  );
}

function NewRate() {
  const { fund, base } = useFundPage();
  const navigate = useNavigate();
  const [add] = useAddManagementFeeRateMutation();

  async function send(body: RateBody) {
    await add({ fundId: fund.id, body }).unwrap();
    void navigate(`${base}/charges`);
  }

  return (
    <Section title="New rate from a day">
      <RateForm send={send} />
    </Section>
  );
}

function EditRate({ rateId }: { rateId: string }) {
  const { fund, base } = useFundPage();
  const navigate = useNavigate();
  const { data: rate, isError, refetch } = useGetManagementFeeRateQuery({ fundId: fund.id, rateId });
  const [change] = useChangeManagementFeeRateMutation();
  // Why the last save was refused: the rate took effect, or another person changed it. It stands over the rate as read again.
  const [refused, setRefused] = useState<string[]>([]);

  async function send(current: ManagementFeeRate, body: RateBody) {
    setRefused([]);
    try {
      await change({ fundId: fund.id, rateId, body: { ...body, rowVersion: current.rowVersion } }).unwrap();
      void navigate(`${base}/charges`);
    } catch (error: unknown) {
      const inEffect = problemCode(error) === "management_fee_rate_in_effect";
      if (!inEffect && !isConflict(error)) {
        throw error;
      }
      setRefused(inEffect ? problemsOf(error).general : ["Another person changed this rate. It is below as it is now."]);
      void refetch();
    }
  }

  if (!rate) {
    return <Muted>{isError ? "This rate could not be read." : "Loading…"}</Muted>;
  }
  if (rate.state !== "Pending" && refused.length === 0) {
    return <Navigate to={`${base}/charges`} replace />;
  }
  return (
    <Section title={`Edit the rate from ${rate.effectiveFrom}`}>
      <Messages messages={refused} />
      <RateForm key={rate.rowVersion} rate={rate} send={(body) => send(rate, body)} />
    </Section>
  );
}

/** adviser-portal-fund-charges: the form of a rate, new or not yet in effect (FC4). */
export function ManagementFeeRateFormPage() {
  const { rateId } = useParams();
  const { base, mayChange } = useFundPage();
  if (!mayChange) {
    return <Navigate to={`${base}/charges`} replace />;
  }
  return rateId ? <EditRate rateId={rateId} /> : <NewRate />;
}
