import { useState } from "react";
import { Messages, Muted, recordLinkClass } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { type AdviceRecord, isDocumentOnItsWay, useMakeAdviceDocumentMutation } from "@/features/advice/adviceRecordsApi";
import { Part, useMayWriteAdvice } from "@/features/advice/adviceParts";
import { problemsOf } from "@/features/dueDiligence/problems";
import { downloadExecution } from "@/features/reports/reportDownload";

/**
 * adviser-portal-advice-records AR27, AR28: the file made of a record that was given. A document that is not there, or that
 * failed, is made again by a person who may write, and never for a withdrawn record.
 */
export function AdviceRecordDocument({ customerId, record }: { customerId: string; record: AdviceRecord }) {
  const mayWrite = useMayWriteAdvice();
  const [make, making] = useMakeAdviceDocumentMutation();
  const [messages, setMessages] = useState<string[]>([]);
  const [unavailable, setUnavailable] = useState(false);
  const { document, status } = record;
  if (status === "InPreparation") {
    return null;
  }

  async function onDownload(executionId: string) {
    setUnavailable(!(await downloadExecution(executionId)));
  }

  async function onMake() {
    setMessages([]);
    try {
      await make({ customerId, recordId: record.id }).unwrap();
    } catch (error: unknown) {
      setMessages(problemsOf(error).general);
    }
  }

  const onItsWay = isDocumentOnItsWay(record);
  const mayMake = mayWrite && status === "Given" && !onItsWay && document?.status !== "Succeeded";
  return (
    <Part title="Document">
      {document?.status === "Succeeded" ? (
        <button
          type="button"
          className={`${recordLinkClass} self-start text-left text-sm`}
          onClick={() => void onDownload(document.executionId)}
        >
          Advice document (PDF)
        </button>
      ) : (
        <p className="text-sm">
          {onItsWay ? "Being made" : document === null ? "No document was made for this record." : "Could not be made"}
        </p>
      )}
      {unavailable ? <p className="text-sm">Download not available.</p> : null}
      {document?.status === "Succeeded" && status === "Withdrawn" ? <Muted>The customer can no longer download it.</Muted> : null}
      {mayMake ? (
        <div>
          <Button type="button" variant="outline" size="sm" disabled={making.isLoading} onClick={() => void onMake()}>
            Make the document
          </Button>
        </div>
      ) : null}
      <Messages messages={messages} />
    </Part>
  );
}
