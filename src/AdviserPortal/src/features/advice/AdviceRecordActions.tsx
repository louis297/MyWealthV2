import { useState } from "react";
import { Link, useNavigate } from "react-router";
import { ConflictNotice, Messages, Muted } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import {
  type AdviceRecord,
  lacksSomething,
  useDiscardAdviceRecordMutation,
  useGiveAdviceRecordMutation,
} from "@/features/advice/adviceRecordsApi";
import { GiveDialog, giveFields } from "@/features/advice/AdviceRecordDialogs";
import { adviceRoute, recordRoute } from "@/features/advice/adviceParts";
import { isConflict, noProblems, type Problems, problemsOf } from "@/features/dueDiligence/problems";
import { cn } from "cn";

type Step = "give";

const link = cn(buttonVariants({ variant: "outline", size: "sm" }));

/**
 * adviser-portal-advice-records "Actions" (AR7, AR8), for a person who may write. Every action sends the row version of
 * the read, and a refusal reads the record again: what it needs may have changed.
 */
export function AdviceRecordActions({ customerId, record }: { customerId: string; record: AdviceRecord }) {
  const navigate = useNavigate();
  const [step, setStep] = useState<Step | null>(null);
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [conflict, setConflict] = useState(false);
  const [discard, discarding] = useDiscardAdviceRecordMutation();
  const [give, giving] = useGiveAdviceRecordMutation();
  const args = { customerId, recordId: record.id };
  const { rowVersion } = record;

  function open(next: Step | null) {
    setProblems(noProblems);
    setConflict(false);
    setStep(next);
  }

  /** Sends one step. A 409 closes the dialog with the notice; any other refusal stays in it. */
  async function send(call: () => Promise<unknown>, fieldNames: string[]) {
    setProblems(noProblems);
    setConflict(false);
    try {
      await call();
      setStep(null);
      return true;
    } catch (error: unknown) {
      if (isConflict(error)) {
        setStep(null);
        setConflict(true);
      } else {
        setProblems(problemsOf(error, fieldNames));
      }
      return false;
    }
  }

  async function onDiscard() {
    if (!window.confirm("Discard this record? It was never given, and it is removed.")) {
      return;
    }
    if (await send(() => discard({ ...args, body: { rowVersion } }).unwrap(), [])) {
      void navigate(adviceRoute(customerId));
    }
  }

  const inPreparation = record.status === "InPreparation";
  const lacking = lacksSomething(record);
  return (
    <div className="flex flex-col gap-3">
      {conflict ? <ConflictNotice /> : null}
      {step === null ? <Messages messages={problems.general} /> : null}
      <div className="flex flex-wrap items-center gap-2">
        {inPreparation ? (
          <>
            <Button type="button" size="sm" disabled={lacking} onClick={() => open("give")}>
              Give
            </Button>
            <Link to={`${recordRoute(customerId, record.id)}/edit`} className={link}>
              Edit
            </Link>
            <Button type="button" variant="outline" size="sm" disabled={discarding.isLoading} onClick={() => void onDiscard()}>
              Discard
            </Button>
            {lacking ? <Muted>See what is still missing above.</Muted> : null}
          </>
        ) : null}
      </div>
      {step === "give" ? (
        <GiveDialog
          busy={giving.isLoading}
          problems={problems}
          onConfirm={(body) => void send(() => give({ ...args, body: { ...body, rowVersion } }).unwrap(), giveFields)}
          onClose={() => open(null)}
        />
      ) : null}
    </div>
  );
}
