import { useId, useState } from "react";
import { Link, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { ConflictNotice, DetailGrid, DetailItem, Muted, Page, PageHeading, Section, StatusBadge, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Textarea } from "@/components/ui/textarea";
import { FieldMessages, isConflict, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { useEndRelianceArrangementMutation, useGetRelianceArrangementQuery, type RelianceArrangement } from "@/features/reliance/relianceApi";
import { arrangementStatus, basisLabel, directionLabel, inUseLines, namesNoCustomer } from "@/features/reliance/relianceLabels";
import { holdsCompliancePermissions } from "@/features/session/roles";
import { formatInstant } from "@/shared/time/instant";
import { cn } from "cn";

/** adviser-portal-due-diligence-reliance "One arrangement": over the buttons of the dialog of an end (R10, R21). */
export const endIsFinal = "An end is not undone. No new verification names this arrangement and no file is made for it. What was recorded before stays as it is.";
export const endMakesDue = "An approved record that rests on it, and whose verification records never came, becomes due for review at the next check.";

/**
 * "End the arrangement": a day and a note, both required. A 409 shows the conflict notice and reads the arrangement
 * again; nothing is sent again.
 */
function EndDialog({ arrangement, onClose, onConflict }: { arrangement: RelianceArrangement; onClose: () => void; onConflict: () => void }) {
  const id = useId();
  const [end, ending] = useEndRelianceArrangementMutation();
  const [endedOn, setEndedOn] = useState("");
  const [note, setNote] = useState("");
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [conflict, setConflict] = useState(false);

  async function send() {
    setProblems(noProblems);
    setConflict(false);
    try {
      await end({ id: arrangement.id, body: { endedOn, note: note.trim(), rowVersion: arrangement.rowVersion } }).unwrap();
      onClose();
    } catch (error: unknown) {
      if (isConflict(error)) {
        setConflict(true);
        onConflict();
      } else {
        setProblems(problemsOf(error, ["EndedOn", "Note"]));
      }
    }
  }

  return (
    <Dialog open onOpenChange={(next) => (next ? undefined : onClose())}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>End the arrangement</DialogTitle>
          <DialogDescription>{arrangement.firmName}</DialogDescription>
        </DialogHeader>
        {conflict ? <ConflictNotice /> : null}
        <FieldMessages messages={problems.general} />
        <div className="flex flex-col gap-1">
          <TextField id={`${id}-on`} width="short" type="date" label="Ended on" value={endedOn} onChange={(event) => setEndedOn(event.target.value)} />
          <FieldMessages messages={problems.fields.EndedOn} />
        </div>
        <div className="flex flex-col gap-2">
          <label htmlFor={`${id}-note`} className="text-sm font-medium">
            Note
          </label>
          <p className="text-xs text-muted-foreground">Why the arrangement ended.</p>
          <Textarea id={`${id}-note`} value={note} maxLength={1000} onChange={(event) => setNote(event.target.value)} />
          <FieldMessages messages={problems.fields.Note} />
        </div>
        <div className="flex flex-col gap-1 text-sm">
          <p>{endIsFinal}</p>
          {arrangement.direction === "Inward" ? <p>{endMakesDue}</p> : null}
        </div>
        <DialogFooter>
          <Button variant="outline" onClick={onClose} disabled={ending.isLoading}>
            Cancel
          </Button>
          <Button onClick={() => void send()} disabled={ending.isLoading || conflict}>
            End the arrangement
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

/** The actions of an arrangement in force, for a holder of the compliance permissions. */
function Actions({ arrangement, onConflict }: { arrangement: RelianceArrangement; onConflict: () => void }) {
  const [ending, setEnding] = useState(false);
  return (
    <>
      <div className="flex flex-wrap items-center gap-2">
        <Link to={`/reliance-arrangements/${arrangement.id}/edit`} className={cn(buttonVariants({ variant: "outline", size: "sm" }))}>
          Edit
        </Link>
        <Button type="button" variant="outline" size="sm" onClick={() => setEnding(true)}>
          End the arrangement
        </Button>
      </div>
      {ending ? <EndDialog arrangement={arrangement} onClose={() => setEnding(false)} onConflict={onConflict} /> : null}
    </>
  );
}

/**
 * adviser-portal-due-diligence-reliance "One arrangement": its fields, what it is in use for, its end, and for a
 * holder of the compliance permissions "Edit" and "End the arrangement" while it is in force.
 */
export function RelianceArrangementPage() {
  const { id = "" } = useParams();
  const holder = useAppSelector((state) => holdsCompliancePermissions(state.session.currentUser));
  const read = useGetRelianceArrangementQuery(id, { skip: !id, refetchOnMountOrArgChange: true });
  if (read.isError) {
    return <Muted>Not found</Muted>;
  }
  if (!read.data) {
    return <Muted>Loading…</Muted>;
  }
  const data = read.data;
  const word = arrangementStatus(data.status);
  return (
    <Page>
      <PageHeading
        title={data.firmName}
        description={<StatusBadge status={word.word} tone={word.tone} />}
        actions={holder && data.status === "InForce" ? <Actions arrangement={data} onConflict={() => void read.refetch()} /> : null}
      />
      <Section title="The arrangement">
        <Card>
          <CardContent className="flex flex-col gap-4">
            <DetailGrid>
              <DetailItem label="Country">{data.countryName}</DetailItem>
              <DetailItem label="Registration">{data.registration ?? "None"}</DetailItem>
              <DetailItem label="Direction">{directionLabel(data.direction)}</DetailItem>
              <DetailItem label="Basis">{basisLabel(data.basis)}</DetailItem>
              <DetailItem label="Agreed on">{data.agreedOn}</DetailItem>
            </DetailGrid>
            {data.note ? <p className="text-sm whitespace-pre-line break-words">{data.note}</p> : null}
            <p className="text-sm text-muted-foreground">{`Recorded by ${data.createdBy.name} on ${formatInstant(data.createdAt)}`}</p>
          </CardContent>
        </Card>
      </Section>
      <Section title="In use">
        <Card>
          <CardContent className="flex flex-col gap-1 text-sm">
            {inUseLines(data).map((line) => (
              <p key={line}>{line}</p>
            ))}
            <p className="text-muted-foreground">{namesNoCustomer}</p>
          </CardContent>
        </Card>
      </Section>
      {data.ended ? (
        <Section title="The end">
          <Card>
            <CardContent className="flex flex-col gap-1 text-sm">
              <p className="font-medium">{`Ended on ${data.ended.on}`}</p>
              <p>{`by ${data.ended.by.name} on ${formatInstant(data.ended.at)}`}</p>
              <p className="whitespace-pre-line break-words">{data.ended.note}</p>
            </CardContent>
          </Card>
        </Section>
      ) : null}
    </Page>
  );
}
