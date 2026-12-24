import { useId, useState } from "react";
import { Link } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Muted, recordLinkClass, SelectField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { outcomeLabel } from "@/features/advice/adviceRecordLabels";
import { type AdviceRecord, type Recommendation, useLazyGetAdviceInForceQuery } from "@/features/advice/adviceRecordsApi";
import { Prose, recordRoute } from "@/features/advice/adviceParts";
import { Fold } from "@/features/advice/Fold";
import { recordName } from "@/features/advice/recordWrite";
import { TextAreaField } from "@/features/dueDiligence/formFields";
import { FieldMessages, noProblems, type Problems, problemsOf } from "@/features/dueDiligence/problems";
import {
  type AssignmentAdvice,
  type AssignmentLine,
  useGetPortfolioAssignmentsQuery,
  useLinkAssignmentAdviceMutation,
} from "@/features/portfolios/portfoliosApi";
import { formatInstant } from "@/shared/time/instant";

/** The advice an assignment follows, as adviser-portal-advice-records "The advice of an assignment" shows it (AR17 to AR20). */

const noteMaxLength = 1000;

/** The value of the select for "No advice"; an empty value is nothing chosen. */
const noAdvice = "none";

/** advice-assignments R7: a recommendation in force that an assignment of the account may name. */
type RecommendationChoice = { id: string; text: string; portfolio: { id: string; name: string } | null };

function actionOn(recommendation: Pick<Recommendation, "action" | "portfolio" | "heldPortfolio">) {
  const name = (recommendation.portfolio ?? recommendation.heldPortfolio)?.name ?? "";
  switch (recommendation.action) {
    case "Assign":
      return `Assign ${name}`;
    case "Keep":
      return `Keep ${name}`;
    case "Change":
      return `Change to ${name}`;
    case "Remove":
      return "Take the portfolio off";
    default:
      return recommendation.action;
  }
}

/**
 * AR17: the recommendations for this account and for a new account, "<title> of <day>: <action> <portfolio>". A record
 * that has a recommendation for this account offers that one alone: the server refuses its recommendations for a new
 * account here (advice-assignments R6).
 */
function choicesFor(accountId: string, records: AdviceRecord[]): RecommendationChoice[] {
  return records.flatMap((record) => {
    const forThis = record.recommendations.filter((recommendation) => recommendation.account?.id === accountId);
    const offered = forThis.length > 0 ? forThis : record.recommendations.filter((recommendation) => recommendation.account === null);
    return offered.map((recommendation) => ({
      id: recommendation.id,
      text: `${recordName({ title: record.title, givenOn: record.given?.on ?? null })}: ${actionOn(recommendation)}`,
      portfolio: recommendation.action === "Remove" ? null : (recommendation.portfolio ?? recommendation.heldPortfolio),
    }));
  });
}

/** The recommendations an account may name, read when the select is opened and not before. */
function useAdviceChoices(customerId: string, accountId: string) {
  const [read, result] = useLazyGetAdviceInForceQuery();
  return {
    choices: result.data ? choicesFor(accountId, result.data) : [],
    status: result.data ? null : result.isError ? "The advice could not be read." : "Loading…",
    read: () => void read(customerId),
  };
}

function AdviceField({
  id,
  value,
  choices,
  status,
  withNoAdvice,
  onOpen,
  onChange,
}: {
  id: string;
  value: string;
  choices: RecommendationChoice[];
  /** What stands in the place of the choices while there are none to show; `null` once they were read. */
  status: string | null;
  withNoAdvice: boolean;
  onOpen: () => void;
  onChange: (value: string) => void;
}) {
  return (
    <SelectField id={id} width="full" label="Advice it follows" value={value} onOpen={onOpen} onChange={(event) => onChange(event.target.value)}>
      {choices.map((choice) => (
        <SelectItem key={choice.id} value={choice.id}>
          {choice.text}
        </SelectItem>
      ))}
      {status || choices.length === 0 ? (
        <SelectItem value="status" disabled>
          {status ?? "No recommendation in force for this account."}
        </SelectItem>
      ) : null}
      {withNoAdvice ? <SelectItem value={noAdvice}>No advice</SelectItem> : null}
    </SelectField>
  );
}

/**
 * AR17, AR18: what an assign names, and what the firm asks for. The setting is the Tenant's (advice-assignments R12); the
 * server decides, and the control says the rule before the refusal.
 */
