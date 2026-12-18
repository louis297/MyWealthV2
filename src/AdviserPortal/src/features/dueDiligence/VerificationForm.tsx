import { type FormEvent, useState } from "react";
import { Link, useNavigate, useParams, useSearchParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { FormActions, Messages, Muted, recordLinkClass, Section, SelectField, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Field, FieldLabel } from "@/components/ui/field";
import { SelectItem } from "@/components/ui/select";
import { Textarea } from "@/components/ui/textarea";
import {
  useGetDueDiligenceQuery,
  useGetEvidenceQuery,
  useRecordVerificationMutation,
  type IdentityDocument,
  type Party,
  noPerson,
} from "@/features/dueDiligence/dueDiligenceApi";
import { documentTypeLabel, legalName, linkMechanisms, partyName } from "@/features/dueDiligence/dueDiligenceLabels";
import { addressText, dueDiligenceRoute, partyRoute } from "@/features/dueDiligence/dueDiligenceParts";
import { documentLine, resultLine } from "@/features/dueDiligence/IdentityChecks";
import { FieldMessages, isConflict, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { useGetRelianceArrangementsQuery } from "@/features/reliance/relianceApi";
import { basisLabel } from "@/features/reliance/relianceLabels";
import { holdsCompliancePermissions } from "@/features/session/roles";
import { formatInstant } from "@/shared/time/instant";
import { cn } from "cn";

const fieldNames = ["Verifies", "Method", "Documents", "VerifiedOn", "Source", "SourceReference", "Note", "IdentityChecks", "Link", "RelianceArrangement"];

/** due-diligence-identity-checks R23: at most five checks rest on a verification. */
const maxChecks = 5;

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
    sentence: "An electronic source or an identity service answered. Tick the identity checks, or name the source of a check made outside the platform.",
  },
  { value: "Other", label: "Other", sentence: "Anything else your firm's programme allows. Say in the note what was done." },
  // adviser-portal-due-diligence-reliance "The form of a verification": the fifth method (point 2).
  {
    value: "Reliance",
    label: "Another firm verified",
    sentence: "Another firm did the due diligence, and your firm relies on it. Choose the arrangement. No document is needed: the other firm holds the evidence.",
  },
];

/** adviser-portal-due-diligence-reliance "The form of a verification": under the statement of a verification by reliance (R16). */
export const staysResponsible = "Your firm stays responsible. A second person of your firm still decides on this record and rates the customer.";

/** At most five documents rest on a verification. */
const maxDocuments = 5;

