import { type FormEvent, useState } from "react";
import { Link, useNavigate, useParams } from "react-router";
import { FormActions, Messages, Muted, recordLinkClass, Section, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Field, FieldLabel } from "@/components/ui/field";
import { Textarea } from "@/components/ui/textarea";
import {
  useGetDueDiligenceQuery,
  useGetEvidenceQuery,
  useRecordVerificationMutation,
  type IdentityDocument,
} from "@/features/dueDiligence/dueDiligenceApi";
import { documentTypeLabel, legalName } from "@/features/dueDiligence/dueDiligenceLabels";
import { dueDiligenceRoute } from "@/features/dueDiligence/dueDiligenceParts";
import { FieldMessages, isConflict, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { cn } from "cn";

const fieldNames = ["Verifies", "Method", "Documents", "VerifiedOn", "Source", "SourceReference", "Note"];

/** The sentence of each method: what the platform records, in the words of due-diligence-evidence R24. */
const methods = [
  { value: "InPerson", label: "In person", sentence: "You saw the documents with the person present. Choose at least one document." },
  {
    value: "CertifiedCopy",
    label: "Certified copy",
    sentence: "Your firm received a certified copy. Choose at least one document that is recorded as a certified copy.",
  },
  {
    value: "Electronic",
    label: "Electronic check",
    sentence: "An electronic source or an identity service answered, outside this platform. Name the source.",
  },
  { value: "Other", label: "Other", sentence: "Anything else your firm's programme allows. Say in the note what was done." },
];

/** At most five documents rest on a verification. */
const maxDocuments = 5;

/** Today's date of the browser: the server takes the day after the UTC day (due-diligence-evidence R25). */
function today() {
  const now = new Date();
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, "0")}-${String(now.getDate()).padStart(2, "0")}`;
}

function documentLabel(document: IdentityDocument) {
  return [
    documentTypeLabel(document.type),
    document.issuingCountryName,
    document.number,
    document.certification ? "certified copy" : null,
  ]
    .filter((part) => part)
    .join(", ");
}

export const submittedSentence = "The record is submitted. Return it to preparation to change its verifications.";

/**
 * adviser-portal-due-diligence "The form of a verification": the statement of a person that they verified the name
 * or the date of birth, by a method and from documents. It carries no name and no date of birth: the server copies
 * them from the record whose row version it sends.
 */
export function VerificationForm() {
  const { id = "" } = useParams();
  const navigate = useNavigate();
  const record = useGetDueDiligenceQuery(id, { skip: !id, refetchOnMountOrArgChange: true });
  const evidence = useGetEvidenceQuery(id, { skip: !id, refetchOnMountOrArgChange: true });
  const [recordVerification, saving] = useRecordVerificationMutation();
  const [verifies, setVerifies] = useState<string[]>([]);
  const [method, setMethod] = useState("");
  const [documents, setDocuments] = useState<string[]>([]);
  const [verifiedOn, setVerifiedOn] = useState(today);
  const [source, setSource] = useState("");
  const [sourceReference, setSourceReference] = useState("");
  const [note, setNote] = useState("");
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [stale, setStale] = useState(false);

  const tab = dueDiligenceRoute(id);
  if (record.isError || evidence.isError) {
    return <Muted>The due diligence record could not be read.</Muted>;
  }
  if (!record.data || !evidence.data) {
    return <Muted>Loading…</Muted>;
  }
  if (record.data.submission?.status === "Submitted") {
    return (
      <Section title="Record a verification">
        <p className="text-sm">{submittedSentence}</p>
        <p className="text-sm">
          <Link to={tab} className={recordLinkClass}>
            Back to Due diligence
          </Link>
        </p>
      </Section>
    );
  }
  const party = record.data.parties[0];
  const evidenceParty = evidence.data.parties.find((item) => item.id === party?.id);
  if (!party || !evidenceParty) {
    return <Muted>Record the particulars first. Evidence belongs to a record.</Muted>;
  }

  const person = party.person;
  const held: Record<string, boolean> = { Name: person.familyName !== null, DateOfBirth: person.dateOfBirth !== null };
  const statement = [
    verifies.includes("Name") ? `the name ${legalName(person)}` : null,
    verifies.includes("DateOfBirth") ? `the date of birth ${person.dateOfBirth}` : null,
  ].filter((part) => part);
  const electronic = method === "Electronic";
  const rowVersion = record.data.rowVersion;

  function toggle(list: string[], value: string, on: boolean) {
    return on ? [...list, value] : list.filter((item) => item !== value);
  }

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setProblems(noProblems);
    setStale(false);
    try {
      await recordVerification({
        customerId: id,
        partyId: party.id,
        body: {
          verifies,
          method,
          documents,
          verifiedOn,
          source: electronic ? source.trim() || null : null,
          sourceReference: electronic ? sourceReference.trim() || null : null,
          note: note.trim() || null,
          rowVersion,
        },
      }).unwrap();
      void navigate(tab);
    } catch (error: unknown) {
      if (isConflict(error)) {
        setStale(true);
        void record.refetch();
      } else {
        setProblems(problemsOf(error, fieldNames));
      }
    }
  }

  const fields = problems.fields;
  return (
    <Section title="Record a verification">
      {stale ? (
        <p className="text-sm text-status-attention-foreground">
          The record changed. Check the name and the date of birth below, then save again.
        </p>
      ) : null}
      <Messages messages={problems.general} />
      <Card>
        <CardContent>
          <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
            <fieldset className="flex flex-col gap-2">
              <legend className="mb-2 text-sm font-medium">What you verified</legend>
              {[
                { value: "Name", label: "Name" },
                { value: "DateOfBirth", label: "Date of birth" },
              ].map((item) => (
                <div key={item.value} className="flex flex-wrap items-center gap-2 text-sm">
                  <input
                    id={`dd-verifies-${item.value}`}
                    type="checkbox"
                    className="size-4 accent-primary"
                    disabled={!held[item.value]}
                    checked={verifies.includes(item.value)}
                    onChange={(event) => setVerifies(toggle(verifies, item.value, event.target.checked))}
                  />
                  <label htmlFor={`dd-verifies-${item.value}`}>{item.label}</label>
                  {!held[item.value] ? <span className="text-xs text-muted-foreground">Not on the record yet.</span> : null}
                </div>
              ))}
              <FieldMessages messages={fields.Verifies} />
            </fieldset>
            <fieldset className="flex flex-col gap-2">
              <legend className="mb-2 text-sm font-medium">Method</legend>
              {methods.map((item) => (
                <div key={item.value} className="flex flex-col gap-0.5">
                  <div className="flex items-center gap-2 text-sm">
                    <input
                      id={`dd-method-${item.value}`}
                      type="radio"
                      name="dd-method"
                      className="size-4 accent-primary"
                      checked={method === item.value}
                      onChange={() => setMethod(item.value)}
                    />
                    <label htmlFor={`dd-method-${item.value}`}>{item.label}</label>
                  </div>
                  <p className="pl-6 text-xs text-muted-foreground">{item.sentence}</p>
                </div>
              ))}
              <FieldMessages messages={fields.Method} />
            </fieldset>
            <fieldset className="flex flex-col gap-2">
              <legend className="mb-2 text-sm font-medium">Documents</legend>
              {evidenceParty.documents.length === 0 ? <Muted>No document recorded.</Muted> : null}
              {evidenceParty.documents.map((document) => {
                const checked = documents.includes(document.id);
                return (
                  <div key={document.id} className="flex items-center gap-2 text-sm">
                    <input
                      id={`dd-document-${document.id}`}
                      type="checkbox"
                      className="size-4 accent-primary"
                      checked={checked}
                      disabled={!checked && documents.length >= maxDocuments}
                      onChange={(event) => setDocuments(toggle(documents, document.id, event.target.checked))}
                    />
                    <label htmlFor={`dd-document-${document.id}`}>{documentLabel(document)}</label>
                  </div>
                );
              })}
              <FieldMessages messages={fields.Documents} />
            </fieldset>
            <TextField id="dd-verified-on" width="short" type="date" label="Verified on" value={verifiedOn} onChange={(event) => setVerifiedOn(event.target.value)} />
            <FieldMessages messages={fields.VerifiedOn} />
            {electronic ? (
              <>
                <TextField id="dd-source" width="long" label="Source" value={source} onChange={(event) => setSource(event.target.value)} />
                <FieldMessages messages={fields.Source} />
                <TextField id="dd-source-reference" label="Source reference" value={sourceReference} onChange={(event) => setSourceReference(event.target.value)} />
                <FieldMessages messages={fields.SourceReference} />
              </>
            ) : null}
            <Field width="full">
              <FieldLabel htmlFor="dd-verification-note">{method === "Other" ? "Note (required)" : "Note"}</FieldLabel>
              <Textarea id="dd-verification-note" value={note} maxLength={1000} onChange={(event) => setNote(event.target.value)} />
              <FieldMessages messages={fields.Note} />
            </Field>
            {statement.length > 0 ? (
              <p className="text-sm font-medium">You are stating that you verified: {statement.join("; ")}.</p>
            ) : null}
            <p className="text-xs text-muted-foreground">
              The platform records your statement. It does not check whether this is enough under your firm's programme.
            </p>
            <FormActions>
              <Button type="submit" disabled={saving.isLoading}>
                Save
              </Button>
              <Link to={tab} className={cn(buttonVariants({ variant: "outline" }))}>
                Cancel
              </Link>
            </FormActions>
          </form>
        </CardContent>
      </Card>
    </Section>
  );
}
