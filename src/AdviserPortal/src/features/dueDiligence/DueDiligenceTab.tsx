import { useState, type ReactNode } from "react";
import { Link, useNavigate, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { ConflictNotice, Messages, Muted, recordLinkClass, Section, StatusBadge } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import {
  useGetDueDiligenceQuery,
  useGetEvidenceQuery,
  useGetSubmissionsQuery,
  useRecordActionMutation,
  useWithdrawVerificationMutation,
  type DueDiligenceRecord,
  type RecordAction,
  type RecordReview,
  type Submission,
  type Verification,
  type Evidence,
  type IdentityDocument,
  noPerson,
} from "@/features/dueDiligence/dueDiligenceApi";
import {
  changeStatus,
  documentTypeLabel,
  levelLabel,
  missingLabel,
  partyKindLabel,
  partyMissingLabel,
  partyName,
  recordStatus,
  riskRatingLabel,
  standingLines,
  underDueDiligenceLabel,
  unverifiedLabel,
} from "@/features/dueDiligence/dueDiligenceLabels";
import {
  AttentionText,
  documentRoute,
  dueDiligenceRoute,
  EntityParticularsBlock,
  LevelBlock,
  Line,
  ParticularsBlock,
  partyRoute,
  RelationshipBlock,
  SubmissionLines,
  submissionRoute,
  VerificationsTable,
} from "@/features/dueDiligence/dueDiligenceParts";
import { isConflict, problemsOf } from "@/features/dueDiligence/problems";
import { maxParties } from "@/features/dueDiligence/recordWrite";
import { DecisionCard } from "@/features/dueDiligence/DecisionCard";
import { RestrictionNotice, RestrictionSection } from "@/features/dueDiligence/RestrictionSection";
import { TextDialog } from "@/features/dueDiligence/TextDialog";
import { submittedSentence } from "@/features/dueDiligence/VerificationForm";
import { reasonKindLabel, reviewDueWord } from "@/features/review/reviewLabels";
import { hitKindLabel, screeningStateLabel } from "@/features/screening/screeningLabels";
import { holdsCompliancePermissions } from "@/features/session/roles";
import { problemCode } from "@/shared/api/problem";
import { Pager } from "@/shared/components/Pager";
import { formatInstant } from "@/shared/time/instant";
import { cn } from "cn";

/** DB5: the reads of the tab are read again each time the tab is opened. */
const fresh = { refetchOnMountOrArgChange: true } as const;

/**
 * adviser-portal-due-diligence "The tab Due diligence": the status card, the particulars, the relationship, the
 * evidence and the submissions of the record of a Customer.
 */
export function CustomerDueDiligenceTab() {
  const { id = "" } = useParams();
  const me = useAppSelector((state) => state.session.currentUser);
  // KY15 R24, the spec of the role ComplianceOfficer: the rating column and the restriction section follow the set of permissions, not the role.
  const holdsSet = holdsCompliancePermissions(me);
  const [submissionsPage, setSubmissionsPage] = useState(1);
  const record = useGetDueDiligenceQuery(id, { skip: !id, ...fresh });
  const evidence = useGetEvidenceQuery(id, { skip: !id, ...fresh });
  const submissions = useGetSubmissionsQuery({ customerId: id, page: submissionsPage }, { skip: !id, ...fresh });
  const actions = useRecordActions(id, record.refetch);

  if (record.isError || evidence.isError) {
    return <Muted>The due diligence record could not be read.</Muted>;
  }
  if (!record.data || !evidence.data) {
    return <Muted>Loading…</Muted>;
  }

  const data = record.data;
  const hasRecord = data.status !== "None";
  return (
    <div className="flex flex-col gap-6">
      <RestrictionNotice customerId={id} />
      {actions.conflict ? <ConflictNotice /> : null}
      <Messages messages={actions.messages} />
      <StatusCard
        customerId={id}
        record={data}
        actions={<RecordActions customerId={id} record={data} submissions={submissions.data?.items ?? []} actions={actions} />}
      />
      <DecisionCard customerId={id} record={data} refetch={record.refetch} />
      <Particulars customerId={id} record={data} evidence={evidence.data} />
      <EvidenceSection customerId={id} record={data} evidence={evidence.data} />
      <FormerParties customerId={id} evidence={evidence.data} />
      {hasRecord && submissions.data ? (
        <Section title="Submissions">
          <Card className="gap-0 py-0">
            <CardContent className="px-0">
              <Table>
                <TableHeader>
                  <TableRow>
                    <TableHead>Number</TableHead>
                    <TableHead>Status</TableHead>
                    <TableHead>Level</TableHead>
                    <TableHead>Submitted</TableHead>
                    <TableHead>Decided</TableHead>
                    {holdsSet ? <TableHead>Risk rating</TableHead> : null}
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {submissions.data.items.map((item) => {
                    const status = recordStatus(item.status);
                    return (
                      <TableRow key={item.number}>
                        <TableCell>
                          <Link to={submissionRoute(id, item.number)} className={recordLinkClass}>
                            {item.number}
                          </Link>
                        </TableCell>
                        <TableCell>
                          <StatusBadge status={status.word} tone={status.tone} />
                        </TableCell>
                        <TableCell>{item.level ? levelLabel(item.level) : null}</TableCell>
                        <TableCell>
                          {item.submittedBy && item.submittedAt
                            ? `${item.submittedBy.name}, ${formatInstant(item.submittedAt)}`
                            : null}
                        </TableCell>
                        <TableCell>
                          {item.decision
                            ? `${item.decision.outcome} by ${item.decision.by.name} on ${formatInstant(item.decision.at)}`
                            : item.discarded
                              ? `Discarded by ${item.discarded.by.name} on ${formatInstant(item.discarded.at)}`
                              : null}
                        </TableCell>
                        {holdsSet ? (
                          <TableCell>{item.decision?.riskRating ? riskRatingLabel(item.decision.riskRating) : null}</TableCell>
                        ) : null}
                      </TableRow>
                    );
                  })}
                </TableBody>
              </Table>
            </CardContent>
          </Card>
          <Pager page={submissionsPage} pageSize={20} totalCount={submissions.data.totalCount} onPage={setSubmissionsPage} />
        </Section>
      ) : null}
      {holdsSet ? <RestrictionSection customerId={id} /> : null}
    </div>
  );
}

type Actions = ReturnType<typeof useRecordActions>;

/**
 * adviser-portal-due-diligence "Actions" and "Refusals of an action": each action sends the row version of the record
 * read; a stale one shows the conflict notice and reads the record again, `due_diligence_not_ready` reads it again,
 * and another refusal shows the server's sentence. Nothing is sent a second time.
 */
function useRecordActions(customerId: string, refetch: () => unknown) {
  const [send, state] = useRecordActionMutation();
  const [conflict, setConflict] = useState(false);
  const [messages, setMessages] = useState<string[]>([]);

  async function run(action: RecordAction, body: Record<string, unknown>) {
    setConflict(false);
    setMessages([]);
    try {
      await send({ customerId, action, body }).unwrap();
      return true;
    } catch (error: unknown) {
      if (isConflict(error)) {
        setConflict(true);
        void refetch();
      } else if (problemCode(error) === "due_diligence_not_ready") {
        void refetch();
      } else {
        setMessages(problemsOf(error).general);
      }
      return false;
    }
  }

  return { run, busy: state.isLoading, conflict, messages };
}

/** The row of buttons of the status card, by the status of the current submission. */
function RecordActions({
  customerId,
  record,
  submissions,
  actions,
}: {
  customerId: string;
  record: DueDiligenceRecord;
  submissions: Submission[];
  actions: Actions;
}) {
  const navigate = useNavigate();
  const [returning, setReturning] = useState(false);
  const current = record.submission;
  const status = current?.status ?? "None";
  const rowVersion = record.rowVersion;
  const earlierDecided =
    current !== null &&
    submissions.some((item) => item.number < current.number && (item.status === "Approved" || item.status === "Declined"));

  async function submit() {
    if (window.confirm("Submit this record for a decision? It cannot be changed while it waits.")) {
      await actions.run("submit", { rowVersion });
    }
  }

  async function discard() {
    if (window.confirm("What was entered in this change is not kept.")) {
      await actions.run("discard", { rowVersion });
    }
  }

  async function startChange() {
    const sentence =
      status === "Approved"
        ? "This starts a new submission with a copy of this one. The approved record stands until the change is approved."
        : "This starts a new submission with a copy of this one.";
    if (window.confirm(sentence) && (await actions.run("submissions", { rowVersion }))) {
      void navigate(dueDiligenceRoute(customerId, "/edit"));
    }
  }

  async function returnToPreparation(note: string) {
    if (await actions.run("return", { note, rowVersion })) {
      setReturning(false);
    }
  }

  return (
    <div className="flex flex-wrap items-center gap-2">
      {status === "None" || status === "InPreparation" ? (
        <Link to={dueDiligenceRoute(customerId, "/edit")} className={cn(buttonVariants({ variant: "outline", size: "sm" }))}>
          Edit
        </Link>
      ) : null}
      {status === "InPreparation" ? (
        <Button type="button" size="sm" disabled={!record.ready || actions.busy} onClick={() => void submit()}>
          Submit for a decision
        </Button>
      ) : null}
      {status === "InPreparation" && earlierDecided ? (
        <Button type="button" variant="outline" size="sm" disabled={actions.busy} onClick={() => void discard()}>
          Discard this change
        </Button>
      ) : null}
      {status === "Submitted" ? (
        <Button type="button" variant="outline" size="sm" disabled={actions.busy} onClick={() => setReturning(true)}>
          Return to preparation
        </Button>
      ) : null}
      {status === "Approved" || status === "Declined" ? (
        <Button type="button" variant="outline" size="sm" disabled={actions.busy} onClick={() => void startChange()}>
          Change the record
        </Button>
      ) : null}
      <TextDialog
        open={returning}
        title="Return to preparation"
        label="Note"
        confirmLabel="Return to preparation"
        busy={actions.busy}
        onConfirm={(note) => void returnToPreparation(note)}
        onClose={() => setReturning(false)}
      />
    </div>
  );
}

function lowerFirst(text: string) {
  return text.charAt(0).toLowerCase() + text.slice(1);
}

/**
 * "What is still to do": one line for each item of `missing` and each particular a party has unverified.
 * adviser-portal-due-diligence-entities "What is still to do": `RelatedParty` is no line, and for a record with more than
 * an individual each party's lines have its name first; an individual with no related party reads as before (EN20).
 */
function StillToDo({ record }: { record: DueDiligenceRecord }) {
  const current = record.submission?.status ?? "None";
  if (record.ready || (current !== "None" && current !== "InPreparation")) {
    return null;
  }
  const plain = (record.holderKind ?? "Individual") === "Individual" && record.parties.length <= 1;
  const lines = [
    ...record.missing.filter((name) => name !== "RelatedParty").map((name) => `${missingLabel(name)} is missing.`),
    ...record.parties.flatMap((party) => {
      const unverified = party.unverified ?? [];
      if (plain) {
        return unverified.map((name) => `${unverifiedLabel(name)} is not verified.`);
      }
      const name = partyName(party);
      return [
        ...(party.role === "Related" ? (party.missing ?? []) : []).map(
          (item) => `${name}: ${lowerFirst(partyMissingLabel(item))} is missing.`,
        ),
        ...unverified.map((item) => `${name}: ${lowerFirst(unverifiedLabel(item))} is not verified.`),
      ];
    }),
  ];
  if (lines.length === 0) {
    return null;
  }
  return (
    <div className="flex flex-col gap-1">
      <Line>Before this record can be submitted:</Line>
      <ul className="list-disc pl-5 text-sm">
        {lines.map((line) => (
          <li key={line}>{line}</li>
        ))}
      </ul>
    </div>
  );
}

/** adviser-portal-due-diligence "The status card". */
function StatusCard({ customerId, record, actions }: { customerId: string; record: DueDiligenceRecord; actions: ReactNode }) {
  const status = recordStatus(record.status);
  const change = record.change ? changeStatus(record.change) : null;
  const current = record.submission;
  return (
    <Section title="Status">
      <Card>
        <CardContent className="flex flex-col gap-2">
          <div className="flex flex-wrap gap-1">
            <StatusBadge status={status.word} tone={status.tone} />
            {change ? <StatusBadge status={change.word} tone={change.tone} /> : null}
          </div>
          {record.status !== "None" ? <Line>Level: {levelLabel(record.level)}</Line> : null}
          {record.status !== "None" ? <ScreeningRow customerId={customerId} record={record} /> : null}
          {record.review ? <ReviewRow customerId={customerId} review={record.review} /> : null}
          {record.status !== "None" && record.since ? <Line>Since {formatInstant(record.since)}</Line> : null}
          {current?.status === "InPreparation" && record.updatedBy && record.updatedAt ? (
            <Line>
              Last changed by {record.updatedBy.name} on {formatInstant(record.updatedAt)}
            </Line>
          ) : null}
          {current ? <SubmissionLines submission={current} /> : null}
          {record.change && record.approved ? (
            <Line>
              Approved on {formatInstant(record.approved.decision.at)} by {record.approved.decision.by.name} (
              <Link to={submissionRoute(customerId, record.approved.number)} className={recordLinkClass}>
                submission {record.approved.number}
              </Link>
              ). It stands until the change is decided.
            </Line>
          ) : null}
          {record.approved?.evidenceWithdrawn ? (
            <Line>
              <AttentionText>
                A verification that the approved record rests on was withdrawn since. Nothing is stopped by this.
              </AttentionText>
            </Line>
          ) : null}
          <StillToDo record={record} />
          {actions}
        </CardContent>
      </Card>
    </Section>
  );
}

/**
 * adviser-portal-due-diligence-screening "The status card": the state of the screening, for everyone who reads the
 * record; for a holder of the set of permissions (`compliancePermissions`) also the hits to decide, the kinds marked as a match and the link
 * to the Screening page. The read leaves the three out for anyone else, and the row draws no placeholder (R41).
 */
function ScreeningRow({ customerId, record }: { customerId: string; record: DueDiligenceRecord }) {
  const me = useAppSelector((state) => state.session.currentUser);
  const connection = useAppSelector((state) => state.session.tenant?.screening?.connection);
  const holder = holdsCompliancePermissions(me);
  const { state, hitsToDecide = 0, matches = [] } = record.screening;
  const word = screeningStateLabel(state);
  return (
    <>
      <p className="flex flex-wrap items-baseline gap-x-3 gap-y-1 text-sm">
        <span>Screening: {word.charAt(0).toLowerCase() + word.slice(1)}</span>
        {holder && hitsToDecide > 0 ? (
          <AttentionText>{hitsToDecide === 1 ? "1 hit to decide" : `${hitsToDecide} hits to decide`}</AttentionText>
        ) : null}
        {holder && matches.length > 0 ? <span>Marked as a match: {matches.map(hitKindLabel).join(", ")}</span> : null}
        {holder ? (
          <Link to={dueDiligenceRoute(customerId, "/screening")} className={recordLinkClass}>
            Screening
          </Link>
        ) : null}
      </p>
      {state === "Waiting" ? (
        <p className="text-sm text-muted-foreground">The answer comes within a few minutes. Open this tab again to see it.</p>
      ) : null}
      {state === "NotAsked" && holder && connection === null ? (
        <p className="text-sm text-muted-foreground">
          Your firm has no screening provider. Record your own search on the Screening page.
        </p>
      ) : null}
    </>
  );
}

/**
 * adviser-portal-due-diligence-review "The status card": the review of a record with an approval. The reasons are the
 * kinds of the open reasons the caller reads; `nextReviewOn` is drawn only when the read carries it (R34).
 */
function ReviewRow({ customerId, review }: { customerId: string; review: RecordReview }) {
  return (
    <div className="flex flex-col gap-1 text-sm">
      {review.due ? (
        <p className="flex flex-wrap items-baseline gap-x-3 gap-y-1">
          <StatusBadge status={reviewDueWord.word} tone={reviewDueWord.tone} />
          {review.dueSince ? <span>since {formatInstant(review.dueSince)}</span> : null}
        </p>
      ) : null}
      {review.reasons.length > 0 ? <p>Review reasons: {review.reasons.map(reasonKindLabel).join(", ")}</p> : null}
      {review.due && review.reasons.length === 0 ? (
        <p className="text-muted-foreground">The reasons are read by the people of your firm who decide.</p>
      ) : null}
      <p className="flex flex-wrap items-baseline gap-x-3 gap-y-1">
        {review.lastReviewedAt ? <span>Last reviewed {formatInstant(review.lastReviewedAt)}</span> : null}
        {review.nextReviewOn !== undefined ? (
          <span>{review.nextReviewOn ? `Next review on ${review.nextReviewOn}` : "No review date: the rating has no interval."}</span>
        ) : null}
        <Link to={dueDiligenceRoute(customerId, "/review")} className={recordLinkClass}>
          Review
        </Link>
      </p>
      {review.due ? <p className="text-muted-foreground">Being due stops nothing. A person of the firm decides what follows.</p> : null}
    </div>
  );
}

/** What is unverified on the Customer party, and its verifications: the sources belong to it (due-diligence-enhanced R23). */
function customerVerification(record: DueDiligenceRecord, evidence: Evidence) {
  const party = record.parties.find((item) => item.role === "Customer");
  return {
    unverified: party?.unverified ?? [],
    verifications: evidence.parties.find((item) => item.id === party?.id)?.verifications ?? [],
  };
}

/** The buttons of a new related party: while the submission is in preparation, disabled with no record. */
function AddPartyButtons({ customerId, record }: { customerId: string; record: DueDiligenceRecord }) {
  const none = record.status === "None";
  if ((!none && record.submission?.status !== "InPreparation") || record.parties.length >= maxParties) {
    return null;
  }
  if (none) {
    return (
      <div className="flex flex-wrap gap-2">
        <Button type="button" variant="outline" size="sm" disabled>
          Add a person
        </Button>
        <Button type="button" variant="outline" size="sm" disabled>
          Add an entity
        </Button>
      </div>
    );
  }
  return (
    <div className="flex flex-wrap gap-2">
      <Link to={dueDiligenceRoute(customerId, "/parties/new?kind=person")} className={cn(buttonVariants({ variant: "outline", size: "sm" }))}>
        Add a person
      </Link>
      <Link to={dueDiligenceRoute(customerId, "/parties/new?kind=entity")} className={cn(buttonVariants({ variant: "outline", size: "sm" }))}>
        Add an entity
      </Link>
    </div>
  );
}

/**
 * adviser-portal-due-diligence-entities "Related parties": the related entries of the read, in its order, each with what
 * it is, whether it is under due diligence and how much is still to do. The evidence of a party is on its page.
 */
function RelatedParties({ customerId, record }: { customerId: string; record: DueDiligenceRecord }) {
  const related = record.parties.filter((party) => party.role === "Related");
  const entityHolder = record.holderKind === "Company" || record.holderKind === "Trust";
  return (
    <Section title="Related parties" actions={<AddPartyButtons customerId={customerId} record={record} />}>
      {record.status === "None" ? (
        <Muted>Record the particulars first.</Muted>
      ) : related.length === 0 ? (
        <Muted>
          {entityHolder
            ? "No related party yet. Add the trustees, the directors, the people who own or control the customer, and the person who acts for it."
            : "No related party. Add one when someone else acts for this customer, or owns or controls what the customer holds."}
        </Muted>
      ) : (
        <Card className="gap-0 py-0">
          <CardContent className="px-0">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Name</TableHead>
                  <TableHead>What it is</TableHead>
                  <TableHead>Due diligence</TableHead>
                  <TableHead>Still to do</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {related.map((party) => {
                  const missing = party.missing ?? [];
                  const unverified = party.unverified ?? [];
                  return (
                    <TableRow key={party.id}>
                      <TableCell className="whitespace-normal">
                        <Link to={partyRoute(customerId, party.id)} className={recordLinkClass}>
                          {partyName(party)}
                        </Link>
                        <span className="block text-xs text-muted-foreground">{partyKindLabel(party.kind)}</span>
                      </TableCell>
                      <TableCell className="whitespace-normal">
                        {standingLines(party).map((line) => (
                          <span key={line} className="block">
                            {line}
                          </span>
                        ))}
                      </TableCell>
                      <TableCell>{underDueDiligenceLabel(party.underDueDiligence ?? false)}</TableCell>
                      <TableCell>
                        {missing.length + unverified.length > 0 ? (
                          <AttentionText>{`${missing.length} missing, ${unverified.length} not verified`}</AttentionText>
                        ) : null}
                      </TableCell>
                    </TableRow>
                  );
                })}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}
    </Section>
  );
}

/** The block Particulars of the Customer party, a person or an entity. */
function CustomerParticulars({ record, evidence }: { record: DueDiligenceRecord; evidence: Evidence }) {
  const party = record.parties.find((item) => item.role === "Customer");
  if (!party) {
    return null;
  }
  const verification = {
    unverified: party.unverified ?? [],
    verifications: evidence.parties.find((item) => item.id === party.id)?.verifications ?? [],
  };
  return party.entity ? (
    <EntityParticularsBlock holderKind={record.holderKind} entity={party.entity} verification={verification} />
  ) : (
    <ParticularsBlock holderKind={record.holderKind} person={party.person ?? noPerson} verification={verification} />
  );
}

/** adviser-portal-due-diligence "Particulars and relationship": the content of the current submission. */
function Particulars({ customerId, record, evidence }: { customerId: string; record: DueDiligenceRecord; evidence: Evidence }) {
  if (record.parties.length === 0) {
    return (
      <>
        <Section title="Particulars">
          <Muted>No due diligence record yet.</Muted>
        </Section>
        <RelatedParties customerId={customerId} record={record} />
        <LevelBlock level={null} enhanced={null} indicators={record.indicators} />
      </>
    );
  }
  return (
    <>
      {record.change && record.approved ? (
        <p className="text-sm">
          This is the change, not the approved record. The approved record is{" "}
          <Link to={submissionRoute(customerId, record.approved.number)} className={recordLinkClass}>
            submission {record.approved.number}
          </Link>
          .
        </p>
      ) : null}
      <CustomerParticulars record={record} evidence={evidence} />
      <RelatedParties customerId={customerId} record={record} />
      <RelationshipBlock relationship={record.relationship} verification={customerVerification(record, evidence)} />
      <LevelBlock level={record.level} enhanced={record.enhanced} indicators={record.indicators} />
    </>
  );
}

/** adviser-portal-due-diligence "Evidence of identity". */
function EvidenceSection({ customerId, record, evidence }: { customerId: string; record: DueDiligenceRecord; evidence: Evidence }) {
  const [withdrawing, setWithdrawing] = useState<Verification | null>(null);
  const [sendWithdraw, withdrawState] = useWithdrawVerificationMutation();
  const [messages, setMessages] = useState<string[]>([]);
  // due-diligence-decision R8: no verification is recorded or withdrawn while the record is submitted.
  const submitted = record.submission?.status === "Submitted";

  async function withdraw(reason: string) {
    if (!withdrawing) {
      return;
    }
    setMessages([]);
    try {
      await sendWithdraw({ customerId, verificationId: withdrawing.id, reason }).unwrap();
      setWithdrawing(null);
    } catch (error: unknown) {
      setWithdrawing(null);
      setMessages(problemsOf(error).general);
    }
  }

  // adviser-portal-due-diligence-entities "Evidence": the tab shows the evidence of the Customer party; the evidence of a
  // related party is on its page, and a former party is listed under Former parties.
  const customerParties = evidence.parties.filter((party) => party.role === "Customer" && !party.former);
  if (record.status === "None" || customerParties.length === 0) {
    return (
      <Section title="Evidence of identity">
        <Muted>Record the particulars first. Evidence belongs to a record.</Muted>
      </Section>
    );
  }
  return (
    <Section title="Evidence of identity">
      <Messages messages={messages} />
      <TextDialog
        open={withdrawing !== null}
        title="Withdraw the verification"
        label="Reason"
        sentence="A withdrawn verification stays on the record and cannot be put back."
        confirmLabel="Withdraw"
        busy={withdrawState.isLoading}
        onConfirm={(reason) => void withdraw(reason)}
        onClose={() => setWithdrawing(null)}
      />
      {customerParties.map((party) => {
        const entityDocuments = party.documents.filter((item) => item.group === "Entity");
        const identityDocuments = party.documents.filter((item) => item.group === "Identity");
        const entityTable = (
          <Section
            title="Entity and authority documents"
            actions={<RecordDocument customerId={customerId} documents={party.documents} group="entity" />}
          >
            <SupportingDocumentsTable customerId={customerId} documents={entityDocuments} empty="No entity document." />
          </Section>
        );
        const isEntity = party.kind === "Entity";
        return (
          <div key={party.id} className="flex flex-col gap-4">
            {isEntity ? entityTable : null}
            {!isEntity || identityDocuments.length > 0 ? (
              <Section
                title="Identity documents"
                actions={<RecordDocument customerId={customerId} documents={party.documents} group="identity" />}
              >
                <DocumentsTable customerId={customerId} documents={identityDocuments} />
              </Section>
            ) : null}
            <Section
              title="Supporting documents"
              actions={<RecordDocument customerId={customerId} documents={party.documents} group="supporting" />}
            >
              <SupportingDocumentsTable
                customerId={customerId}
                documents={party.documents.filter((item) => item.group === "Supporting")}
              />
            </Section>
            {!isEntity && entityDocuments.length > 0 ? entityTable : null}
            <Section
              title="Verifications"
              actions={
                submitted ? null : (
                  <Link
                    to={dueDiligenceRoute(customerId, "/verifications/new")}
                    className={cn(buttonVariants({ variant: "outline", size: "sm" }))}
                  >
                    Record a verification
                  </Link>
                )
              }
            >
              {submitted ? <p className="text-sm text-muted-foreground">{submittedSentence}</p> : null}
              <VerificationsTable
                customerId={customerId}
                verifications={party.verifications}
                documents={party.documents}
                action={
                  submitted
                    ? undefined
                    : (item) =>
                        item.withdrawn ? null : (
                          <Button type="button" variant="outline" size="sm" onClick={() => setWithdrawing(item)}>
                            Withdraw
                          </Button>
                        )
                }
              />
            </Section>
          </div>
        );
      })}
    </Section>
  );
}

/**
 * adviser-portal-due-diligence-entities "Former parties": the parties of the evidence read that are not in the current
 * submission, by the name the read gives, with the number of their documents and verifications.
 */
function FormerParties({ customerId, evidence }: { customerId: string; evidence: Evidence }) {
  const former = evidence.parties.filter((party) => party.former);
  if (former.length === 0) {
    return null;
  }
  return (
    <Section title="Former parties">
      <p className="text-sm">These parties were in an earlier submission. Their evidence stays on the record.</p>
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Name</TableHead>
                <TableHead>Kind</TableHead>
                <TableHead>Documents</TableHead>
                <TableHead>Verifications</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {former.map((party) => (
                <TableRow key={party.id}>
                  <TableCell>
                    <Link to={partyRoute(customerId, party.id)} className={recordLinkClass}>
                      {party.name ?? "Former party"}
                    </Link>
                  </TableCell>
                  <TableCell>{partyKindLabel(party.kind)}</TableCell>
                  <TableCell>{party.documents.length}</TableCell>
                  <TableCell>{party.verifications.length}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
    </Section>
  );
}

/**
 * The button of a table of documents, which opens the form for its group; at the limit of 20 documents of both groups
 * together (due-diligence-enhanced R21), its sentence in the place of the button.
 */
function RecordDocument({
  customerId,
  documents,
  group,
}: {
  customerId: string;
  documents: IdentityDocument[];
  group: "identity" | "supporting" | "entity";
}) {
  if (documents.length >= 20) {
    return <span className="text-sm text-muted-foreground">A party holds at most 20 documents.</span>;
  }
  return (
    <Link
      to={dueDiligenceRoute(customerId, `/documents/new?group=${group}`)}
      className={cn(buttonVariants({ variant: "outline", size: "sm" }))}
    >
      {group === "identity"
        ? "Record an identity document"
        : group === "entity"
          ? "Record an entity document"
          : "Record a supporting document"}
    </Link>
  );
}

/** The type as a link to the page of the document, with its description under it. */
function DocumentCell({ customerId, document }: { customerId: string; document: IdentityDocument }) {
  return (
    <TableCell>
      <Link to={documentRoute(customerId, document.id)} className={recordLinkClass}>
        {documentTypeLabel(document.type)}
      </Link>
      {document.description ? <span className="block text-xs text-muted-foreground">{document.description}</span> : null}
    </TableCell>
  );
}

/** adviser-portal-due-diligence-enhanced "Evidence": a supporting document has no number, expiry or same number. */
function SupportingDocumentsTable({
  customerId,
  documents,
  empty = "No supporting document.",
}: {
  customerId: string;
  documents: IdentityDocument[];
  empty?: string;
}) {
  if (documents.length === 0) {
    return <Muted>{empty}</Muted>;
  }
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Document</TableHead>
              <TableHead>Issued by</TableHead>
              <TableHead>Issued</TableHead>
              <TableHead>Copies</TableHead>
              <TableHead>In evidence</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {documents.map((document) => (
              <TableRow key={document.id}>
                <DocumentCell customerId={customerId} document={document} />
                <TableCell>{document.issuingCountryName}</TableCell>
                <TableCell>{document.issueDate}</TableCell>
                <TableCell>{document.copies.length}</TableCell>
                <TableCell>{document.inEvidence ? "Yes" : null}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

function DocumentsTable({ customerId, documents }: { customerId: string; documents: IdentityDocument[] }) {
  if (documents.length === 0) {
    return <Muted>No document recorded.</Muted>;
  }
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Document</TableHead>
              <TableHead>Issued by</TableHead>
              <TableHead>Number</TableHead>
              <TableHead>Expires</TableHead>
              <TableHead>Copies</TableHead>
              <TableHead>In evidence</TableHead>
              <TableHead>Same number</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {documents.map((document) => (
              <TableRow key={document.id}>
                <DocumentCell customerId={customerId} document={document} />
                <TableCell>{document.issuingCountryName}</TableCell>
                <TableCell>{document.number}</TableCell>
                <TableCell>
                  {document.expiryDate ? `${document.expiryDate}${document.expired ? " (expired)" : ""}` : null}
                </TableCell>
                <TableCell>{document.copies.length}</TableCell>
                <TableCell>{document.inEvidence ? "Yes" : null}</TableCell>
                <TableCell>
                  {document.sameNumber.customers.length > 0 || document.sameNumber.elsewhere ? (
                    <AttentionText>Also recorded for another customer</AttentionText>
                  ) : null}
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}
