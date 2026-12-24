import { useId, useState } from "react";
import { TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { ChoiceSelect, StepDialog } from "@/features/advice/AdviceRecordDialogs";
import { today, useMayWriteAdvice } from "@/features/advice/adviceParts";
import { channels } from "@/features/advice/adviceRecordLabels";
import {
  type AcknowledgementBody,
  type DisclosureLine,
  useAcknowledgeDisclosureLineMutation,
  useWithdrawDisclosureLineMutation,
} from "@/features/disclosure/disclosureApi";
import { text, TextAreaField } from "@/features/dueDiligence/formFields";
import { FieldMessages, isRefusal, noProblems, type Problems, problemsOf } from "@/features/dueDiligence/problems";
import { TextDialog } from "@/features/dueDiligence/TextDialog";

const noteMaxLength = 1000;

const acknowledgementFields = ["AcknowledgedOn", "Channel", "Note"];

/** That the Customer said they received it, as a person of the firm heard it (advice-disclosure R21). */
function AcknowledgementDialog({
  givenOn,
  busy,
  problems,
  onConfirm,
  onClose,
}: {
  givenOn: string;
  busy: boolean;
  problems: Problems;
  onConfirm: (body: AcknowledgementBody) => void;
  onClose: () => void;
}) {
  const id = useId();
  const [draft, setDraft] = useState({ acknowledgedOn: today(), channel: "", note: "" });
  return (
    <StepDialog
      title="Record the acknowledgement"
      sentence="Record that the customer told your firm they received this. It is recorded once and cannot be changed: if it is wrong, the line is withdrawn and recorded again. The platform asks for no acknowledgement."
      confirmLabel="Record"
      busy={busy}
      general={problems.general}
      onConfirm={() =>
        onConfirm({ acknowledgedOn: text(draft.acknowledgedOn), channel: text(draft.channel), note: text(draft.note) })
      }
      onClose={onClose}
    >
      <TextField
        id={`${id}-on`}
        type="date"
        width="short"
        label="The customer said so on"
        min={givenOn}
        value={draft.acknowledgedOn}
        onChange={(event) => setDraft({ ...draft, acknowledgedOn: event.target.value })}
      />
      <FieldMessages messages={problems.fields.AcknowledgedOn} />
      <ChoiceSelect
        id={`${id}-channel`}
        label="How"
        value={draft.channel}
        choices={channels}
        messages={problems.fields.Channel}
        onChange={(channel) => setDraft({ ...draft, channel })}
      />
      <TextAreaField
        id={`${id}-note`}
        label="Note"
        hint="The customer does not read this note."
        maxLength={noteMaxLength}
        value={draft.note}
        messages={problems.fields.Note}
        onChange={(note) => setDraft({ ...draft, note })}
      />
    </StepDialog>
  );
}

/**
 * adviser-portal-disclosure "Actions" (DS24, DS25), for a person who may write and a line in force. A dialog closes when its
 * request succeeded and not before, also when the line it is about was changed by a colleague meanwhile.
 */
export function DisclosureLineActions({ customerId, line }: { customerId: string; line: DisclosureLine }) {
  const mayWrite = useMayWriteAdvice();
  const [step, setStep] = useState<"acknowledge" | "withdraw" | null>(null);
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [acknowledge, acknowledging] = useAcknowledgeDisclosureLineMutation();
  const [withdraw, withdrawing] = useWithdrawDisclosureLineMutation();
  const args = { customerId, disclosureId: line.id };
  const inForce = line.withdrawn === null;

  function open(next: typeof step) {
    setProblems(noProblems);
    setStep(next);
  }

  async function send(call: () => Promise<unknown>, fieldNames: string[]) {
    setProblems(noProblems);
    try {
      await call();
      setStep(null);
    } catch (error: unknown) {
      setProblems(isRefusal(error) ? problemsOf(error, fieldNames) : { fields: {}, general: ["The request failed."] });
    }
  }

  return (
    <>
      {mayWrite && inForce ? (
        <div className="flex flex-wrap items-center gap-2">
          {line.acknowledgement === null ? (
            <Button type="button" size="sm" onClick={() => open("acknowledge")}>
              Record the acknowledgement
            </Button>
          ) : null}
          <Button type="button" variant="outline" size="sm" onClick={() => open("withdraw")}>
            Withdraw
          </Button>
        </div>
      ) : null}
      {step === "acknowledge" ? (
        <AcknowledgementDialog
          givenOn={line.givenOn}
          busy={acknowledging.isLoading}
          problems={problems}
          onConfirm={(body) => void send(() => acknowledge({ ...args, body }).unwrap(), acknowledgementFields)}
          onClose={() => open(null)}
        />
      ) : null}
      {step === "withdraw" ? (
        <TextDialog
          open
          title="Withdraw this line"
          label="Note"
          sentence="Withdraw a line that was recorded by mistake: under the wrong customer, twice, or with the wrong version. It then counts for nothing, and the customer no longer reads it. It stays on the file. An advice record that was given while it counted is not changed. A withdrawal cannot be taken back."
          confirmLabel="Withdraw"
          busy={withdrawing.isLoading}
          messages={problems.general}
          onConfirm={(note) => void send(() => withdraw({ ...args, body: { note } }).unwrap(), [])}
          onClose={() => open(null)}
        />
      ) : null}
    </>
  );
}