/** Today's date of the browser: the server takes the day after the UTC day (due-diligence-evidence R25). */
function today() {
  const now = new Date();
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, "0")}-${String(now.getDate()).padStart(2, "0")}`;
}

/**
 * adviser-portal-due-diligence-enhanced "The form of a verification": a supporting document by its type and description;
 * an entity document too (adviser-portal-due-diligence-entities).
 */
function documentLabel(document: IdentityDocument) {
  if (document.group === "Supporting" || document.group === "Entity") {
    return [documentTypeLabel(document.type), document.description].filter((part) => part).join(", ");
  }
  return [
    documentTypeLabel(document.type),
    document.issuingCountryName,
    document.number,
    document.certification ? "certified copy" : null,
  ]
    .filter((part) => part)
    .join(", ");
}

/**
 * What a verification may verify of a party (due-diligence-enhanced R23, due-diligence-entities R29), in the order of the
 * form: a person's name and date of birth, an entity's name and structure, the address, the authority of a party that
 * acts on behalf, and the sources on the Customer party only.
 */
function particularsOf(party: Party) {
  const entity = party.kind === "Entity";
  return [
    { value: "Name", label: entity ? "Legal name and registration number" : "Name" },
    entity ? { value: "Structure", label: "Structure" } : { value: "DateOfBirth", label: "Date of birth" },
    { value: "Address", label: "Address" },
    ...(party.actsOnBehalf ? [{ value: "Authority", label: "Authority to act" }] : []),
    ...(party.role === "Customer"
      ? [
          { value: "SourceOfWealth", label: "Source of wealth" },
          { value: "SourceOfFunds", label: "Source of funds" },
        ]
      : []),
  ];
}

const sources = ["SourceOfWealth", "SourceOfFunds"];

export const submittedSentence = "The record is submitted. Return it to preparation to change its verifications.";

/**
 * adviser-portal-due-diligence "The form of a verification": the statement of a person that they verified the name
 * or the date of birth, by a method and from documents. It carries no name and no date of birth: the server copies
 * them from the record whose row version it sends.
 * adviser-portal-due-diligence-entities "A verification": `?party=` records it for that party, names it in the title and
 * returns to its page; with none it is the Customer party's. A former party takes none (due-diligence-entities R43).
 */
export function VerificationForm() {
  const { id = "" } = useParams();
  const [search] = useSearchParams();
  const partyParam = search.get("party");
  const navigate = useNavigate();
  const record = useGetDueDiligenceQuery(id, { skip: !id, refetchOnMountOrArgChange: true });
  const evidence = useGetEvidenceQuery(id, { skip: !id, refetchOnMountOrArgChange: true });
  const [recordVerification, saving] = useRecordVerificationMutation();
  const holder = useAppSelector((state) => holdsCompliancePermissions(state.session.currentUser));
  const [verifies, setVerifies] = useState<string[]>([]);
  const [method, setMethod] = useState("");
  const [documents, setDocuments] = useState<string[]>([]);
  const [identityChecks, setIdentityChecks] = useState<string[]>([]);
  // adviser-portal-due-diligence-identity-checks IC10: "Not stated" is the empty mechanism (point 6).
  const [mechanism, setMechanism] = useState("");
  const [linkNote, setLinkNote] = useState("");
  const [linkOn, setLinkOn] = useState("");
  const [verifiedOn, setVerifiedOn] = useState(today);
  const [source, setSource] = useState("");
  const [sourceReference, setSourceReference] = useState("");
  const [note, setNote] = useState("");
  const [arrangement, setArrangement] = useState("");
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [stale, setStale] = useState(false);
  const reliance = method === "Reliance";
  // adviser-portal-due-diligence-reliance "Calls": the inward arrangements in force, read once the method is chosen.
  const arrangements = useGetRelianceArrangementsQuery({ direction: "Inward", status: "InForce", pageSize: 100 }, { skip: !reliance });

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
  const party = partyParam
    ? record.data.parties.find((item) => item.id === partyParam)
    : record.data.parties.find((item) => item.role === "Customer");
  if (partyParam && !party) {
    const former = evidence.data.parties.find((item) => item.id === partyParam && item.former);
    return former ? (
      <Section title="Record a verification">
        <p className="text-sm">This party is not in the current submission.</p>
        <p className="text-sm">
          <Link to={partyRoute(id, former.id)} className={recordLinkClass}>
            Back to the party
          </Link>
        </p>
      </Section>
    ) : (
      <Muted>Not found</Muted>
    );
  }
  const evidenceParty = evidence.data.parties.find((item) => item.id === party?.id);
  if (!party || !evidenceParty) {
    return <Muted>Record the particulars first. Evidence belongs to a record.</Muted>;
  }

  const partyId = party.id;
  const forParty = party.role !== "Customer";
  const back = forParty ? partyRoute(id, party.id) : tab;
  const person = party.person ?? noPerson;
  const entity = party.entity;
  const address = entity ? entity.address : person.address;
  const relationship = record.data.relationship;
  const offered = particularsOf(party);
  const held: Record<string, boolean> = {
    Name: entity ? entity.legalName !== null : person.familyName !== null,
    DateOfBirth: person.dateOfBirth !== null,
    Address: address !== null,
    Structure: entity?.structure != null,
    Authority: party.authority != null,
    SourceOfWealth: relationship.sourceOfWealth !== null,
    SourceOfFunds: relationship.sourceOfFunds !== null,
  };
  // A particular the record no longer holds, after a 409, is unticked: what is sent and stated is what is offered and held.
  const chosen = offered.map((item) => item.value).filter((value) => verifies.includes(value) && held[value]);
  const structureParts = entity
    ? [entity.legalForm, entity.countryName, entity.formedOn ? `formed on ${entity.formedOn}` : null].filter((part) => part)
    : [];
  const statement = [
    chosen.includes("Name")
      ? entity
        ? `the legal name ${entity.legalName}${entity.registrationNumber ? ` and its registration number ${entity.registrationNumber}` : ", with no registration number"}`
        : `the name ${legalName(person)}`
      : null,
    chosen.includes("DateOfBirth") ? `the date of birth ${person.dateOfBirth}` : null,
    chosen.includes("Structure") ? `the structure: ${[...structureParts, "and the text of the structure"].join(", ")}` : null,
    chosen.includes("Address") && address ? `the address ${addressText(address)}` : null,
    chosen.includes("Authority") ? `the authority "${party.authority}"` : null,
    chosen.includes("SourceOfWealth") ? `the source of wealth "${relationship.sourceOfWealth}"` : null,
    chosen.includes("SourceOfFunds") ? `the source of funds "${relationship.sourceOfFunds}"` : null,
  ].filter((part) => part);
  const sourceTicked = chosen.some((value) => sources.includes(value));
  const structureTicked = chosen.includes("Structure");
  const documentsInOrder = [
    ...evidenceParty.documents.filter((document) => document.group === "Identity"),
    ...evidenceParty.documents.filter((document) => document.group === "Entity"),
    ...evidenceParty.documents.filter((document) => document.group === "Supporting"),
  ];
  const electronic = method === "Electronic";
  const inward = arrangements.data?.items ?? [];
  const noArrangement = reliance && arrangements.data !== undefined && inward.length === 0;
  const firmName = inward.find((item) => item.id === arrangement)?.firmName;
  const rowVersion = record.data.rowVersion;
  // adviser-portal-due-diligence-identity-checks IC8: the answered checks of the particulars, while the name or the date
  // of birth is ticked, for every method.
  const offeredChecks = (evidenceParty.identityChecks ?? []).filter((check) => check.status === "Answered" && check.matchesParticulars);
  const showChecks = offeredChecks.length > 0 && (chosen.includes("Name") || chosen.includes("DateOfBirth"));
  const ticked = showChecks ? offeredChecks.map((check) => check.id).filter((checkId) => identityChecks.includes(checkId)) : [];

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
        partyId,
        body: {
          verifies: chosen,
          method,
          documents,
          verifiedOn,
          source: electronic ? source.trim() || null : null,
          sourceReference: electronic || reliance ? sourceReference.trim() || null : null,
          ...(reliance ? { relianceArrangement: arrangement || null } : {}),
          note: note.trim() || null,
          rowVersion,
          ...(ticked.length > 0 ? { identityChecks: ticked } : {}),
          // R27: a link is for an electronic check only; a first payment is completed later, with no day now.
          ...(electronic
            ? {
                link: mechanism
                  ? { mechanism, note: linkNote.trim() || null, completedOn: mechanism === "FirstPayment" ? null : linkOn || null }
                  : null,
              }
            : {}),
        },
      }).unwrap();
      void navigate(back);
    } catch (error: unknown) {
      if (isConflict(error)) {
        setStale(true);
        void record.refetch();
      } else {
        const found = problemsOf(error, fieldNames);
        setProblems(found);
        // The arrangement may have ended while the form was open: the list is read again.
        if (reliance && found.fields.RelianceArrangement) {
          void arrangements.refetch();
        }
      }
    }
  }

  const fields = problems.fields;
  return (
    <Section title={forParty ? `Record a verification for ${partyName(party)}` : "Record a verification"}>
      {stale ? (
        <p className="text-sm text-status-attention-foreground">
          The record changed. Check the particulars below, then save again.
        </p>
      ) : null}
      <Messages messages={problems.general} />
      <Card>
        <CardContent>
          <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
            <fieldset className="flex flex-col gap-2">
              <legend className="mb-2 text-sm font-medium">What you verified</legend>
              {offered.map((item) => (
                <div key={item.value} className="flex flex-wrap items-center gap-2 text-sm">
                  <input
                    id={`dd-verifies-${item.value}`}
                    type="checkbox"
                    className="size-4 accent-primary"
                    disabled={!held[item.value]}
                    checked={chosen.includes(item.value)}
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
            {reliance ? (
              <div className="flex flex-col gap-1">
                {noArrangement ? (
                  <>
                    <p className="text-sm">Your firm has no arrangement in force under which it relies on another firm.</p>
                    {holder ? (
                      <p className="text-sm">
                        <Link to="/reliance-arrangements/new" className={recordLinkClass}>
                          Record one
                        </Link>
                      </p>
                    ) : (
                      <p className="text-sm">A person of your firm who decides records one.</p>
                    )}
                  </>
                ) : (
                  <SelectField id="dd-reliance-arrangement" label="Arrangement" width="long" value={arrangement} onChange={(event) => setArrangement(event.target.value)}>
                    {inward.map((item) => (
                      <SelectItem key={item.id} value={item.id}>
                        {`${item.firmName}, ${basisLabel(item.basis)}`}
                      </SelectItem>
                    ))}
                  </SelectField>
                )}
                <FieldMessages messages={fields.RelianceArrangement} />
              </div>
            ) : null}
            <fieldset className="flex flex-col gap-2">
              <legend className="mb-2 text-sm font-medium">Documents</legend>
              {evidenceParty.documents.length === 0 ? <Muted>No document recorded.</Muted> : null}
              {documentsInOrder.map((document) => {
                const checked = documents.includes(document.id);
                return (
                  <div key={document.id} className="flex items-start gap-2 text-sm">
                    <input
                      id={`dd-document-${document.id}`}
                      type="checkbox"
                      className="mt-0.5 size-4 shrink-0 accent-primary"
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
            {showChecks ? (
              <fieldset className="flex flex-col gap-2">
                <legend className="mb-2 text-sm font-medium">Identity checks this rests on</legend>
                {offeredChecks.map((check) => {
                  const on = ticked.includes(check.id);
                  return (
                    <div key={check.id} className="flex items-start gap-2 text-sm">
                      <input
                        id={`dd-check-${check.id}`}
                        type="checkbox"
                        className="mt-0.5 size-4 shrink-0 accent-primary"
                        checked={on}
                        disabled={!on && ticked.length >= maxChecks}
                        onChange={(event) => setIdentityChecks(toggle(identityChecks, check.id, event.target.checked))}
                      />
                      <div className="flex flex-col gap-0.5">
                        <label htmlFor={`dd-check-${check.id}`}>{`Asked ${formatInstant(check.requestedAt)}, ${documentLine(check, evidenceParty)}`}</label>
                        {check.results.map((result, index) => (
                          <span key={index} className="text-xs text-muted-foreground">
                            {resultLine(result)}
                          </span>
                        ))}
                      </div>
                    </div>
                  );
                })}
                <p className="text-xs text-muted-foreground">
                  The platform reads no result. Tick the checks you read, and say in your statement what you verified.
                </p>
                <FieldMessages messages={fields.IdentityChecks} />
              </fieldset>
            ) : null}
            <TextField
              id="dd-verified-on"
              width="short"
              type="date"
              label={reliance ? "Information received on" : "Verified on"}
              value={verifiedOn}
              onChange={(event) => setVerifiedOn(event.target.value)}
            />
            <FieldMessages messages={fields.VerifiedOn} />
            {electronic ? (
              <>
                <TextField
                  id="dd-source"
                  width="long"
                  label={ticked.length > 0 ? "Source" : "Source (required)"}
                  value={source}
                  onChange={(event) => setSource(event.target.value)}
                />
                {ticked.length > 0 ? (
                  <p className="text-xs text-muted-foreground">The results name their sources. Add a source only for a check made outside the platform.</p>
                ) : null}
                <FieldMessages messages={fields.Source} />
                <TextField id="dd-source-reference" label="Source reference" value={sourceReference} onChange={(event) => setSourceReference(event.target.value)} />
                <FieldMessages messages={fields.SourceReference} />
              </>
            ) : null}
            {reliance ? (
              <>
                <TextField id="dd-source-reference" label="Source reference" value={sourceReference} onChange={(event) => setSourceReference(event.target.value)} />
                <p className="text-xs text-muted-foreground">The reference the other firm uses for this customer or for its check.</p>
                <FieldMessages messages={fields.SourceReference} />
              </>
            ) : null}
            {electronic ? (
              <fieldset className="flex flex-col gap-2">
                <legend className="mb-2 text-sm font-medium">What binds the person to the identity</legend>
                {[{ value: "", label: "Not stated", sentence: null as string | null }, ...linkMechanisms].map((item) => (
                  <div key={item.value || "none"} className="flex flex-col gap-0.5">
                    <div className="flex items-start gap-2 text-sm">
                      <input
                        id={`dd-link-${item.value || "none"}`}
                        type="radio"
                        name="dd-link"
                        className="mt-0.5 size-4 shrink-0 accent-primary"
                        checked={mechanism === item.value}
                        onChange={() => setMechanism(item.value)}
                      />
                      <label htmlFor={`dd-link-${item.value || "none"}`}>{item.label}</label>
                    </div>
                    {item.sentence ? <p className="pl-6 text-xs text-muted-foreground">{item.sentence}</p> : null}
                  </div>
                ))}
                {mechanism ? (
                  <Field width="full">
                    <FieldLabel htmlFor="dd-link-note">{mechanism === "Other" ? "Note of the link (required)" : "Note of the link"}</FieldLabel>
                    <Textarea id="dd-link-note" value={linkNote} maxLength={1000} onChange={(event) => setLinkNote(event.target.value)} />
                  </Field>
                ) : null}
                {mechanism && mechanism !== "FirstPayment" ? (
                  <>
                    <TextField id="dd-link-on" width="short" type="date" label="Done on" value={linkOn} onChange={(event) => setLinkOn(event.target.value)} />
                    <p className="text-xs text-muted-foreground">
                      Leave it empty when it has not happened yet. The link is then open, and you complete it later. An open link stops nothing: the
                      record can be submitted and approved with it.
                    </p>
                  </>
                ) : null}
                <p className="text-xs text-muted-foreground">A link is your firm's statement. The platform compares no face and matches no payer.</p>
                <FieldMessages messages={fields.Link} />
              </fieldset>
            ) : null}
            <Field width="full">
              <FieldLabel htmlFor="dd-verification-note">{method === "Other" || sourceTicked || structureTicked ? "Note (required)" : "Note"}</FieldLabel>
              <Textarea id="dd-verification-note" value={note} maxLength={1000} onChange={(event) => setNote(event.target.value)} />
              {sourceTicked ? (
                <p className="text-xs text-muted-foreground">Say what the documents showed and what you concluded.</p>
              ) : null}
              {structureTicked ? (
                <p className="text-xs text-muted-foreground">Say what the documents showed about who owns and controls the entity.</p>
              ) : null}
              <FieldMessages messages={fields.Note} />
            </Field>
            {statement.length > 0 && !reliance ? (
              <p className="text-sm font-medium">You are stating that you verified: {statement.join("; ")}.</p>
            ) : null}
            {statement.length > 0 && reliance ? (
              <p className="text-sm font-medium">
                {`You are stating that your firm received the identity information of ${partyName(party)} from ${firmName ?? "the other firm"} and relies on that firm for the verification of: ${statement.join("; ")}.`}
              </p>
            ) : null}
            {reliance ? <p className="text-sm">{staysResponsible}</p> : null}
            <p className="text-xs text-muted-foreground">
              The platform records your statement. It does not check whether this is enough under your firm's programme.
            </p>
            <FormActions>
              <Button type="submit" disabled={saving.isLoading || noArrangement}>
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
