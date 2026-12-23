import { type ReactNode, useState } from "react";
import { Link, useParams, useSearchParams } from "react-router";
import { Messages, Muted, recordLinkClass, Section, StatusBadge } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { adviceRoute, assessmentRoute, factFindVersionRoute, recordRoute, useMayWriteAdvice } from "@/features/advice/adviceParts";
import {
  type AdviceReviewRead,
  type AdviceReviewReason,
  type NoNewAdviceDecision,
  useCheckAdviceReviewMutation,
  useGetAdviceReviewQuery,
  useGetClosedAdviceReasonsQuery,
  useGetNoNewAdviceDecisionsQuery,
  useRaiseAdviceReasonMutation,
} from "@/features/adviceReview/adviceReviewApi";
import { adviceReasonWords } from "@/features/adviceReview/adviceReviewLabels";
import { ClosedText, raisedText, ReasonAbout } from "@/features/adviceReview/adviceReviewParts";
import { NoNewAdviceForm } from "@/features/adviceReview/NoNewAdviceForm";
import { problemsOf } from "@/features/dueDiligence/problems";
import { NoteDialog } from "@/features/screening/NoteDialog";
import { Pager } from "@/shared/components/Pager";
import { formatInstant } from "@/shared/time/instant";
import type { PagedList } from "@/shared/types/page";

const wrapped = "min-w-40 whitespace-normal";
const wide = "min-w-48 max-w-xl whitespace-normal break-words";

