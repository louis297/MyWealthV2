import { type FormEvent, useState } from "react";
import { Link, useNavigate, useParams, useSearchParams } from "react-router";
import { FormActions, Messages, Muted, recordLinkClass, Section, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Field, FieldLabel } from "@/components/ui/field";
import { Textarea } from "@/components/ui/textarea";
import { useGetEvidenceQuery, useReceiveRelianceRecordsMutation, type IdentityDocument } from "@/features/dueDiligence/dueDiligenceApi";
import { documentTypeLabel, todayOfBrowser } from "@/features/dueDiligence/dueDiligenceLabels";
import { dueDiligenceRoute, partyRoute } from "@/features/dueDiligence/dueDiligenceParts";
import { FieldMessages, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { cn } from "cn";

const fieldNames = ["ReceivedOn", "Documents", "Note"];

/** due-diligence-reliance R19: at most five documents come with verification records. */
const maxDocuments = 5;

/** A document by its type, its description and, for an identity document, its masked number. */
function documentLabel(document: IdentityDocument) {
  return [documentTypeLabel(document.type), document.description, document.group === "Identity" ? document.number : null]
    .filter((part) => part)
    .join(", ");
}

/**
 * adviser-portal-due-diligence-reliance "The form of a receipt": the day the verification records came, the documents of
 * the party that came with them and a note. A verification that is not by reliance, is withdrawn or has its records
 * received shows the sentence of its case and no form. `?party=` returns to that party's page.
 */
export function RelianceReceiptForm() {
  const { id = "", verificationId = "" } = useParams();
  const [search] = useSearchParams();
  const partyParam = search.get("party");
  const navigate = useNavigate();
  const evidence = useGetEvidenceQuery(id, { skip: !id, refetchOnMountOrArgChange: true });
  const [receive, saving] = useReceiveRelianceRecordsMutation();
  const [receivedOn, setReceivedOn] = useState(todayOfBrowser);
  const [documents, setDocuments] = useState<string[]>([]);
  const [note, setNote] = useState("");
  const [problems, setProblems] = useState<Problems>(noProblems);

  const back = partyParam ? partyRoute(id, partyParam) : dueDiligenceRoute(id);
  if (evidence.isError) {
    return <Muted>The due diligence record could not be read.</Muted>;
  }
  if (!evidence.data) {
    return <Muted>Loading…</Muted>;
  }
  const owner = evidence.data.parties.find((party) => party.verifications.some((item) => item.id === verificationId));
  const verification = owner?.verifications.find((item) => item.id === verificationId);
  if (!owner || !verification) {
    return <Muted>Not found</Muted>;
  }
  const reliance = verification.method === "Reliance" ? verification.reliance : null;
  const refusal = !reliance
    ? "This verification does not rest on another firm."
    : verification.withdrawn
      ? "This verification was withdrawn."
      : reliance.records.state === "Received"
        ? "The verification records of this verification were received."
        : null;
  if (!reliance || refusal) {
    return (
      <Section title="Record the receipt">
        <p className="text-sm">{refusal}</p>
        <p className="text-sm">
          <Link to={back} className={recordLinkClass}>
            Back
          </Link>
        </p>
      </Section>
    );
  }
  const offered = owner.documents.filter((document) => !verification.documents.includes(document.id));
  const noteRequired = documents.length === 0;

  function toggle(documentId: string, on: boolean) {
    setDocuments((current) => (on ? [...current, documentId] : current.filter((item) => item !== documentId)));
  }

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setProblems(noProblems);
    try {
      await receive({ customerId: id, verificationId, body: { receivedOn, documents, note: note.trim() || null } }).unwrap();
      void navigate(back);
    } catch (error: unknown) {
      setProblems(problemsOf(error, fieldNames));
    }
  }

  const fields = problems.fields;
  return (
    <Section title="Record the receipt">
      <Messages messages={problems.general} />
      <Card>
        <CardContent>
          <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
            <p className="text-sm">{`By reliance on ${reliance.arrangement.firmName}`}</p>
            <div className="flex flex-col gap-1">
              <TextField id="dd-records-received-on" width="short" type="date" label="Received on" value={receivedOn} onChange={(event) => setReceivedOn(event.target.value)} />
              <FieldMessages messages={fields.ReceivedOn} />
            </div>
            <fieldset className="flex flex-col gap-2">
              <legend className="mb-2 text-sm font-medium">Documents that came</legend>
              <p className="text-xs text-muted-foreground">
                Record each document that came and add its copy first, on the page of the party. Then tick it here.{" "}
                <Link to={back} className={recordLinkClass}>
                  Back to the documents
                </Link>
              </p>
              {offered.length === 0 ? <Muted>No other document recorded.</Muted> : null}
              {offered.map((document) => {
                const checked = documents.includes(document.id);
                return (
                  <div key={document.id} className="flex items-start gap-2 text-sm">
                    <input
                      id={`dd-records-document-${document.id}`}
                      type="checkbox"
                      className="mt-0.5 size-4 shrink-0 accent-primary"
                      checked={checked}
                      disabled={!checked && documents.length >= maxDocuments}
                      onChange={(event) => toggle(document.id, event.target.checked)}
                    />
                    <label htmlFor={`dd-records-document-${document.id}`}>{documentLabel(document)}</label>
                  </div>
                );
              })}
              <p className="text-xs text-muted-foreground">
                The verification rests on these documents from then on. They and their copies can no longer be removed.
              </p>
              <FieldMessages messages={fields.Documents} />
            </fieldset>
            <Field width="full">
              <FieldLabel htmlFor="dd-records-note">{noteRequired ? "Note (required)" : "Note"}</FieldLabel>
              <p className="text-xs text-muted-foreground">What came.</p>
              <Textarea id="dd-records-note" value={note} maxLength={1000} onChange={(event) => setNote(event.target.value)} />
              <FieldMessages messages={fields.Note} />
            </Field>
            {receivedOn ? (
              <p className="text-sm font-medium">{`You are stating that the verification records of ${reliance.arrangement.firmName} came on ${receivedOn}.`}</p>
            ) : null}
            <p className="text-xs text-muted-foreground">A receipt is not undone.</p>
            <FormActions>
              <Button type="submit" disabled={saving.isLoading}>
                Save
              </Button>
              <Link to={back} className={cn(buttonVariants({ variant: "outline" }))}>
                Cancel
              </Link>
            </FormActions>
          </form>
        </CardContent>
      </Card>
    </Section>
  );
}
