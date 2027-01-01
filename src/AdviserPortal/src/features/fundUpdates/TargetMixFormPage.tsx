import { type FormEvent, useState } from "react";
import { Link, Navigate, useNavigate, useParams } from "react-router";
import { FormActions, Messages, Muted, Section, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { FieldMessages, isConflict, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import {
  type TargetMix,
  type TargetMixBody,
  useAddTargetMixMutation,
  useChangeTargetMixMutation,
  useGetTargetMixesQuery,
  useGetTargetMixQuery,
} from "@/features/fundUpdates/fundUpdatesApi";
import { useFundUpdatesPage } from "@/features/fundUpdates/FundUpdatesPage";
import { mixOfToday } from "@/features/fundUpdates/fundUpdateText";
import { linesOf, type MixLine, rowsOf, sumText } from "@/features/fundUpdates/targetMixDraft";
import { FundDialog } from "@/features/managedFunds/FundDialog";
import { FormPart } from "@/features/managedFunds/formParts";
import type { TargetMixRow } from "@/features/managedFunds/managedFundsApi";
import { assetCategoryLabel } from "@/features/portfolios/assetCategories";
import { problemCode } from "@/shared/api/problem";
import { addDays, utcDate } from "@/shared/time/days";
import { cn } from "cn";

const columns = [["target", "Target %"], ["min", "Lowest %"], ["max", "Highest %"]] as const;

function Lines({ lines, onChange }: { lines: MixLine[]; onChange: (lines: MixLine[]) => void }) {
  return (
    <Table aria-label="Asset categories" className="max-sm:[&_:is(td,th)]:px-1.5 max-sm:[&_th]:whitespace-normal">
      <TableHeader>
        <TableRow>
          <TableHead>Asset category</TableHead>
          {columns.map(([column, name]) => <TableHead key={column}>{name}</TableHead>)}
        </TableRow>
      </TableHeader>
      <TableBody>
        {lines.map((line) => {
          const label = assetCategoryLabel(line.category);
          return (
            <TableRow key={line.category}>
              <TableCell className="min-w-24 whitespace-normal">{label}</TableCell>
              {columns.map(([column, name]) => (
                <TableCell key={column}>
                  <Input
                    aria-label={`${label}: ${name}`} className="min-w-14" inputMode="numeric" value={line[column]}
                    onChange={(event) =>
                      onChange(lines.map((item) => (item.category === line.category ? { ...item, [column]: event.target.value } : item)))}
                  />
                </TableCell>
              ))}
            </TableRow>
          );
        })}
      </TableBody>
    </Table>
  );
}

/** The fields of a mix. `first` is the first mix of the fund, which has no day and is asked about once before it is sent. */
function MixForm({
  first,
  from,
  rows,
  send,
}: {
  first: boolean;
  from: string;
  rows: TargetMixRow[];
  send: (body: TargetMixBody) => Promise<void>;
}) {
  const { fund, base } = useFundUpdatesPage();
  const [effectiveFrom, setEffectiveFrom] = useState(from);
  const [lines, setLines] = useState(() => linesOf(rows));
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [busy, setBusy] = useState(false);
  const [asking, setAsking] = useState<TargetMixBody | null>(null);

  async function onSend(body: TargetMixBody) {
    setBusy(true);
    try {
      await send(body);
    } catch (error: unknown) {
      setProblems(problemsOf(error, ["EffectiveFrom", "Rows"]));
    }
    setBusy(false);
  }

  function onSubmit(event: FormEvent) {
    event.preventDefault();
    const asked = rowsOf(lines);
    if ("refused" in asked) {
      setProblems({ fields: { Rows: [asked.refused] }, general: [] });
      return;
    }
    setProblems(noProblems);
    if (first) {
      setAsking({ rows: asked.rows });
    } else {
      void onSend({ effectiveFrom: effectiveFrom || null, rows: asked.rows });
    }
  }

  return (
    <Card>
      <CardContent>
        <form className="flex flex-col gap-4" onSubmit={onSubmit} noValidate>
          {first ? (
            <FormPart messages={problems.fields.EffectiveFrom}>
              <p className="text-sm">
                {`The first target mix holds from the fund's first day, ${fund.startDate}, also for the quarter ends that have passed. It is in effect at once and cannot be changed or removed afterwards.`}
              </p>
            </FormPart>
          ) : (
            <FormPart messages={problems.fields.EffectiveFrom} hints={["A day after today."]}>
              <TextField
                id="mix-from" width="short" type="date" label="From" min={addDays(utcDate(), 1)} value={effectiveFrom}
                onChange={(event) => setEffectiveFrom(event.target.value)}
              />
            </FormPart>
          )}
          <div className="flex max-w-2xl flex-col gap-2">
            <FieldMessages messages={problems.fields.Rows} />
            <Lines lines={lines} onChange={setLines} />
            <p className="text-sm font-medium tabular-nums">{`Sum of the targets: ${sumText(lines)}`}</p>
          </div>
          <Muted>
            A mix takes effect on its day and cannot be changed from then on. A range is a limit of the fund as your firm states it; a mix
            with ranges is checked each day from the day it takes effect. A Fund Update prints the lines with a target above 0, and no
            range. None of these values is a rule of law: set them to your firm&apos;s governing document.
          </Muted>
          <Messages messages={problems.general} />
          <FormActions>
            <Button type="submit" disabled={busy}>Save</Button>
            <Link to={`${base}/target-mix`} className={cn(buttonVariants({ variant: "outline" }))}>Cancel</Link>
          </FormActions>
        </form>
        {asking ? (
          <FundDialog
            title="State this as the target mix from the fund's first day?"
            sentences={["It cannot be changed or removed afterwards."]}
            action="State the target mix"
            // A refusal is shown in the form, at what it is about.
            send={() => onSend(asking)}
            onClose={() => setAsking(null)}
          />
        ) : null}
      </CardContent>
    </Card>
  );
}

/** A later mix starts with the values of the mix of today. */
function NewMix() {
  const { fund, base } = useFundUpdatesPage();
  const navigate = useNavigate();
  const { data, isError, refetch } = useGetTargetMixesQuery(fund.id, { refetchOnMountOrArgChange: true });
  const [add] = useAddTargetMixMutation();

  async function send(body: TargetMixBody) {
    try {
      await add({ fundId: fund.id, body }).unwrap();
    } catch (error: unknown) {
      // Another person may have stated the first mix since the mixes were read: this one then needs a day.
      void refetch();
      throw error;
    }
    void navigate(`${base}/target-mix`);
  }

  if (!data) {
    return <Muted>{isError ? "The target mixes could not be read." : "Loading…"}</Muted>;
  }
  const first = data.items.length === 0;
  return (
    <Section title={first ? "State the target mix" : "New target mix from a day"}>
      <MixForm first={first} from="" rows={mixOfToday(data.items)?.rows ?? []} send={send} />
    </Section>
  );
}

function EditMix({ mixId }: { mixId: string }) {
  const { fund, base } = useFundUpdatesPage();
  const navigate = useNavigate();
  const { data: mix, isError, refetch } = useGetTargetMixQuery({ fundId: fund.id, mixId }, { refetchOnMountOrArgChange: true });
  const [change] = useChangeTargetMixMutation();
  const [changed, setChanged] = useState(false);
  const tab = `${base}/target-mix`;

  async function send({ rowVersion }: TargetMix, body: TargetMixBody) {
    setChanged(false);
    try {
      await change({ fundId: fund.id, mixId, body: { ...body, rowVersion } }).unwrap();
      void navigate(tab);
    } catch (error: unknown) {
      if (problemCode(error) === "target_investment_mix_in_effect") {
        void navigate(tab, { state: { message: problemsOf(error).general[0] } });
        return;
      }
      if (!isConflict(error)) {
        throw error;
      }
      setChanged(true);
      void refetch();
    }
  }

  if (!mix) {
    return <Muted>{isError ? "This mix could not be read." : "Loading…"}</Muted>;
  }
  if (mix.state !== "Pending") {
    return <Navigate to={tab} replace />;
  }
  return (
    <Section title={`Edit the target mix from ${mix.effectiveFrom}`}>
      <Messages messages={changed ? ["Another person changed this mix. It is below as it is now."] : []} />
      <MixForm key={mix.rowVersion} first={false} from={mix.effectiveFrom ?? ""} rows={mix.rows} send={(body) => send(mix, body)} />
    </Section>
  );
}

/** adviser-portal-fund-update "The form of a mix" (UP30 to UP32): a new mix, or one that is not in effect yet. */
export function TargetMixFormPage() {
  const { mixId } = useParams();
  const { fund, base } = useFundUpdatesPage();
  if (fund.status !== "Open") {
    return <Navigate to={`${base}/target-mix`} replace />;
  }
  return mixId ? <EditMix mixId={mixId} /> : <NewMix />;
}
