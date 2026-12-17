import { useId, useState } from "react";
import { Link } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Muted, recordLinkClass, Section, StatusBadge, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { Textarea } from "@/components/ui/textarea";
import { useGetAccountsQuery } from "@/features/accounts/accountsApi";
import { useGetCustomerQuery } from "@/features/customers/customersApi";
import { relationshipEndedLine } from "@/features/dueDiligence/dueDiligenceLabels";
import { FieldMessages, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import {
  useGetRelationshipEndsQuery,
  useRecordRelationshipEndMutation,
  useWithdrawRelationshipEndMutation,
  type RelationshipEnd,
} from "@/features/dueDiligence/relationshipApi";
import { readsWholeFirm, roles } from "@/features/session/roles";
import { Pager } from "@/shared/components/Pager";
import { formatInstant } from "@/shared/time/instant";

/** A note of a dialog, required, at most 1,000 characters. */
function NoteField({ id, value, onChange, hint, messages }: { id: string; value: string; onChange: (value: string) => void; hint?: string; messages?: string[] }) {
  return (
    <div className="flex flex-col gap-2">
      <label htmlFor={id} className="text-sm font-medium">
        Note
      </label>
      {hint ? <p className="text-xs text-muted-foreground">{hint}</p> : null}
      <Textarea id={id} value={value} maxLength={1000} onChange={(event) => onChange(event.target.value)} />
      <FieldMessages messages={messages} />
    </div>
  );
}

/**
 * "Record the end of the relationship": it reads first whether an account is open (point 2); with one, the sentence
 * takes the place of the fields. The server still decides.
 */
function RecordEndDialog({ customerId, onClose }: { customerId: string; onClose: () => void }) {
  const id = useId();
  const open = useGetAccountsQuery({ customerId, status: "Open", pageSize: 1 }, { refetchOnMountOrArgChange: true });
  const [record, recording] = useRecordRelationshipEndMutation();
  const [endedOn, setEndedOn] = useState("");
  const [note, setNote] = useState("");
  const [problems, setProblems] = useState<Problems>(noProblems);
  const hasOpen = (open.data?.totalCount ?? 0) > 0;

  async function send() {
    setProblems(noProblems);
    try {
      await record({ customerId, endedOn, note: note.trim() }).unwrap();
      onClose();
    } catch (error: unknown) {
      setProblems(problemsOf(error, ["EndedOn", "Note", "Accounts"]));
    }
  }

  return (
    <Dialog open onOpenChange={(next) => (next ? undefined : onClose())}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Record the end of the relationship</DialogTitle>
          <DialogDescription>
            While an end is in force no account is opened or reopened for this customer. It disables nobody: the customer can still sign in. It can be
            withdrawn.
          </DialogDescription>
        </DialogHeader>
        {!open.data ? (
          <Muted>Loading…</Muted>
        ) : hasOpen ? (
          <p className="text-sm">
            This customer has an open account. Close every account before you record the end of the relationship.{" "}
            <Link to={`/customers/${customerId}`} className={recordLinkClass}>
              Accounts
            </Link>
          </p>
        ) : (
          <>
            <FieldMessages messages={problems.general} />
            <div className="flex flex-col gap-1">
              <TextField id={`${id}-on`} width="short" type="date" label="Ended on" value={endedOn} onChange={(event) => setEndedOn(event.target.value)} />
              <p className="text-xs text-muted-foreground">The day the customer stopped being a customer of your firm.</p>
              <FieldMessages messages={problems.fields.EndedOn} />
            </div>
            <NoteField id={`${id}-note`} value={note} onChange={setNote} hint="How the relationship ended." messages={problems.fields.Note} />
            <FieldMessages messages={problems.fields.Accounts} />
          </>
        )}
        <DialogFooter>
          <Button variant="outline" onClick={onClose} disabled={recording.isLoading}>
            Cancel
          </Button>
          {open.data && !hasOpen ? (
            <Button onClick={() => void send()} disabled={recording.isLoading}>
              Record the end
            </Button>
          ) : null}
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

/** "Withdraw": a required note; the end stays on the record as withdrawn (R6). */
function WithdrawEndDialog({ customerId, end, onClose }: { customerId: string; end: RelationshipEnd; onClose: () => void }) {
  const id = useId();
  const [withdraw, withdrawing] = useWithdrawRelationshipEndMutation();
  const [note, setNote] = useState("");
  const [problems, setProblems] = useState<Problems>(noProblems);

  async function send() {
    setProblems(noProblems);
    try {
      await withdraw({ customerId, endId: end.id, note: note.trim() }).unwrap();
      onClose();
    } catch (error: unknown) {
      setProblems(problemsOf(error, ["Note"]));
    }
  }

  return (
    <Dialog open onOpenChange={(next) => (next ? undefined : onClose())}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Withdraw the end</DialogTitle>
          <DialogDescription>
            Use this to correct a wrong day, or when the customer comes back. The end stays on the record as withdrawn. The customer then has no keep-until
            day.
          </DialogDescription>
        </DialogHeader>
        <FieldMessages messages={problems.general} />
        <NoteField id={`${id}-note`} value={note} onChange={setNote} messages={problems.fields.Note} />
        <DialogFooter>
          <Button variant="outline" onClick={onClose} disabled={withdrawing.isLoading}>
            Cancel
          </Button>
          <Button onClick={() => void send()} disabled={withdrawing.isLoading}>
            Withdraw
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

/** The ends of the Customer, newest first, for the callers who read the whole firm (DF2). */
function EndsHistory({ customerId, writes }: { customerId: string; writes: boolean }) {
  const [page, setPage] = useState(1);
  const ends = useGetRelationshipEndsQuery({ customerId, page }, { refetchOnMountOrArgChange: true });
  const retentionYears = useAppSelector((state) => state.session.tenant?.recordKeeping?.retentionYears);
  const [withdrawing, setWithdrawing] = useState<RelationshipEnd | null>(null);
  if (!ends.data) {
    return ends.isError ? <Muted>The ends of the relationship could not be read.</Muted> : <Muted>Loading…</Muted>;
  }
  return (
    <>
      {ends.data.items.length === 0 ? (
        <Muted>No end of the business relationship is recorded.</Muted>
      ) : (
        <Card className="gap-0 py-0">
          <CardContent className="px-0">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Ended on</TableHead>
                  <TableHead>State</TableHead>
                  <TableHead>Recorded</TableHead>
                  <TableHead>Note</TableHead>
                  <TableHead>Withdrawn</TableHead>
                  <TableHead>
                    <span className="sr-only">Actions</span>
                  </TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {ends.data.items.map((end) => (
                  <TableRow key={end.id}>
                    <TableCell>{end.endedOn}</TableCell>
                    <TableCell>
                      <StatusBadge status={end.withdrawn ? "Withdrawn" : "In force"} tone="neutral" />
                    </TableCell>
                    <TableCell className="min-w-40 whitespace-normal">{`${end.recordedBy.name} on ${formatInstant(end.recordedAt)}`}</TableCell>
                    <TableCell className="min-w-48 max-w-md whitespace-normal break-words">{end.note}</TableCell>
                    <TableCell className="min-w-48 max-w-md whitespace-normal break-words">
                      {end.withdrawn ? `${end.withdrawn.by.name} on ${formatInstant(end.withdrawn.at)}: ${end.withdrawn.note}` : null}
                    </TableCell>
                    <TableCell>
                      {writes && !end.withdrawn ? (
                        <Button type="button" variant="outline" size="sm" onClick={() => setWithdrawing(end)}>
                          Withdraw
                        </Button>
                      ) : null}
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}
      <Pager page={page} pageSize={20} totalCount={ends.data.totalCount} onPage={setPage} />
      {retentionYears !== undefined ? (
        <p className="text-xs text-muted-foreground">
          {`The keep-until day is the day of the end plus ${retentionYears} years, the number your firm set. It is the last day of the time your firm keeps these records for. Nothing happens on it: the platform removes nothing.`}
        </p>
      ) : null}
      {withdrawing ? <WithdrawEndDialog customerId={customerId} end={withdrawing} onClose={() => setWithdrawing(null)} /> : null}
    </>
  );
}

/**
 * adviser-portal-due-diligence-file "The section": the end of the business relationship on the tab Due diligence.
 * Every reader of the tab sees that an end is in force. A TenantAdmin and a ComplianceOfficer read the ends (the gate
 * of the callers who read the whole firm); a TenantAdmin records and withdraws one, in every Tenant, since the two
 * writes take `customers.manage`, which is none of the eight permissions of the set (point 8).
 */
export function RelationshipEndSection({ customerId }: { customerId: string }) {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const item = useGetCustomerQuery(customerId, { skip: !customerId });
  const [recording, setRecording] = useState(false);
  const relationship = item.data?.relationship ?? null;
  const history = readsWholeFirm(role);
  const writes = role === roles.tenantAdmin;
  if (!relationship && !history) {
    return null;
  }
  return (
    <Section
      id="relationship-end"
      title="End of the business relationship"
      actions={
        writes && item.data && !relationship ? (
          <Button type="button" variant="outline" size="sm" onClick={() => setRecording(true)}>
            Record the end of the relationship
          </Button>
        ) : null
      }
    >
      {relationship ? (
        <p className="text-sm">{`${relationshipEndedLine(relationship)} No account is opened or reopened for this customer while this stands.`}</p>
      ) : null}
      {history ? <EndsHistory customerId={customerId} writes={writes} /> : null}
      {history && !writes ? <Muted>A firm administrator records and withdraws an end.</Muted> : null}
      {recording ? <RecordEndDialog customerId={customerId} onClose={() => setRecording(false)} /> : null}
    </Section>
  );
}
