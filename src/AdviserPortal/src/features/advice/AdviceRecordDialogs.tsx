import { useId, useState, type ReactNode } from "react";
import { SelectField, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { SelectItem } from "@/components/ui/select";
import { type Choice, channels } from "@/features/advice/adviceRecordLabels";
import type { GiveBody } from "@/features/advice/adviceRecordsApi";
import { today } from "@/features/advice/adviceParts";
import { text } from "@/features/dueDiligence/formFields";
import { FieldMessages, type Problems } from "@/features/dueDiligence/problems";

/** The keys of `errors` the dialog has a field for (advice-records §8.2). */
export const giveFields = ["GivenOn", "Channel"];

function ChoiceSelect({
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

function StepDialog({
  title,
  sentence,
  confirmLabel,
  busy,
  general,
  children,
  onConfirm,
  onClose,
}: {
  title: string;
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

/** adviser-portal-advice-records "Give" (AR7): the one step that cannot be undone, so it says what it fixes. */
export function GiveDialog({
  busy,
  problems,
  onConfirm,
  onClose,
}: {
  busy: boolean;
  problems: Problems;
  onConfirm: (body: Omit<GiveBody, "rowVersion">) => void;
  onClose: () => void;
}) {
  const id = useId();
  const [givenOn, setGivenOn] = useState(today);
  const [channel, setChannel] = useState("");
  return (
    <StepDialog
      title="Give this advice"
      sentence="After this nobody can change the record, you included. The platform keeps the fact find, the risk profile and each portfolio as they are now. The customer can read the record in their portal."
      confirmLabel="Give"
      busy={busy}
      general={problems.general}
      onConfirm={() => onConfirm({ givenOn: text(givenOn), channel: text(channel) })}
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
    </StepDialog>
  );
}