/** A table of the page: its columns, and a row for each thing it lists. */
function Rows({ columns, children }: { columns: string[]; children: ReactNode }) {
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table>
          <TableHeader>
            <TableRow>
              {columns.map((column) => (
                <TableHead key={column}>{column}</TableHead>
              ))}
            </TableRow>
          </TableHeader>
          <TableBody>{children}</TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

/** Whether the customer is due, and when the platform last looked; "Check now" for a person who may write. */
function Summary({ customerId, review }: { customerId: string; review: AdviceReviewRead }) {
  const mayWrite = useMayWriteAdvice();
  const [check, checking] = useCheckAdviceReviewMutation();
  const [messages, setMessages] = useState<string[]>([]);

  // advice-review §9: a check writes only what the daily check would write, so it asks for no confirmation.
  async function checkNow() {
    setMessages([]);
    try {
      await check({ customerId }).unwrap();
    } catch (error: unknown) {
      setMessages(problemsOf(error).general);
    }
  }

  return (
    <Section
      title="Summary"
      actions={
        mayWrite ? (
          <Button type="button" variant="outline" size="sm" disabled={checking.isLoading} onClick={() => void checkNow()}>
            Check now
          </Button>
        ) : null
      }
    >
      <Messages messages={messages} />
      <Card>
        <CardContent className="flex flex-col gap-2 text-sm">
          {review.due ? (
            <p className="flex flex-wrap items-baseline gap-x-3 gap-y-1">
              <StatusBadge status="Due for advice review" tone="attention" />
              {review.dueSince ? <span>{`since ${formatInstant(review.dueSince)}`}</span> : null}
            </p>
          ) : (
            <p>Not due for advice review</p>
          )}
          <p>
            {review.checkedAt
              ? `The platform last looked at this customer's advice ${formatInstant(review.checkedAt)}.`
              : "The platform has not looked at this customer's advice yet."}
          </p>
          {review.lastDecisionAt ? <p>{`Last decision of no new advice ${formatInstant(review.lastDecisionAt)}.`}</p> : null}
        </CardContent>
      </Card>
      <Muted>
        The platform looks at the advice of every customer once a day. A reason says that something changed or that a day
        came. It does not say that the advice is wrong, and it stops nothing.
      </Muted>
    </Section>
  );
}

function LookedAt({ customerId, records }: { customerId: string; records: AdviceReviewRead["records"] }) {
  return (
    <Section title="Advice that is looked at">
      {records.length === 0 ? (
        <Muted>No advice record of this customer is looked at.</Muted>
      ) : (
        <Rows columns={["Advice record", "Given on", "Last looked at", "Next review"]}>
          {records.map((record) => (
            <TableRow key={record.id}>
              <TableCell className={wrapped}>
                <Link to={recordRoute(customerId, record.id)} className={recordLinkClass}>
                  {record.title}
                </Link>
              </TableCell>
              <TableCell>{record.givenOn}</TableCell>
              <TableCell>{record.lastReviewedOn}</TableCell>
              <TableCell>{record.nextReviewOn ?? "No day set"}</TableCell>
            </TableRow>
          ))}
        </Rows>
      )}
    </Section>
  );
}

function RiskProfile({ customerId, riskProfile }: { customerId: string; riskProfile: AdviceReviewRead["riskProfile"] }) {
  return (
    <Section title="Risk profile">
      {riskProfile ? (
        <div className="flex flex-wrap gap-x-3 text-sm">
          <Link to={assessmentRoute(customerId, riskProfile.assessmentId)} className={recordLinkClass}>
            {`${riskProfile.profile}, from the answers of ${riskProfile.statedOn}`}
          </Link>
          {riskProfile.reviewOn ? <p>{`To be asked again by ${riskProfile.reviewOn}.`}</p> : null}
        </div>
      ) : (
        <Muted>No risk profile.</Muted>
      )}
    </Section>
  );
}

/** AR36: a reason that a person raises. A refusal of the note stays in the dialog; any other closes it and is shown. */
function useRaise(customerId: string) {
  const [send, sending] = useRaiseAdviceReasonMutation();
  const [open, setOpen] = useState(false);
  const [noteMessages, setNoteMessages] = useState<string[]>([]);
  const [messages, setMessages] = useState<string[]>([]);

  function show(next: boolean) {
    setOpen(next);
    setNoteMessages([]);
  }

  async function run(note: string) {
    setMessages([]);
    setNoteMessages([]);
    try {
      await send({ customerId, note }).unwrap();
      show(false);
    } catch (error: unknown) {
      const problems = problemsOf(error, ["Note"]);
      if (problems.fields.Note) {
        setNoteMessages(problems.fields.Note);
        return;
      }
      show(false);
      setMessages(problems.general);
    }
  }

  const dialog = open ? (
    <NoteDialog
      open
      title="Raise a reason"
      sentences={["Say what you learned and why the advice should be looked at again."]}
      required
      confirmLabel="Raise a reason"
      busy={sending.isLoading}
      noteMessages={noteMessages}
      onConfirm={(note) => void run(note ?? "")}
      onClose={() => show(false)}
    />
  ) : null;
  return { show: () => show(true), messages, dialog };
}

/** The record a new one would replace: a reason about an account whose advice is not in force only names one (R19). */
function replaceable(reason: AdviceReviewReason) {
  return reason.kind === "AdviceNotInForce" ? null : reason.adviceRecord;
}

function OpenReasons({ customerId, reasons }: { customerId: string; reasons: AdviceReviewReason[] }) {
  const mayWrite = useMayWriteAdvice();
  const raise = useRaise(customerId);
  return (
    <Section
      title="Open reasons"
      actions={
        mayWrite ? (
          <Button type="button" variant="outline" size="sm" onClick={raise.show}>
            Raise a reason
          </Button>
        ) : null
      }
    >
      <Messages messages={raise.messages} />
      {reasons.length === 0 ? (
        <Muted>No open reason.</Muted>
      ) : (
        <Rows columns={["Reason", "About", "Raised"]}>
          {reasons.map((reason) => {
            const record = replaceable(reason);
            return (
              <TableRow key={reason.id}>
                <TableCell className={wide}>
                  {adviceReasonWords(reason)}
                  {mayWrite && record ? (
                    <span className="mt-1 block text-xs">
                      <Link to={`${adviceRoute(customerId, "/records/new")}?replaces=${record.id}`} className={recordLinkClass}>
                        Replace with new advice
                      </Link>
                    </span>
                  ) : null}
                </TableCell>
                <TableCell className={wrapped}>
                  <ReasonAbout customerId={customerId} reason={reason} />
                </TableCell>
                <TableCell className={wrapped}>{raisedText(reason)}</TableCell>
              </TableRow>
            );
          })}
        </Rows>
      )}
      {mayWrite && reasons.length > 0 ? (
        <Muted>
          If you give the customer new advice, also advice to keep what they have, write an advice record that replaces the
          earlier one: giving it closes the reasons about the earlier advice. If an account should name other advice, link it
          on the account. If you looked and told the customer nothing new, record that below.
        </Muted>
      ) : null}
      {raise.dialog}
    </Section>
  );
}

/** A list of the past: closed until a person opens it, then read, with the pager. */
function Past<T>({
  title,
  open,
  onToggle,
  read,
  none,
  columns,
  row,
  page,
  onPage,
}: {
  title: string;
  open: boolean;
  onToggle: () => void;
  read: { data?: PagedList<T>; isError: boolean };
  none: string;
  columns: string[];
  row: (item: T) => ReactNode;
  page: number;
  onPage: (page: number) => void;
}) {
  const name = title.toLowerCase();
  return (
    <Section
      title={title}
      actions={
        <Button type="button" variant="outline" size="sm" aria-expanded={open} onClick={onToggle}>
          {`${open ? "Hide" : "Show"} ${name}`}
        </Button>
      }
    >
      {!open ? null : !read.data ? (
        <Muted>{read.isError ? `The ${name} could not be read.` : "Loading…"}</Muted>
      ) : read.data.items.length === 0 ? (
        <Muted>{none}</Muted>
      ) : (
        <>
          <Rows columns={columns}>{read.data.items.map(row)}</Rows>
          <Pager page={page} pageSize={20} totalCount={read.data.totalCount} onPage={onPage} />
        </>
      )}
    </Section>
  );
}

/** advice-review R31: the version of the fact find and the assessment a decision kept, or that there was none. */
function Kept({ customerId, decision }: { customerId: string; decision: NoNewAdviceDecision }) {
  const { factFindVersion, assessment } = decision;
  return (
    <span className="flex flex-wrap gap-x-3">
      {factFindVersion ? (
        <Link to={factFindVersionRoute(customerId, factFindVersion)} className={recordLinkClass}>
          {`Fact find: version ${factFindVersion}`}
        </Link>
      ) : (
        "No fact find."
      )}{" "}
      {assessment ? (
        <Link to={assessmentRoute(customerId, assessment)} className={recordLinkClass}>
          Risk profile
        </Link>
      ) : (
        "No risk profile."
      )}
    </span>
  );
}

/** The no-new-advice decisions. The address says whether they are open, so that a reason one closed can link to them. */
function PastDecisions({ customerId }: { customerId: string }) {
  const [params, setParams] = useSearchParams();
  const [page, setPage] = useState(1);
  const open = params.get("decisions") === "open";
  const read = useGetNoNewAdviceDecisionsQuery({ customerId, page }, { skip: !open, refetchOnMountOrArgChange: true });
  return (
    <Past
      title="Past decisions"
      open={open}
      onToggle={() => setParams(open ? {} : { decisions: "open" }, { replace: true })}
      read={read}
      none="No decision yet."
      columns={["When", "By", "Note", "Reasons closed", "What it kept"]}
      row={(decision) => (
        <TableRow key={decision.id}>
          <TableCell>{formatInstant(decision.at)}</TableCell>
          <TableCell>{decision.by.name}</TableCell>
          <TableCell className={`${wide} whitespace-pre-line`}>{decision.note}</TableCell>
          <TableCell>{decision.reasons.length}</TableCell>
          <TableCell className={wrapped}>
            <Kept customerId={customerId} decision={decision} />
          </TableCell>
        </TableRow>
      )}
      page={page}
      onPage={setPage}
    />
  );
}

function ClosedReasons({ customerId }: { customerId: string }) {
  const [open, setOpen] = useState(false);
  const [page, setPage] = useState(1);
  const read = useGetClosedAdviceReasonsQuery({ customerId, page }, { skip: !open, refetchOnMountOrArgChange: true });
  return (
    <Past
      title="Closed reasons"
      open={open}
      onToggle={() => setOpen(!open)}
      read={read}
      none="No closed reason."
      columns={["Reason", "About", "Raised", "Closed"]}
      row={(reason) => (
        <TableRow key={reason.id}>
          <TableCell className={wide}>{adviceReasonWords(reason)}</TableCell>
          <TableCell className={wrapped}>
            <ReasonAbout customerId={customerId} reason={reason} />
          </TableCell>
          <TableCell className={wrapped}>{raisedText(reason)}</TableCell>
          <TableCell className={wrapped}>
            <ClosedText customerId={customerId} reason={reason} />
          </TableCell>
        </TableRow>
      )}
      page={page}
      onPage={setPage}
    />
  );
}

/**
 * adviser-portal-advice-records "The Review page" (AR35 to AR38; advice-review R45): what the platform found to look at in
 * the advice of a Customer, and what a person did about it. It marks nothing as wrong and proposes no advice.
 */
export function AdviceReviewPage() {
  const { id = "" } = useParams();
  const mayWrite = useMayWriteAdvice();
  const { data: review, isError } = useGetAdviceReviewQuery({ customerId: id }, { skip: !id, refetchOnMountOrArgChange: true });
  if (!review) {
    return <Muted>{isError ? "The review of the advice could not be read." : "Loading…"}</Muted>;
  }
  return (
    <div className="flex flex-col gap-6">
      <Summary customerId={id} review={review} />
      <LookedAt customerId={id} records={review.records} />
      <RiskProfile customerId={id} riskProfile={review.riskProfile} />
      <OpenReasons customerId={id} reasons={review.reasons} />
      {mayWrite && (review.reasons.length > 0 || review.records.length > 0) ? (
        <NoNewAdviceForm customerId={id} review={review} />
      ) : null}
      <PastDecisions customerId={id} />
      <ClosedReasons customerId={id} />
      <p className="text-sm">
        <Link to={adviceRoute(id)} className={recordLinkClass}>
          Back to Advice
        </Link>
      </p>
    </div>
  );
}
