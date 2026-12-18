import { useId, useState } from "react";
import { Link } from "react-router";
import { recordLinkClass, StatusBadge, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import {
  useGetEvidenceQuery,
  useRequestRelianceRecordsMutation,
  type IdentityDocument,
  type Party,
  type Verification,
  type VerificationReliance,
} from "@/features/dueDiligence/dueDiligenceApi";
import { documentTypeLabel, todayOfBrowser } from "@/features/dueDiligence/dueDiligenceLabels";
import { FieldMessages, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { basisLabel } from "@/features/reliance/relianceLabels";
import { cn } from "cn";

/** adviser-portal-due-diligence-reliance "Under a verification by reliance": while the records are not received (R17, R20). */
export const copiesMayBeAsked =
  "Your firm may ask the other firm for the copies it used to verify. The platform counts no days and sends no reminder. Nothing waits for the copies.";

/**
 * "Record the request": one day, opened on today's date of the browser. `errors.Records` says that the records do not
 * take a request now, and the evidence is read again.
 */
function RequestDialog({ customerId, verificationId, onClose }: { customerId: string; verificationId: string; onClose: () => void }) {
  const id = useId();
  const [request, requesting] = useRequestRelianceRecordsMutation();
  const evidence = useGetEvidenceQuery(customerId);
  const [requestedOn, setRequestedOn] = useState(todayOfBrowser);
  const [problems, setProblems] = useState<Problems>(noProblems);

  async function send() {
    setProblems(noProblems);
    try {
      await request({ customerId, verificationId, requestedOn }).unwrap();
      onClose();
    } catch (error: unknown) {
      const found = problemsOf(error, ["RequestedOn"]);
      setProblems(found);
      if (found.general.length > 0) {
        void evidence.refetch();
      }
    }
  }

  return (
    <Dialog open onOpenChange={(next) => (next ? undefined : onClose())}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Record the request</DialogTitle>
          <DialogDescription>The day your firm asked the other firm for its verification records.</DialogDescription>
        </DialogHeader>
        <FieldMessages messages={problems.general} />
        <div className="flex flex-col gap-1">
          <TextField id={`${id}-on`} width="short" type="date" label="Requested on" value={requestedOn} onChange={(event) => setRequestedOn(event.target.value)} />
          <FieldMessages messages={problems.fields.RequestedOn} />
        </div>
        <p className="text-sm">A request is not undone.</p>
        <DialogFooter>
          <Button variant="outline" onClick={onClose} disabled={requesting.isLoading}>
            Cancel
          </Button>
          <Button onClick={() => void send()} disabled={requesting.isLoading}>
            Record the request
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

function requestLine(reliance: VerificationReliance) {
  const records = reliance.records;
  return `Verification records requested on ${records.requestedOn}, recorded by ${records.requestedBy?.name ?? ""}.`;
}

/**
 * adviser-portal-due-diligence-reliance "Under a verification by reliance": the firm with its basis, whether its
 * arrangement ended, and the verification records with the buttons of their state. `receiptHref`, given by a page that
 * offers the actions, draws the buttons; none are drawn for a withdrawn verification. A verification of another method
 * draws nothing.
 */
export function RelianceLines({
  customerId,
  verification,
  documents,
  documentHref,
  receiptHref,
}: {
  customerId: string;
  verification: Verification;
  documents: IdentityDocument[];
  documentHref: (documentId: string) => string;
  receiptHref?: string;
}) {
  const [requesting, setRequesting] = useState(false);
  const reliance = verification.reliance;
  if (verification.method !== "Reliance" || !reliance) {
    return null;
  }
  const records = reliance.records;
  const actions = receiptHref !== undefined && !verification.withdrawn;
  return (
    <div className="flex flex-col gap-1 text-sm">
      <p>
        {"By reliance on "}
        <Link to={`/reliance-arrangements/${reliance.arrangement.id}`} className={recordLinkClass}>
          {reliance.arrangement.firmName}
        </Link>
        {` (${basisLabel(reliance.arrangement.basis)})`}
      </p>
      {reliance.arrangement.ended ? <p>{`The arrangement ended on ${reliance.arrangement.ended}.`}</p> : null}
      {records.state === "NotRequested" ? <p>Verification records not requested.</p> : null}
      {records.state === "Requested" ? <p>{requestLine(reliance)}</p> : null}
      {records.state === "Received" ? (
        <>
          <p>{`Verification records received on ${records.receivedOn}, recorded by ${records.receivedBy?.name ?? ""}.`}</p>
          {records.requestedOn ? <p>{requestLine(reliance)}</p> : null}
          {records.note ? <p className="text-xs whitespace-pre-line text-muted-foreground">{records.note}</p> : null}
          {records.documents.length > 0 ? (
            <p>
              <span>Came with them:</span>{" "}
              {records.documents.map((documentId, index) => {
                const document = documents.find((candidate) => candidate.id === documentId);
                return (
                  <span key={documentId}>
                    {index > 0 ? ", " : null}
                    <Link to={documentHref(documentId)} className={recordLinkClass}>
                      {document ? documentTypeLabel(document.type) : "A document"}
                    </Link>
                  </span>
                );
              })}
            </p>
          ) : null}
        </>
      ) : (
        <p className="text-xs text-muted-foreground">{copiesMayBeAsked}</p>
      )}
      {actions && records.state !== "Received" ? (
        <div className="flex flex-wrap items-center gap-2">
          {records.state === "NotRequested" ? (
            <Button type="button" variant="outline" size="sm" onClick={() => setRequesting(true)}>
              Record the request
            </Button>
          ) : null}
          <Link to={receiptHref} className={cn(buttonVariants({ variant: "outline", size: "sm" }))}>
            Record the receipt
          </Link>
        </div>
      ) : null}
      {requesting ? <RequestDialog customerId={customerId} verificationId={verification.id} onClose={() => setRequesting(false)} /> : null}
    </div>
  );
}

/**
 * adviser-portal-due-diligence-reliance "A party that rests on another firm": beside a party, from `reliedOn` and
 * `relianceRecordsAwaited` of the staff read. Neither mark has the tone of attention: nothing waits for the copies (R20).
 */
export function RelianceMarks({ party }: { party: Pick<Party, "reliedOn" | "relianceRecordsAwaited"> }) {
  if (!party.reliedOn) {
    return null;
  }
  return (
    <span className="flex flex-wrap items-center gap-2">
      <StatusBadge status="Rests on another firm's due diligence" tone="neutral" />
      {party.relianceRecordsAwaited ? <StatusBadge status="Verification records awaited" tone="neutral" /> : null}
    </span>
  );
}

/** The decision card, for each party with `reliedOn` (R16, R20); it disables nothing. */
export function relianceDecisionLine(name: string, party: Pick<Party, "relianceRecordsAwaited">): string {
  const line = `${name}: a person of your firm recorded that another firm verified this party. Your firm decides and rates this customer itself.`;
  return party.relianceRecordsAwaited ? `${line} Its verification records were requested and have not come.` : line;
}
