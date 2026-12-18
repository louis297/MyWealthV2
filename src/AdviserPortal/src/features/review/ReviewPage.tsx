import { useState } from "react";
import { Link, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Messages, Muted, recordLinkClass, Section, StatusBadge } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { documentTypeLabel } from "@/features/dueDiligence/dueDiligenceLabels";
import { documentRoute, dueDiligenceRoute, submissionRoute } from "@/features/dueDiligence/dueDiligenceParts";
import { problemsOf } from "@/features/dueDiligence/problems";
import {
  useCheckReviewMutation,
  useDecideNoUpdateMutation,
  useGetNoUpdateDecisionsQuery,
  useGetRecordReasonsQuery,
  useGetReviewQuery,
  useRaiseReasonMutation,
  type ReviewRead,
  type ReviewReason,
} from "@/features/review/reviewApi";
import { closedLabel, raisedByLabel, reasonWords, reviewDueWord } from "@/features/review/reviewLabels";
import { NoUpdateDialog } from "@/features/review/NoUpdateDialog";
import { NoteDialog } from "@/features/screening/NoteDialog";
import { holdsCompliancePermissions, isComplianceOfficer } from "@/features/session/roles";
import { Pager } from "@/shared/components/Pager";
import { RelianceEndedLinks } from "@/features/review/RelianceEndedLinks";
import { formatInstant } from "@/shared/time/instant";

/** DB5: the reads are read again each time the page is opened. */
const fresh = { refetchOnMountOrArgChange: true } as const;

/**
 * adviser-portal-due-diligence-review "The Review page": the summary, the open reasons, the expired documents and the
 * past reviews of an approved record, for everyone who reads the record.
 */
export function ReviewPage() {
  const { id = "" } = useParams();
  const review = useGetReviewQuery(id, { skip: !id, ...fresh });

  if (review.isError) {
    return <Muted>The review could not be read.</Muted>;
  }
  if (!review.data) {
    return <Muted>Loading…</Muted>;
  }
  if (review.data.approved === null) {
    // R3: a review is of an approved record.
    return <Muted>This customer has no approved due diligence record. A review is of an approved record.</Muted>;
  }

  return (
    <div className="flex flex-col gap-6">
      <Summary customerId={id} review={review.data} approved={review.data.approved} />
      <OpenReasons customerId={id} review={review.data} />
      <ExpiredDocuments customerId={id} review={review.data} />
      <NoUpdateDecisions customerId={id} />
      <ClosedReasons customerId={id} />
    </div>
  );
}

/** "The summary": whether the record is due, the approved submission, the last and the next review and the last check. */
function Summary({ customerId, review, approved }: { customerId: string; review: ReviewRead; approved: number }) {
  const [check, checking] = useCheckReviewMutation();
  const [messages, setMessages] = useState<string[]>([]);

  // R19, R21 and point 7: a check writes only what the daily check would write, so it asks for no confirmation.
  async function checkNow() {
    setMessages([]);
    try {
      await check(customerId).unwrap();
    } catch (error: unknown) {
      setMessages(problemsOf(error).general);
    }
  }

  return (
    <Section
      title="Summary"
      actions={
        <Button type="button" variant="outline" size="sm" disabled={checking.isLoading} onClick={() => void checkNow()}>
          Check now
        </Button>
      }
    >
      <Messages messages={messages} />
      <Card>
        <CardContent className="flex flex-col gap-2 text-sm">
          {review.due ? (
            <p className="flex flex-wrap items-baseline gap-x-3 gap-y-1">
              <StatusBadge status={reviewDueWord.word} tone={reviewDueWord.tone} />
              {review.dueSince ? <span>since {formatInstant(review.dueSince)}</span> : null}
            </p>
          ) : (
            <p>Not due for review</p>
          )}
          <p>
            The approved record is{" "}
            <Link to={submissionRoute(customerId, approved)} className={recordLinkClass}>
              submission {approved}
            </Link>
            .
          </p>
          {review.lastReviewedAt ? <p>Last reviewed {formatInstant(review.lastReviewedAt)}</p> : null}
          {review.nextReviewOn !== undefined ? (
            <p>{review.nextReviewOn ? `Next review on ${review.nextReviewOn}` : "No review date: the rating has no interval."}</p>
          ) : null}
          <p>
            {review.checkedAt
              ? `The platform last checked this record ${formatInstant(review.checkedAt)}.`
              : "The platform has not checked this record yet."}
          </p>
          <p className="text-muted-foreground">
            The platform checks every approved record once a day. A reason says that a fact changed or that a day came. It
            does not say that anything is wrong, and it stops nothing.
          </p>
        </CardContent>
      </Card>
    </Section>
  );
}

