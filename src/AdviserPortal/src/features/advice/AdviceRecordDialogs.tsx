import { useId, useState, type ReactNode } from "react";
import { useAppSelector } from "@/app/hooks";
import { Muted, SelectField, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { SelectItem } from "@/components/ui/select";
import { type Choice, channels, outcomes } from "@/features/advice/adviceRecordLabels";
import type { DecisionBody, GiveBody } from "@/features/advice/adviceRecordsApi";
import { today } from "@/features/advice/adviceParts";
import { useGetAdvisersQuery } from "@/features/advisers/advisersApi";
import { useGetCustomerQuery } from "@/features/customers/customersApi";
import { text, TextAreaField } from "@/features/dueDiligence/formFields";
import { FieldMessages, type Problems } from "@/features/dueDiligence/problems";
import { canAccessAdvisers } from "@/features/session/roles";

/** The keys of `errors` each dialog has a field for (advice-records §8.2). */
export const giveFields = ["GivenOn", "Channel", "AdviserId"];
export const decisionFields = ["Outcome", "DecidedOn", "Channel", "Understanding", "Note"];

export function ChoiceSelect({
  id,
  label,
  value,
  choices,
  messages,
  onChange,
}: {
  id: string;
  label: string;
  value: string;
  choices: Choice[];
  messages?: string[];
  onChange: (value: string) => void;
}) {
  return (
    <>
      <SelectField id={id} label={label} value={value} onChange={(event) => onChange(event.target.value)}>
        {choices.map((choice) => (
          <SelectItem key={choice.value} value={choice.value}>
            {choice.label}
          </SelectItem>
        ))}
      </SelectField>
      <FieldMessages messages={messages} />
    </>
  );
}

export function StepDialog({
  title,
  notice,
  sentence,
  confirmLabel,
  busy,
  general,
  children,
  onConfirm,
  onClose,
}: {
  title: string;
  /** What a person has to know first, over the sentence of the step. */
  notice?: string;
  sentence?: string;
  confirmLabel: string;
  busy: boolean;
  /** The sentences of the server that have no field here. */
  general: string[];
  children: ReactNode;
  onConfirm: () => void;
  onClose: () => void;
}) {
  return (
    <Dialog open onOpenChange={(next) => (next ? undefined : onClose())}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{title}</DialogTitle>
          {notice ? <p className="text-sm">{notice}</p> : null}
          {sentence ? <DialogDescription>{sentence}</DialogDescription> : null}
        </DialogHeader>
        <div className="flex flex-col gap-3">
          {children}
          <FieldMessages messages={general} />
        </div>
        <DialogFooter>
          <Button variant="outline" onClick={onClose} disabled={busy}>
            Cancel
          </Button>
          <Button onClick={onConfirm} disabled={busy}>
            {confirmLabel}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

/**
 * adviser-portal-advice-records "Who gave the advice" (AR41): the Adviser whom the record keeps. `""` is the one to whom the
 * customer is assigned today. Only a TenantAdmin names another, and only they read the Advisers of the firm.
 */
function AdviserOfTheAdvice({
  customerId,
  value,
  messages,
  onChange,
}: {
  customerId: string;
  value: string;
  messages?: string[];
  onChange: (value: string) => void;
}) {
  const id = useId();
  const mayName = canAccessAdvisers(useAppSelector((state) => state.session.currentUser?.role));
  const { data: customer } = useGetCustomerQuery(customerId, { skip: !mayName });
  const { data: advisers } = useGetAdvisersQuery({ page: 1, pageSize: 100 }, { skip: !mayName });
  if (!mayName) {
    return (
      <Muted>
        The record keeps you as the adviser. If another adviser gave this advice, a firm administrator gives the record and names them.
      </Muted>
    );
  }
  const others = (advisers?.items ?? []).filter((adviser) => adviser.id !== customer?.adviserId);
  return (
    <ChoiceSelect
      id={id}
      label="Adviser who gave the advice"
      value={value}
      choices={[
        { value: "", label: "The customer's adviser today" },
        ...others.map(({ id: other, name, status }) => ({ value: other, label: status === "disabled" ? `${name} (disabled)` : name })),
      ]}
      messages={messages}
      onChange={onChange}
    />
  );
}

/** adviser-portal-advice-records "Give" (AR7): the one step that cannot be undone, so it says what it fixes. */
export function GiveDialog({
  customerId,
  closes,
  disclosure,
  refusedFor,
  busy,
  problems,
  onConfirm,
  onClose,
}: {
  customerId: string;
  /** What the give closes of the review of the advice (AR39). */
  closes: ReactNode;
  /** What the firm asks of its disclosure, or what the record keeps of it (adviser-portal-disclosure DS28). */
  disclosure?: string;
  /** What the last refusal was about, for a refusal that a page can answer. */
  refusedFor?: ReactNode;
  busy: boolean;
  problems: Problems;
  onConfirm: (body: Omit<GiveBody, "rowVersion">) => void;
  onClose: () => void;
}) {
  const id = useId();
  const [givenOn, setGivenOn] = useState(today);
  const [channel, setChannel] = useState("");
  const [adviserId, setAdviserId] = useState("");
  return (
    <StepDialog
      title="Give this advice"
      notice={disclosure}
      sentence="After this nobody can change the record, you included. The platform keeps the fact find, the risk profile and each portfolio as they are now. The customer can read the record in their portal."
      confirmLabel="Give"
      busy={busy}
      general={problems.general}
      onConfirm={() => onConfirm({ givenOn: text(givenOn), channel: text(channel), ...(adviserId ? { adviserId } : {}) })}
      onClose={onClose}
    >
      <TextField
        id={`${id}-on`}
        type="date"
        width="short"
        label="Given to the customer on"
        value={givenOn}
        onChange={(event) => setGivenOn(event.target.value)}
      />
      <FieldMessages messages={problems.fields.GivenOn} />
      <ChoiceSelect
        id={`${id}-channel`}
        label="How"
        value={channel}
        choices={channels}
        messages={problems.fields.Channel}
        onChange={setChannel}
      />
      <AdviserOfTheAdvice
        customerId={customerId}
        value={adviserId}
        messages={problems.fields.AdviserId}
        onChange={setAdviserId}
      />
      {closes}
      {refusedFor}
    </StepDialog>
  );
}

/**
 * adviser-portal-advice-records "Record the customer's decision" (AR9): what a person of the firm heard. What was typed is
 * held here and nowhere else (AR23).
 */
export function DecisionDialog({
  busy,
  problems,
  onConfirm,
  onClose,
}: {
  busy: boolean;
  problems: Problems;
  onConfirm: (body: Omit<DecisionBody, "rowVersion">) => void;
  onClose: () => void;
}) {
  const id = useId();
  const [draft, setDraft] = useState({ outcome: "", decidedOn: today(), channel: "", understanding: "", note: "" });
  const [asked, setAsked] = useState(false);
  const inPart = draft.outcome === "AcceptedInPart";
  const missing = {
    understanding: asked && text(draft.understanding) === null ? ["Say what you did to check."] : undefined,
    note: asked && inPart && text(draft.note) === null ? ["Say which part."] : undefined,
  };

  function confirm() {
    setAsked(true);
    if (text(draft.understanding) === null || (inPart && text(draft.note) === null)) {
      return;
    }
    onConfirm({
      outcome: text(draft.outcome),
      decidedOn: text(draft.decidedOn),
      channel: text(draft.channel),
      understanding: text(draft.understanding),
      note: text(draft.note),
    });
  }

  return (
    <StepDialog
      title="Record the customer's decision"
      confirmLabel="Record"
      busy={busy}
      general={problems.general}
      onConfirm={confirm}
      onClose={onClose}
    >
      <ChoiceSelect
        id={`${id}-outcome`}
        label="The decision"
        value={draft.outcome}
        choices={outcomes}
        messages={problems.fields.Outcome}
        onChange={(outcome) => setDraft({ ...draft, outcome })}
      />
      <TextField
        id={`${id}-on`}
        type="date"
        width="short"
        label="They told us on"
        value={draft.decidedOn}
        onChange={(event) => setDraft({ ...draft, decidedOn: event.target.value })}
      />
      <FieldMessages messages={problems.fields.DecidedOn} />
      <ChoiceSelect
        id={`${id}-channel`}
        label="How"
        value={draft.channel}
        choices={channels}
        messages={problems.fields.Channel}
        onChange={(channel) => setDraft({ ...draft, channel })}
      />
      <TextAreaField
        id={`${id}-understanding`}
        label="What you did to check that they understood"
        hint="The customer does not read what you did to check."
        maxLength={2000}
        value={draft.understanding}
        messages={missing.understanding ?? problems.fields.Understanding}
        onChange={(understanding) => setDraft({ ...draft, understanding })}
      />
      <TextAreaField
        id={`${id}-note`}
        label="Note"
        hint={inPart ? "Say which part." : undefined}
        maxLength={2000}
        value={draft.note}
        messages={missing.note ?? problems.fields.Note}
        onChange={(note) => setDraft({ ...draft, note })}
      />
    </StepDialog>
  );
}