export function useAssignAdvice(customerId: string, accountId: string) {
  const settings = useAppSelector((state) => state.session.tenant?.advice);
  const { choices, status, read } = useAdviceChoices(customerId, accountId);
  const [chosen, setChosen] = useState("");
  const [note, setNote] = useState("");
  const months = settings?.assignmentNeedsAdvice ? settings.adviceMonths : null;
  const recommendation = choices.find((choice) => choice.id === chosen);
  const adviceNote = chosen === noAdvice ? note.trim() : "";
  return {
    /** How old the advice may be, while the firm asks for advice; `null` while it does not. */
    months,
    /** Whether an assign may be sent. */
    ready: months === null || recommendation !== undefined,
    /** What the assign carries beside the portfolio: nothing when nothing was chosen. */
    body: {
      ...(recommendation ? { recommendationId: recommendation.id } : {}),
      ...(adviceNote ? { adviceNote } : {}),
    },
    choices,
    status,
    read,
    chosen,
    setChosen,
    note,
    setNote,
    recommendation,
    clear() {
      setChosen("");
      setNote("");
    },
    /** A recommendation that was withdrawn, replaced or taken in between: the choice is read again. */
    onRefused(error: unknown) {
      if (problemsOf(error, ["RecommendationId"]).fields.RecommendationId) {
        setChosen("");
        read();
      }
    },
  };
}

export function NeedsAdviceSentence({ months }: { months: number | null }) {
  return months === null ? null : (
    <p className="text-sm">
      {`Your firm assigns a portfolio only on advice that the customer accepted in the last ${months} months.`}
    </p>
  );
}

/** The part of the Assign control under the select of the portfolio. */
export function AssignAdviceFields({ advice, portfolioId }: { advice: ReturnType<typeof useAssignAdvice>; portfolioId: string }) {
  const { recommendation } = advice;
  return (
    <>
      <AdviceField
        id="account-advice"
        value={advice.chosen}
        choices={advice.choices}
        status={advice.status}
        withNoAdvice={advice.months === null}
        onOpen={advice.read}
        onChange={advice.setChosen}
      />
      {advice.chosen === noAdvice ? (
        <TextAreaField
          id="account-advice-note"
          label="Why it follows no advice"
          hint="Optional."
          maxLength={noteMaxLength}
          value={advice.note}
          onChange={advice.setNote}
        />
      ) : null}
      {recommendation && portfolioId && recommendation.portfolio?.id !== portfolioId ? (
        <p className="text-sm">
          {`This advice recommended ${recommendation.portfolio?.name ?? "no portfolio"}. The assignment will read as differing from it.`}
        </p>
      ) : null}
    </>
  );
}

const adviceStatuses: Record<string, string> = {
  Follows: "Follows the advice named",
  Differs: "Differs from the advice named",
  NotInForce: "The advice named is no longer in force",
  NoAdvice: "No advice named",
};

const removals: Record<string, string> = {
  Unassigned: "Taken off",
  Replaced: "Replaced by another portfolio",
  PortfolioDisabled: "The portfolio was disabled",
};

function RecordLink({ customerId, record }: { customerId: string; record: NonNullable<AssignmentAdvice["adviceRecord"]> }) {
  return (
    <Link to={recordRoute(customerId, record.id)} className={recordLinkClass}>
      {recordName(record)}
    </Link>
  );
}

/** AR19: the advice link of the assignment, in words and in no tone. */
export function AdviceLinkLines({ customerId, advice }: { customerId: string; advice: AssignmentAdvice }) {
  const { adviceRecord, note, linkedAt, linkedBy } = advice;
  return (
    <div className="flex flex-col gap-1">
      <p className="text-sm">{`${adviceStatuses[advice.status] ?? advice.status}.`}</p>
      {adviceRecord ? (
        <p className="text-sm">
          <RecordLink customerId={customerId} record={adviceRecord} />
          {adviceRecord.decision ? `. The customer's decision: ${outcomeLabel(adviceRecord.decision)}` : ". No decision recorded."}
        </p>
      ) : null}
      {note ? <Prose>{note}</Prose> : null}
      {linkedAt ? (
        <p className="text-xs text-muted-foreground">{`Named ${formatInstant(linkedAt)}${linkedBy ? ` by ${linkedBy.name}` : ""}`}</p>
      ) : null}
    </div>
  );
}