/** When a reason was raised and who raised it, in one text. */
function raisedText(reason: ReviewReason) {
  return `${formatInstant(reason.raisedAt)} ${raisedByLabel(reason)}`;
}

/**
 * adviser-portal-account-monitoring "A review reason of an alert": the link to its alert. Only a caller who may read the
 * reason sees it (R23), and that caller may open the alert.
 */
export function AlertReasonLink({ reason }: { reason: ReviewReason }) {
  const alert = reason.detail?.alert;
  return alert ? (
    <Link to={`/monitoring-alerts/${alert}`} className={recordLinkClass}>
      Alert
    </Link>
  ) : null;
}

/** What a person may open beside a reason: the page or the tab that holds its fact (RV8). */
function ReasonLinks({ customerId, reason }: { customerId: string; reason: ReviewReason }) {
  const me = useAppSelector((state) => state.session.currentUser);
  switch (reason.kind) {
    case "ScreeningMatch":
      return (
        <>
          {holdsCompliancePermissions(me) ? (
            <Link to={dueDiligenceRoute(customerId, "/screening")} className={recordLinkClass}>
              Screening
            </Link>
          ) : null}
          <span className="text-muted-foreground">One person does not close this while the hit is a match.</span>
        </>
      );
    case "BankAccountName":
      // compliance-role R23: a ComplianceOfficer does not see the tab Bank accounts.
      return isComplianceOfficer(me?.role) ? null : (
        <Link to={`/customers/${customerId}/bank-accounts`} className={recordLinkClass}>
          Bank accounts
        </Link>
      );
    case "EvidenceWithdrawn":
      return (
        <Link to={dueDiligenceRoute(customerId)} className={recordLinkClass}>
          Evidence
        </Link>
      );
    case "MonitoringAlert":
      return <AlertReasonLink reason={reason} />;
    case "RelianceEnded":
      return <RelianceEndedLinks customerId={customerId} reason={reason} />;
    default:
      return null;
  }
}

/** The words of a reason, with what may be opened beside it. */
function ReasonCell({ customerId, reason }: { customerId: string; reason: ReviewReason }) {
  return (
    <div className="flex min-w-48 max-w-xl flex-col gap-1 whitespace-normal">
      <span className="break-words">{reasonWords(reason)}</span>
      <span className="flex flex-wrap items-baseline gap-x-3 gap-y-1 text-xs">
        <ReasonLinks customerId={customerId} reason={reason} />
      </span>
    </div>
  );
}

