import { type FormEvent, useState } from "react";
import { Link, useParams } from "react-router";
import { ConflictNotice, FormActions, Messages, Muted, Page, PageHeading, recordLinkClass, Section, StatusBadge, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Field, FieldLabel } from "@/components/ui/field";
import { Textarea } from "@/components/ui/textarea";
import { localDay } from "@/features/dueDiligence/dueDiligenceLabels";
import { dueDiligenceRoute } from "@/features/dueDiligence/dueDiligenceParts";
import { FieldMessages, isConflict, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import {
  useDecideSuspicionRecordMutation,
  useGetMonitoringAlertsQuery,
  useGetSuspicionRecordQuery,
  type SuspicionRecord,
} from "@/features/monitoring/monitoringApi";
import { recordStatus, ruleLabel } from "@/features/monitoring/monitoringLabels";
import { decisionLine, ownNote } from "@/features/monitoring/SuspicionRecordsPage";
import { formatInstant } from "@/shared/time/instant";

/** The alerts a record names, each as a link to its page, named by its rule and its day. */
function NamedAlerts({ record }: { record: SuspicionRecord }) {
  const alerts = useGetMonitoringAlertsQuery({ customerId: record.customer.id, pageSize: 100 }, { skip: record.alerts.length === 0 });
  if (record.alerts.length === 0) {
    return <p>It names no alert.</p>;
  }
  return (
    <ul className="flex flex-col gap-1">
      {record.alerts.map((id) => {
        const alert = alerts.data?.items.find((item) => item.id === id);
        return (
          <li key={id}>
            <Link to={`/monitoring-alerts/${id}`} className={recordLinkClass}>
              {alert ? `${ruleLabel(alert.rule)}, raised ${localDay(alert.raisedAt)}` : "An alert"}
            </Link>
          </li>
        );
      })}
    </ul>
  );
}

/**
 * adviser-portal-account-monitoring "Decide": one person decides, `Reported` with the day and the reference the firm
 * types in, or `NotReported` with a note. Nothing is preselected (point 8). A 409 reads the record again.
 */
function DecideCard({ record, onConflict }: { record: SuspicionRecord; onConflict: () => void }) {
  const [decide, deciding] = useDecideSuspicionRecordMutation();
  const [decision, setDecision] = useState("");
  const [reportedOn, setReportedOn] = useState("");
  const [reference, setReference] = useState("");
  const [note, setNote] = useState("");
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [conflict, setConflict] = useState(false);
  const reported = decision === "Reported";

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setProblems(noProblems);
    setConflict(false);
    try {
      await decide({
        id: record.id,
        body: {
          decision,
          reportedOn: reported ? reportedOn || null : null,
          reference: reported ? reference.trim() || null : null,
          note: note.trim() || null,
          rowVersion: record.rowVersion,
        },
      }).unwrap();
    } catch (error: unknown) {
      if (isConflict(error)) {
        setConflict(true);
        onConflict();
      } else {
        setProblems(problemsOf(error, ["Decision", "ReportedOn", "Reference", "Note"]));
      }
    }
  }

  const fields = problems.fields;
  return (
    <Section title="Decide">
      <Card>
        <CardContent>
          <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
            {conflict ? <ConflictNotice /> : null}
            <Messages messages={problems.general} />
            <fieldset className="flex flex-col gap-2">
              <legend className="mb-2 text-sm font-medium">Decision</legend>
              {[
                { value: "Reported", label: "Reported" },
                { value: "NotReported", label: "Not reported" },
              ].map((item) => (
                <div key={item.value} className="flex items-center gap-2 text-sm">
                  <input
                    id={`suspicion-decision-${item.value}`}
                    type="radio"
                    name="suspicion-decision"
                    className="size-4 accent-primary"
                    checked={decision === item.value}
                    onChange={() => setDecision(item.value)}
                  />
                  <label htmlFor={`suspicion-decision-${item.value}`}>{item.label}</label>
                </div>
              ))}
              <FieldMessages messages={fields.Decision} />
            </fieldset>
            {reported ? (
              <>
                <TextField id="suspicion-reported-on" width="short" type="date" label="Reported on" value={reportedOn} onChange={(event) => setReportedOn(event.target.value)} />
                <FieldMessages messages={fields.ReportedOn} />
                <TextField id="suspicion-reference" width="long" label="Reference" maxLength={100} value={reference} onChange={(event) => setReference(event.target.value)} />
                <p className="text-xs text-muted-foreground">The reference the receiver of the report gave.</p>
                <FieldMessages messages={fields.Reference} />
              </>
            ) : null}
            {decision ? (
              <Field width="full">
                <FieldLabel htmlFor="suspicion-note">{reported ? "Note" : "Note (required)"}</FieldLabel>
                <Textarea id="suspicion-note" value={note} maxLength={4000} onChange={(event) => setNote(event.target.value)} />
                <FieldMessages messages={fields.Note} />
              </Field>
            ) : null}
            <p className="text-xs text-muted-foreground">The platform sends no report and holds no copy of one. "Reported" records what you type here.</p>
            <FormActions>
              <Button type="submit" disabled={deciding.isLoading || !decision}>
                Decide
              </Button>
            </FormActions>
          </form>
        </CardContent>
      </Card>
    </Section>
  );
}

/**
 * adviser-portal-account-monitoring "One record": the record, its decision or the card that decides it. No count of
 * days since `formedOn` and no day by which anything is due (R26, point 11).
 */
export function SuspicionRecordPage() {
  const { id = "" } = useParams();
  const record = useGetSuspicionRecordQuery(id, { skip: !id, refetchOnMountOrArgChange: true });
  if (record.isError) {
    return <Muted>Not found</Muted>;
  }
  if (!record.data) {
    return <Muted>Loading…</Muted>;
  }
  const data = record.data;
  const word = recordStatus(data.status);
  return (
    <Page>
      <PageHeading title="Suspicion record" description={<StatusBadge status={word.word} tone={word.tone} />} />
      <Muted>{ownNote}</Muted>
      <Section title="The record">
        <Card>
          <CardContent className="flex flex-col gap-3 text-sm">
            <p>
              <Link to={dueDiligenceRoute(data.customer.id)} className={recordLinkClass}>
                {data.customer.name}
              </Link>
            </p>
            <p>{`Formed on ${data.formedOn}`}</p>
            <p className="whitespace-pre-line break-words">{data.grounds}</p>
            <NamedAlerts record={data} />
            <p className="text-muted-foreground">{`Opened by ${data.openedBy.name} on ${formatInstant(data.openedAt)}`}</p>
          </CardContent>
        </Card>
      </Section>
      {data.decision ? (
        <Section title="The decision">
          <Card>
            <CardContent className="flex flex-col gap-2 text-sm">
              <p className="font-medium">{decisionLine(data.decision)}</p>
              <p>{`by ${data.decision.by.name} on ${formatInstant(data.decision.at)}`}</p>
              {data.decision.note ? <p className="whitespace-pre-line break-words">{data.decision.note}</p> : null}
              <p className="text-muted-foreground">A decided record is never changed. A further report, or a suspicion that comes back, is a new record.</p>
            </CardContent>
          </Card>
        </Section>
      ) : (
        <DecideCard key={data.rowVersion} record={data} onConflict={() => void record.refetch()} />
      )}
    </Page>
  );
}
