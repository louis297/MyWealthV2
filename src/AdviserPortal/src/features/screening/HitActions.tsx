import { useState } from "react";
import { useAppSelector } from "@/app/hooks";
import { ConflictNotice, Messages } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { isConflict, problemsOf } from "@/features/dueDiligence/problems";
import { NoteDialog } from "@/features/screening/NoteDialog";
import { useHitActionMutation, type HitAction, type ScreeningHit } from "@/features/screening/screeningApi";

/** The sentence of a match, by its kind (R35, R36). */
function matchSentence(kind: string, partyName: string): string {
  const stating = `You are stating that this list entry is ${partyName}.`;
  return kind === "Sanctions"
    ? `${stating} The customer is restricted at once: no new Custodial account, receipt, buy order, rebalance or transfer in. The platform freezes nothing and reports nothing. What must be frozen and what must be reported is your firm's duty.`
    : `${stating} The record is then approved only at the enhanced level, with the circumstance of a politically exposed person.`;
}

type DialogSpec = { title: string; label: string; hint?: string; sentences: string[]; required: boolean };

/** The dialog of each action. The button that opens it and the one that sends it say the same. */
function dialogOf(action: HitAction, hit: ScreeningHit, partyName: string): DialogSpec {
  switch (action) {
    case "match":
      return { title: "Mark as a match", label: "This is a match", hint: "What you found.", sentences: [matchSentence(hit.kind, partyName)], required: true };
    case "dismiss":
      return {
        title: "Propose as not a match",
        label: "Not a match",
        hint: "Why the entry is not this person.",
        sentences: ["A second person confirms it. Until then the hit holds an approval."],
        required: true,
      };
    case "confirm":
      return { title: "Confirm as not a match", label: "Confirm: not a match", sentences: [], required: false };
    case "reopen":
      return {
        title: "Reopen the hit",
        label: "Reopen",
        sentences: [
          "The hit is to decide again and holds an approval again.",
          ...(hit.kind === "Sanctions" && hit.status === "Match" ? ["Reopening lifts no restriction."] : []),
        ],
        required: true,
      };
  }
}

/** The actions of a status, in the order of their buttons (the table of "The actions on a hit"). */
function actionsOf(status: string): HitAction[] {
  switch (status) {
    case "Open":
      return ["match", "dismiss"];
    case "NotAMatchProposed":
      return ["confirm", "match", "reopen"];
    case "NotAMatch":
    case "Match":
      return ["reopen"];
    default:
      return [];
  }
}

/**
 * adviser-portal-due-diligence-screening "The actions on a hit": the buttons of its status, each with a dialog that
 * sends the note and the row version of the hit. The person of the latest dismissal does not confirm it (R28); the
 * page compares two logins, as the server does. The server still decides.
 */
export function HitActions({
  customerId,
  hit,
  partyName,
  refetch,
}: {
  customerId: string;
  hit: ScreeningHit;
  partyName: string;
  refetch: () => unknown;
}) {
  const me = useAppSelector((state) => state.session.currentUser);
  const [send, sending] = useHitActionMutation();
  const [open, setOpen] = useState<HitAction | null>(null);
  const [noteMessages, setNoteMessages] = useState<string[]>([]);
  const [messages, setMessages] = useState<string[]>([]);
  const [conflict, setConflict] = useState(false);

  const latestDismissal = [...(hit.actions ?? [])].reverse().find((action) => action.action === "Dismissed");
  const proposedByMe = hit.status === "NotAMatchProposed" && latestDismissal?.by?.id !== undefined && latestDismissal.by.id === me?.id;
  const actions = actionsOf(hit.status).filter((action) => !(action === "confirm" && proposedByMe));

  function close() {
    setOpen(null);
    setNoteMessages([]);
  }

  async function run(action: HitAction, note: string | null) {
    setMessages([]);
    setNoteMessages([]);
    setConflict(false);
    try {
      await send({ customerId, hitId: hit.id, action, kind: hit.kind, note, rowVersion: hit.rowVersion }).unwrap();
      close();
    } catch (error: unknown) {
      if (isConflict(error)) {
        close();
        setConflict(true);
        void refetch();
        return;
      }
      const problems = problemsOf(error, ["Note"]);
      if (problems.fields.Note) {
        setNoteMessages(problems.fields.Note);
        return;
      }
      close();
      setMessages(problems.general);
      void refetch();
    }
  }

  const spec = open ? dialogOf(open, hit, partyName) : null;
  return (
    <div className="flex flex-col gap-2">
      {conflict ? <ConflictNotice /> : null}
      <Messages messages={messages} />
      {proposedByMe ? <p className="text-muted-foreground">You proposed this. Another person confirms it.</p> : null}
      {actions.length > 0 ? (
        <div className="flex flex-wrap gap-2">
          {actions.map((action) => (
            <Button key={action} type="button" variant="outline" size="sm" onClick={() => setOpen(action)}>
              {dialogOf(action, hit, partyName).label}
            </Button>
          ))}
        </div>
      ) : null}
      {spec && open ? (
        <NoteDialog
          key={open}
          open
          title={spec.title}
          hint={spec.hint}
          sentences={spec.sentences}
          required={spec.required}
          confirmLabel={spec.label}
          busy={sending.isLoading}
          noteMessages={noteMessages}
          onConfirm={(note) => void run(open, note)}
          onClose={close}
        />
      ) : null}
    </div>
  );
}