/** "Open reasons": a table of the open reasons the caller reads, the oldest first, as the read orders them. */
function OpenReasons({ customerId, review }: { customerId: string; review: ReviewRead }) {
  const me = useAppSelector((state) => state.session.currentUser);
  // compliance-role R15, R24: the no-update decision is for a holder of the compliance permissions, whatever the role.
  const decides = holdsCompliancePermissions(me);
  const raise = useRaise(customerId);
  const noUpdate = useNoUpdate(customerId, review.reasons);
  return (
    <Section
      title="Open reasons"
      actions={
        <Button type="button" variant="outline" size="sm" onClick={() => raise.setOpen(true)}>
          Raise a reason
        </Button>
      }
    >
      <Messages messages={[...raise.messages, ...noUpdate.messages]} />
      {review.reasons.length === 0 ? (
        <Muted>
          {review.due ? "This record is due for a reason that the people of your firm who decide read." : "No open reason."}
        </Muted>
      ) : (
        <Card className="gap-0 py-0">
          <CardContent className="px-0">
            <Table>
              <TableHeader>
                <TableRow>
                  {decides ? <TableHead /> : null}
                  <TableHead>Reason</TableHead>
                  <TableHead>Raised</TableHead>
                  <TableHead>For</TableHead>
                  <TableHead>Answered</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {review.reasons.map((reason) => (
                  <TableRow key={reason.id}>
                    {decides ? (
                      <TableCell>
                        <input
                          type="checkbox"
                          className="size-4 accent-primary"
                          aria-label={reasonWords(reason)}
                          checked={noUpdate.ticked.includes(reason.id)}
                          disabled={!noUpdate.ticked.includes(reason.id) && noUpdate.ticked.length >= maxReasons}
                          onChange={(event) => noUpdate.tick(reason.id, event.target.checked)}
                        />
                      </TableCell>
                    ) : null}
                    <TableCell>
                      <ReasonCell customerId={customerId} reason={reason} />
                    </TableCell>
                    <TableCell className="min-w-32 whitespace-normal">{raisedText(reason)}</TableCell>
                    <TableCell>
                      <Link to={submissionRoute(customerId, reason.submission)} className={recordLinkClass}>
                        submission {reason.submission}
                      </Link>
                    </TableCell>
                    <TableCell className="min-w-40 whitespace-normal">
                      {reason.answeredBy !== null ? (
                        <span>
                          <Link to={submissionRoute(customerId, reason.answeredBy)} className={recordLinkClass}>
                            Submission {reason.answeredBy}
                          </Link>{" "}
                          answers it and waits for a decision.
                        </span>
                      ) : null}
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}
      <p className="text-sm text-muted-foreground">
        To update the record, choose "Change the record" on the Due diligence tab. A submission answers the reasons that
        are open when it is submitted, and its approval closes them. When nothing needs to change, a person who decides
        says so with "No update needed".
      </p>
      {decides ? (
        <div>
          <Button type="button" size="sm" disabled={noUpdate.ticked.length === 0} onClick={() => noUpdate.setOpen(true)}>
            No update needed
          </Button>
        </div>
      ) : (
        <p className="text-sm text-muted-foreground">A person of your firm who decides can say that no update is needed.</p>
      )}
      {raise.dialog}
      {noUpdate.dialog}
    </Section>
  );
}

/**
 * "Raise a reason": a dialog with a required note and its two sentences, for everyone who reads the record (R9, R16).
 * A refusal of the note is shown in the dialog; any other refusal closes it and shows the server's sentence.
 */
function useRaise(customerId: string) {
  const [send, sending] = useRaiseReasonMutation();
  const [open, setOpen] = useState(false);
  const [noteMessages, setNoteMessages] = useState<string[]>([]);
  const [messages, setMessages] = useState<string[]>([]);

  function close() {
    setOpen(false);
    setNoteMessages([]);
  }

  async function run(note: string) {
    setMessages([]);
    setNoteMessages([]);
    try {
      await send({ customerId, note }).unwrap();
      close();
    } catch (error: unknown) {
      const problems = problemsOf(error, ["Note"]);
      if (problems.fields.Note) {
        setNoteMessages(problems.fields.Note);
        return;
      }
      close();
      setMessages(problems.general);
    }
  }

  const dialog = open ? (
    <NoteDialog
      open
      title="Raise a reason"
      sentences={[
        "Say what you learned and why the record should be looked at again.",
        "Everyone who reads this record reads the note. Do not write a suspicion here.",
      ]}
      required
      confirmLabel="Raise a reason"
      busy={sending.isLoading}
      noteMessages={noteMessages}
      onConfirm={(note) => void run(note ?? "")}
      onClose={close}
    />
  ) : null;
  return { setOpen, messages, dialog };
}

/** R25: a no-update decision names 1 to 50 reasons. */
const maxReasons = 50;

/**
 * "No update needed": the ticked reasons, then a dialog that sends their ids with the note. A refusal of the reasons,
 * the refusal of a match that stands among them (R27), and of the note are shown in the dialog.
 */
function useNoUpdate(customerId: string, reasons: ReviewReason[]) {
  const [send, sending] = useDecideNoUpdateMutation();
  const [ticked, setTicked] = useState<string[]>([]);
  const [open, setOpen] = useState(false);
  const [noteMessages, setNoteMessages] = useState<string[]>([]);
  const [reasonsMessages, setReasonsMessages] = useState<string[]>([]);
  const [messages, setMessages] = useState<string[]>([]);
  // A reason that a read no longer gives is no longer ticked.
  const chosen = ticked.filter((id) => reasons.some((reason) => reason.id === id));

  function tick(id: string, on: boolean) {
    setTicked((current) => (on ? [...current, id] : current.filter((item) => item !== id)));
  }

  function close() {
    setOpen(false);
    setNoteMessages([]);
    setReasonsMessages([]);
  }

  async function run(note: string) {
    setMessages([]);
    setNoteMessages([]);
    setReasonsMessages([]);
    const ids = reasons.filter((reason) => chosen.includes(reason.id)).map((reason) => reason.id);
    try {
      await send({ customerId, reasons: ids, note }).unwrap();
      close();
      setTicked([]);
    } catch (error: unknown) {
      const problems = problemsOf(error, ["Note", "Reasons"]);
      if (problems.fields.Note || problems.fields.Reasons) {
        setNoteMessages(problems.fields.Note ?? []);
        setReasonsMessages(problems.fields.Reasons ?? []);
        return;
      }
      close();
      setMessages(problems.general);
    }
  }

  const dialog = open ? (
    <NoUpdateDialog
      reasons={reasons.filter((reason) => chosen.includes(reason.id))}
      busy={sending.isLoading}
      noteMessages={noteMessages}
      reasonsMessages={reasonsMessages}
      onConfirm={(note) => void run(note)}
      onClose={close}
    />
  ) : null;
  return { ticked: chosen, tick, setOpen, messages, dialog };
}

/** "Expired documents": information, not shown with none (R18). */
function ExpiredDocuments({ customerId, review }: { customerId: string; review: ReviewRead }) {
  if (review.expiredDocuments.length === 0) {
    return null;
  }
  return (
    <Section title="Expired documents">
      <p className="text-sm text-muted-foreground">
        These documents have expired since they were used to verify. This is information: an expired document makes no
        record due.
      </p>
      <Card>
        <CardContent>
          <ul className="flex flex-col gap-1 text-sm">
            {review.expiredDocuments.map((document) => (
              <li key={document.id} className="flex flex-wrap items-baseline gap-x-3">
                <Link to={documentRoute(customerId, document.id)} className={recordLinkClass}>
                  {documentTypeLabel(document.type)}
                </Link>
                <span>expired {document.expiryDate}</span>
              </li>
            ))}
          </ul>
        </CardContent>
      </Card>
    </Section>
  );
}

/** The button that opens or closes a list of the past (point 10). */
function ShowButton({ open, label, onToggle }: { open: boolean; label: string; onToggle: () => void }) {
  return (
    <Button type="button" variant="outline" size="sm" aria-expanded={open} onClick={onToggle}>
      {open ? `Hide ${label}` : `Show ${label}`}
    </Button>
  );
}

/** "No-update decisions": closed when the page opens; opening it reads the list. The note is drawn when the read carries it. */
function NoUpdateDecisions({ customerId }: { customerId: string }) {
  const [open, setOpen] = useState(false);
  const [page, setPage] = useState(1);
  const decisions = useGetNoUpdateDecisionsQuery({ customerId, page }, { skip: !open, ...fresh });
  const items = decisions.data?.items ?? [];
  const withNote = items.some((item) => item.note !== undefined);
  return (
    <Section
      title="No-update decisions"
      actions={<ShowButton open={open} label="no-update decisions" onToggle={() => setOpen(!open)} />}
    >
      {!open ? null : decisions.isError ? (
        <Muted>The no-update decisions could not be read.</Muted>
      ) : !decisions.data ? (
        <Muted>Loading…</Muted>
      ) : items.length === 0 ? (
        <Muted>No no-update decision.</Muted>
      ) : (
        <>
          <Card className="gap-0 py-0">
            <CardContent className="px-0">
              <Table>
                <TableHeader>
                  <TableRow>
                    <TableHead>When</TableHead>
                    <TableHead>By</TableHead>
                    <TableHead>For</TableHead>
                    <TableHead>Reasons closed</TableHead>
                    {withNote ? <TableHead>Note</TableHead> : null}
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {items.map((item) => (
                    <TableRow key={item.id}>
                      <TableCell>{formatInstant(item.at)}</TableCell>
                      <TableCell>{item.by.name}</TableCell>
                      <TableCell>submission {item.submission}</TableCell>
                      <TableCell>{item.reasons.length}</TableCell>
                      {withNote ? <TableCell className="min-w-48 max-w-xl whitespace-normal break-words">{item.note}</TableCell> : null}
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </CardContent>
          </Card>
          <Pager page={page} pageSize={20} totalCount={decisions.data.totalCount} onPage={setPage} />
        </>
      )}
    </Section>
  );
}

/** "Closed reasons": closed when the page opens; opening it reads the list, newest first, with how each was closed. */
function ClosedReasons({ customerId }: { customerId: string }) {
  const [open, setOpen] = useState(false);
  const [page, setPage] = useState(1);
  const reasons = useGetRecordReasonsQuery({ customerId, status: "Closed", page }, { skip: !open, ...fresh });
  const items = reasons.data?.items ?? [];
  return (
    <Section title="Closed reasons" actions={<ShowButton open={open} label="closed reasons" onToggle={() => setOpen(!open)} />}>
      {!open ? null : reasons.isError ? (
        <Muted>The closed reasons could not be read.</Muted>
      ) : !reasons.data ? (
        <Muted>Loading…</Muted>
      ) : items.length === 0 ? (
        <Muted>No closed reason.</Muted>
      ) : (
        <>
          <Card className="gap-0 py-0">
            <CardContent className="px-0">
              <Table>
                <TableHeader>
                  <TableRow>
                    <TableHead>Reason</TableHead>
                    <TableHead>Raised</TableHead>
                    <TableHead>Closed</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {items.map((reason) => (
                    <TableRow key={reason.id}>
                      <TableCell className="min-w-48 max-w-xl whitespace-normal break-words">{reasonWords(reason)}</TableCell>
                      <TableCell className="min-w-32 whitespace-normal">{raisedText(reason)}</TableCell>
                      <TableCell className="min-w-40 whitespace-normal">{reason.closed ? closedLabel(reason.closed) : null}</TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </CardContent>
          </Card>
          <Pager page={page} pageSize={20} totalCount={reasons.data.totalCount} onPage={setPage} />
        </>
      )}
    </Section>
  );
}