/** AR19: names the advice an assignment follows, after the assign. What was typed is held here and nowhere else (AR23). */
function LinkAdviceDialog({ customerId, accountId, onClose }: { customerId: string; accountId: string; onClose: () => void }) {
  const id = useId();
  const { choices, status, read } = useAdviceChoices(customerId, accountId);
  const [link, linking] = useLinkAssignmentAdviceMutation();
  const [chosen, setChosen] = useState("");
  const [note, setNote] = useState("");
  const [problems, setProblems] = useState<Problems>(noProblems);
  const recommendationId = chosen === "" || chosen === noAdvice ? null : chosen;
  const adviceNote = note.trim() === "" ? null : note.trim();

  async function onConfirm() {
    setProblems(noProblems);
    try {
      await link({ accountId, recommendationId, adviceNote }).unwrap();
      onClose();
    } catch (error: unknown) {
      const refused = problemsOf(error, ["RecommendationId", "AdviceNote"]);
      setProblems(refused);
      if (refused.fields.RecommendationId) {
        setChosen("");
        read();
      }
    }
  }

  return (
    <Dialog open onOpenChange={(next) => (next ? undefined : onClose())}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Link advice</DialogTitle>
          <DialogDescription>
            This names the advice the assignment follows. It trades nothing and changes no assignment.
          </DialogDescription>
        </DialogHeader>
        <div className="flex flex-col gap-3">
          <AdviceField id={`${id}-advice`} value={chosen} choices={choices} status={status} withNoAdvice onOpen={read} onChange={setChosen} />
          <FieldMessages messages={problems.fields.RecommendationId} />
          <TextAreaField
            id={`${id}-note`}
            label="Note"
            maxLength={noteMaxLength}
            value={note}
            messages={problems.fields.AdviceNote}
            onChange={setNote}
          />
          <FieldMessages messages={problems.general} />
        </div>
        <DialogFooter>
          <Button variant="outline" onClick={onClose} disabled={linking.isLoading}>
            Cancel
          </Button>
          <Button onClick={() => void onConfirm()} disabled={linking.isLoading || (recommendationId === null && adviceNote === null)}>
            Link
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

export function LinkAdviceButton({ customerId, accountId }: { customerId: string; accountId: string }) {
  const [open, setOpen] = useState(false);
  return (
    <>
      <Button type="button" variant="outline" onClick={() => setOpen(true)}>
        Link advice
      </Button>
      {open ? <LinkAdviceDialog customerId={customerId} accountId={accountId} onClose={() => setOpen(false)} /> : null}
    </>
  );
}

function ended(line: AssignmentLine) {
  if (line.status === "Active") {
    return "—";
  }
  if (!line.removed) {
    return "Not recorded";
  }
  const { at, by, kind } = line.removed;
  return `${formatInstant(at)}${by ? ` by ${by.name}` : ""}. ${removals[kind] ?? kind}`;
}

/** AR20, AR26: every assignment of the account, the Active one first. `portfolioLinks` is off for a role that opens none. */
function AssignmentsTable({ customerId, lines, portfolioLinks }: { customerId: string; lines: AssignmentLine[]; portfolioLinks: boolean }) {
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label="Assignments">
          <TableHeader>
            <TableRow>
              <TableHead>Portfolio</TableHead>
              <TableHead>Assigned</TableHead>
              <TableHead>Ended</TableHead>
              <TableHead>Advice</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {lines.map((line) => (
              <TableRow key={line.id}>
                <TableCell>
                  {portfolioLinks ? (
                    <Link to={`/portfolios/${line.portfolio.id}`} className={recordLinkClass}>
                      {line.portfolio.name}
                    </Link>
                  ) : (
                    line.portfolio.name
                  )}
                </TableCell>
                <TableCell className="min-w-40 whitespace-normal">
                  {`${formatInstant(line.assignedAt)}${line.assignedBy ? ` by ${line.assignedBy.name}` : ""}`}
                </TableCell>
                <TableCell className="min-w-40 whitespace-normal">{ended(line)}</TableCell>
                <TableCell className="min-w-56 max-w-md whitespace-normal">
                  {adviceStatuses[line.advice.status] ?? line.advice.status}
                  {line.advice.adviceRecord ? (
                    <span className="block">
                      <RecordLink customerId={customerId} record={line.advice.adviceRecord} />
                    </span>
                  ) : null}
                  {line.advice.note ? (
                    <span className="block text-xs break-words whitespace-pre-line text-muted-foreground">{line.advice.note}</span>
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

/** The history of the account, from its one call, which is sent when this is drawn. */
export function Assignments({
  customerId,
  accountId,
  portfolioLinks,
}: {
  customerId: string;
  accountId: string;
  portfolioLinks: boolean;
}) {
  const history = useGetPortfolioAssignmentsQuery(accountId, { refetchOnMountOrArgChange: true });
  if (!history.data) {
    return <Muted>{history.isError ? "The assignments could not be read." : "Loading…"}</Muted>;
  }
  return history.data.length === 0 ? (
    <Muted>This account follows no portfolio.</Muted>
  ) : (
    <AssignmentsTable customerId={customerId} lines={history.data} portfolioLinks={portfolioLinks} />
  );
}

/** AR20: folded shut to start, and read when it is opened. */
export function EarlierAssignments({ customerId, accountId }: { customerId: string; accountId: string }) {
  return (
    <Fold label="Earlier assignments">
      <Assignments customerId={customerId} accountId={accountId} portfolioLinks />
    </Fold>
  );
}
